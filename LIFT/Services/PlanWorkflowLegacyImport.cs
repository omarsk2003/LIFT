using System.Data;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed record LegacyPlanImportResult(int ImportedClients, int LinkedPlans, int ReviewRequired);

// Explicit cutover operation. Run only after backup and before enabling new publishers/readers.
public sealed class PlanWorkflowLegacyImport(LiftDbContext db, TimeProvider clock)
{
    public async Task<LegacyPlanImportResult> ImportAsync(CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var before = await db.PlanVersions.CountAsync(ct);
        var candidates = await db.PlanVersions.AsNoTracking().Where(x => x.Status == "approved" && x.PublishedAt != null &&
            (x.PlanType == "workout" || x.PlanType == "nutrition"))
            .OrderByDescending(x => x.VersionNumber).ThenByDescending(x => x.PublishedAt).ToListAsync(ct);
        var clients = 0; var linked = 0; var flagged = 0;
        foreach (var group in candidates.GroupBy(x => x.ClientId))
        {
            if (await db.PlanRequests.AnyAsync(x => x.ClientId == group.Key, ct)) continue;
            var profile = await db.ClientProfiles.AsNoTracking().SingleAsync(x => x.UserId == group.Key, ct);
            var plans = group.GroupBy(x => x.PlanType).Select(x => x.First()).ToArray();
            var now = clock.GetUtcNow();
            var request = new PlanRequest { Id = Guid.NewGuid(), ClientId = group.Key, PlanCode = "legacy",
                RequiresWorkout = plans.Any(x => x.PlanType == "workout"), RequiresNutrition = plans.Any(x => x.PlanType == "nutrition"),
                OperationKey = "legacy-import-v1", IsLegacy = true, Status = PlanRequestStatus.Active,
                CreatedAt = now, UpdatedAt = now };
            db.PlanRequests.Add(request);
            foreach (var plan in plans)
            {
                var hasItems = plan.PlanType == "workout"
                    ? await db.WorkoutPlanItems.AnyAsync(x => x.PlanVersionId == plan.Id, ct)
                    : await db.NutritionPlanMeals.AnyAsync(x => x.PlanVersionId == plan.Id, ct);
                var coherent = plan.ReviewedBy is not null && plan.ApprovedAt is not null && hasItems &&
                    (plan.ProfileRevision is null || plan.ProfileRevision == profile.ProfileRevision);
                if (!coherent) { request.Status = PlanRequestStatus.NeedsReview; flagged++; }
                // Preserve unknown historical validation/profile/approval; never reconstruct them from today's profile.
                db.PlanRequestComponents.Add(new PlanRequestComponent { RequestId = request.Id, ClientId = group.Key,
                    Domain = plan.PlanType, PlanVersionId = plan.Id, ContentJson = await PlanWorkflowSnapshots.ContentAsync(db, plan, ct),
                    ProfileContextJson = "{}" });
                linked++;
            }
            db.PlanActivations.Add(new PlanActivation { Id = Guid.NewGuid(), ClientId = group.Key, RequestId = request.Id,
                IsLegacy = true, AcceptedAt = null, ActiveFrom = now });
            db.PlanWorkflowEvents.Add(new PlanWorkflowEvent { Id = Guid.NewGuid(), RequestId = request.Id,
                FromStatus = "", ToStatus = request.Status, OperationKey = "legacy-import", OccurredAt = now });
            clients++;
        }
        await db.SaveChangesAsync(ct);
        if (before != await db.PlanVersions.CountAsync(ct)) throw new InvalidOperationException("Legacy plan count changed during import.");
        await tx.CommitAsync(ct);
        return new(clients, linked, flagged);
    }
}
