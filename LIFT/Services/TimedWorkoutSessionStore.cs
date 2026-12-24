using System.Data;
using System.Text.Json;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class TimedWorkoutSessionStore(LiftDbContext db, ClientAiWorkflowSchema schema, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static SavedTimedWorkout Read(TimedWorkoutState row) => new(
        JsonSerializer.Deserialize<TimedWorkoutSession>(row.SessionJson, Json)!,
        JsonSerializer.Deserialize<int[]>(row.CompletedJson, Json)!, row.Equipment);

    // All writes for a client lock the same profile row first. Stale tabs merge finished steps instead of erasing progress.
    private Task<ClientProfile?> LockClient(Guid id, CancellationToken ct) => db.ClientProfiles
        .FromSqlInterpolated($"SELECT * FROM dbo.ClientProfiles WITH (UPDLOCK,HOLDLOCK) WHERE UserId={id}")
        .AsNoTracking().SingleOrDefaultAsync(ct);

    private async Task<TimedWorkoutState?> Current(Guid id, int revision, CancellationToken ct)
    {
        var row = await db.TimedWorkoutSessions.SingleOrDefaultAsync(x => x.ClientId == id && x.ClosedAt == null, ct);
        if (row is not null && row.ProfileRevision != revision)
        {
            row.ClosedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
            return null;
        }
        return row;
    }

    public async Task<SavedTimedWorkout?> GetAsync(Guid id, CancellationToken ct)
    {
        await schema.EnsureAsync(db, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var profile = await LockClient(id, ct);
        var row = profile is null ? null : await Current(id, profile.ProfileRevision, ct);
        await tx.CommitAsync(ct);
        return row is null ? null : Read(row);
    }

    public async Task<SavedTimedWorkout?> StartAsync(TimedWorkoutSession session, string equipment, int revision, CancellationToken ct)
    {
        await schema.EnsureAsync(db, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var profile = await LockClient(session.ClientId, ct);
        if (profile is null || profile.ProfileRevision != revision) return null;
        var row = await Current(session.ClientId, revision, ct);
        if (row is null)
        {
            row = new() { Id = session.Id, ClientId = session.ClientId, SessionJson = JsonSerializer.Serialize(session, Json),
                Equipment = equipment, ProfileRevision = revision, UpdatedAt = clock.GetUtcNow() };
            db.TimedWorkoutSessions.Add(row);
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return Read(row);
    }

    public async Task<TimedWorkoutSaveResult> SaveAsync(Guid clientId, Guid sessionId, int[] completed, bool finish, CancellationToken ct)
    {
        await schema.EnsureAsync(db, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var profile = await LockClient(clientId, ct);
        var row = await db.TimedWorkoutSessions.SingleOrDefaultAsync(x => x.Id == sessionId && x.ClientId == clientId, ct);
        if (row is null || profile is null) return new(false, false, "This workout is unavailable. Open your current saved session.");
        if (row.ProfileRevision != profile.ProfileRevision)
        {
            row.ClosedAt ??= clock.GetUtcNow(); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return new(false, true, "Your profile changed. Saved progress remains in your calendar; generate an updated workout.");
        }
        var saved = Read(row);
        if (completed.Any(x => x < 0 || x >= saved.Session.Steps.Length))
            return new(false, false, "Choose valid exercises from this session.");
        if (row.ClosedAt is not null) { await tx.CommitAsync(ct); return new(true, true); }
        var steps = saved.Completed.Union(completed).Order().ToArray();
        row.CompletedJson = JsonSerializer.Serialize(steps, Json); row.UpdatedAt = clock.GetUtcNow();
        var closed = finish || steps.Length == saved.Session.Steps.Length;
        if (closed) row.ClosedAt = row.UpdatedAt;
        if (steps.Length > 0)
        {
            var log = await db.ActivityLogs.SingleOrDefaultAsync(x => x.Id == sessionId && x.ClientId == clientId, ct);
            if (log is null)
            {
                log = new() { Id = sessionId, ClientId = clientId, ActivityType = "workout", ActivityDate = saved.Session.Date };
                db.ActivityLogs.Add(log);
            }
            var status = steps.Length == saved.Session.Steps.Length ? "Completed" : "Partial";
            var label = $"{status} AI workout ({steps.Length}/{saved.Session.Steps.Length}): {string.Join(", ", steps.Select(x => saved.Session.Steps[x].Name))}";
            log.Label = label[..Math.Min(200, label.Length)]; log.CompletedAt = row.UpdatedAt;
        }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return new(true, closed);
    }
}
