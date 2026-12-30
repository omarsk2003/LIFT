using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class CoachVideoService(LiftDbContext db, IWebHostEnvironment environment) : ICoachVideoService
{
    private string Folder => Path.Combine(environment.ContentRootPath, "App_Data", "coach-videos");

    private Task<bool> Assigned(Guid coachId, Guid clientId, CancellationToken ct) => db.SpecialistAssignments.AnyAsync(a =>
        a.SpecialistId == coachId && a.ClientId == clientId && a.SpecialistRole == "coach" && a.Status == "active" &&
        db.Subscriptions.Any(s => s.Id == a.SubscriptionId && s.Status == "active"), ct);

    public async Task<List<CoachVideoGuide>> ForCoachAsync(Guid coachId)
    {
        await SpecialistVideoSchema.EnsureCoachAsync(db, environment);
        return await db.CoachVideoGuides.AsNoTracking().Where(x => x.CoachId == coachId)
            .OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync();
    }

    public async Task<List<CoachVideoGuide>> ForClientAsync(Guid clientId)
    {
        await SpecialistVideoSchema.EnsureCoachAsync(db, environment);
        return await db.CoachVideoGuides.AsNoTracking()
        .Where(x => (x.ShareWithAll || db.CoachVideoGuideClients.Any(g => g.GuideId == x.Id && g.ClientId == clientId)) && db.SpecialistAssignments.Any(a =>
            a.ClientId == clientId && a.SpecialistId == x.CoachId && a.SpecialistRole == "coach" && a.Status == "active" &&
            db.Subscriptions.Any(s => s.Id == a.SubscriptionId && s.Status == "active")))
        .OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync();
    }

    public async Task<List<CoachVideoGuideClient>> ClientsForCoachAsync(Guid coachId)
    {
        await SpecialistVideoSchema.EnsureCoachAsync(db, environment);
        return await db.CoachVideoGuideClients.AsNoTracking()
            .Where(x => db.CoachVideoGuides.Any(g => g.Id == x.GuideId && g.CoachId == coachId)).ToListAsync();
    }

    private async Task<string?> RecipientErrorAsync(Guid coachId, bool everyone, Guid[] recipients, CancellationToken ct)
    {
        if (everyone) return null;
        if (recipients.Length is 0 or > 100) return "Choose between 1 and 100 assigned clients.";
        foreach (var clientId in recipients)
            if (!await Assigned(coachId, clientId, ct)) return "A selected client is not assigned to you.";
        return null;
    }

    public async Task<string?> UploadAsync(Guid coachId, CoachVideoUploadForm form, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureCoachAsync(db, environment, ct);
        var recipients = form.ClientIds.Distinct().ToArray();
        if (await RecipientErrorAsync(coachId, form.ShareWithAll, recipients, ct) is { } problem) return problem;
        var (video, error) = await SpecialistVideoStore.SaveAsync(Folder, form.Video, form.VideoUrl, ct);
        if (video is null) return error;
        try
        {
            var guide = new CoachVideoGuide { Id = Guid.NewGuid(), CoachId = coachId,
                ShareWithAll = form.ShareWithAll, Exercise = form.Exercise.Trim(), Steps = form.Steps.Trim(),
                Cues = form.Cues.Trim(), Mistakes = form.Mistakes.Trim(), FileName = video.FileName,
                ContentType = video.ContentType, YouTubeUrl = video.YouTubeUrl, CreatedAt = DateTimeOffset.UtcNow };
            db.CoachVideoGuides.Add(guide);
            if (!form.ShareWithAll) db.CoachVideoGuideClients.AddRange(recipients.Select(x =>
                new CoachVideoGuideClient { GuideId = guide.Id, ClientId = x }));
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch { SpecialistVideoStore.Delete(Folder, video.FileName); throw; }
    }

    public async Task<string?> ChangeVideoAsync(Guid coachId, SpecialistVideoChangeForm form, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureCoachAsync(db, environment, ct);
        var guide = await db.CoachVideoGuides.SingleOrDefaultAsync(x => x.Id == form.Id && x.CoachId == coachId, ct);
        if (guide is null) return "This video is no longer available.";
        var (video, error) = await SpecialistVideoStore.SaveAsync(Folder, form.Video, form.VideoUrl, ct);
        if (video is null) return error;
        var old = guide.FileName;
        try
        {
            guide.FileName = video.FileName; guide.ContentType = video.ContentType; guide.YouTubeUrl = video.YouTubeUrl;
            await db.SaveChangesAsync(ct);
        }
        catch { SpecialistVideoStore.Delete(Folder, video.FileName); throw; }
        SpecialistVideoStore.Delete(Folder, old);
        return null;
    }

    public async Task<string?> AssignAsync(Guid coachId, SpecialistVideoAssignForm form, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureCoachAsync(db, environment, ct);
        var guide = await db.CoachVideoGuides.SingleOrDefaultAsync(x => x.Id == form.Id && x.CoachId == coachId, ct);
        if (guide is null) return "This video is no longer available.";
        var recipients = form.ClientIds.Distinct().ToArray();
        if (await RecipientErrorAsync(coachId, form.ShareWithAll, recipients, ct) is { } problem) return problem;
        var current = await db.CoachVideoGuideClients.Where(x => x.GuideId == guide.Id).ToListAsync(ct);
        var wanted = form.ShareWithAll ? [] : recipients;
        guide.ShareWithAll = form.ShareWithAll;
        db.CoachVideoGuideClients.RemoveRange(current.Where(x => !wanted.Contains(x.ClientId)));
        db.CoachVideoGuideClients.AddRange(wanted.Where(x => current.All(c => c.ClientId != x))
            .Select(x => new CoachVideoGuideClient { GuideId = guide.Id, ClientId = x }));
        await db.SaveChangesAsync(ct);
        return null;
    }

    public async Task<bool> DeleteAsync(Guid coachId, Guid guideId, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureCoachAsync(db, environment, ct);
        var guide = await db.CoachVideoGuides.SingleOrDefaultAsync(x => x.Id == guideId && x.CoachId == coachId, ct);
        if (guide is null) return false;
        db.CoachVideoGuides.Remove(guide);
        await db.SaveChangesAsync(ct);
        SpecialistVideoStore.Delete(Folder, guide.FileName);
        return true;
    }

    public async Task<(Stream Stream, string ContentType)?> OpenForCoachAsync(Guid coachId, Guid guideId, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureCoachAsync(db, environment, ct);
        var guide = await db.CoachVideoGuides.AsNoTracking().SingleOrDefaultAsync(x => x.Id == guideId && x.CoachId == coachId, ct);
        return Open(guide);
    }

    public async Task<(Stream Stream, string ContentType)?> OpenForClientAsync(Guid clientId, Guid guideId, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureCoachAsync(db, environment, ct);
        var guide = await db.CoachVideoGuides.AsNoTracking().SingleOrDefaultAsync(x => x.Id == guideId &&
            (x.ShareWithAll || db.CoachVideoGuideClients.Any(g => g.GuideId == x.Id && g.ClientId == clientId)) && db.SpecialistAssignments.Any(a =>
                a.ClientId == clientId && a.SpecialistId == x.CoachId && a.SpecialistRole == "coach" && a.Status == "active" &&
                db.Subscriptions.Any(s => s.Id == a.SubscriptionId && s.Status == "active")), ct);
        return Open(guide);
    }

    private (Stream Stream, string ContentType)? Open(CoachVideoGuide? guide)
    {
        if (guide is null) return null;
        var path = Path.Combine(Folder, guide.FileName);
        return File.Exists(path) ? (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read), guide.ContentType) : null;
    }
}
