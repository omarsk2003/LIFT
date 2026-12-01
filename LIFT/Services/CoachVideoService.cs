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

    public async Task<string?> UploadAsync(Guid coachId, CoachVideoUploadForm form, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureCoachAsync(db, environment, ct);
        if (form.Video is null || form.Video.Length is < 12 or > 80L * 1024 * 1024)
            return "Choose a video up to 80 MB.";
        var recipients = form.ClientIds.Distinct().ToArray();
        if (!form.ShareWithAll && (recipients.Length == 0 || recipients.Length > 100))
            return "Choose between 1 and 100 assigned clients.";
        if (!form.ShareWithAll)
            foreach (var clientId in recipients)
                if (!await Assigned(coachId, clientId, ct)) return "A selected client is not assigned to you.";
        var extension = Path.GetExtension(form.Video.FileName).ToLowerInvariant();
        var contentType = extension switch { ".mp4" => "video/mp4", ".webm" => "video/webm", ".ogg" or ".ogv" => "video/ogg", _ => null };
        if (contentType is null) return "Use an MP4, WebM or Ogg video.";
        var header = new byte[12];
        await using (var source = form.Video.OpenReadStream())
            if (await source.ReadAsync(header, ct) != header.Length) return "The video file is invalid.";
        var valid = extension switch
        {
            ".mp4" => System.Text.Encoding.ASCII.GetString(header, 4, 4) == "ftyp",
            ".webm" => header.AsSpan(0, 4).SequenceEqual(new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }),
            _ => System.Text.Encoding.ASCII.GetString(header, 0, 4) == "OggS"
        };
        if (!valid) return "The video file is invalid.";

        Directory.CreateDirectory(Folder);
        var fileName = Guid.NewGuid().ToString("N") + extension;
        var path = Path.Combine(Folder, fileName);
        try
        {
            await using (var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await form.Video.CopyToAsync(target, ct);
            var guide = new CoachVideoGuide { Id = Guid.NewGuid(), CoachId = coachId,
                ShareWithAll = form.ShareWithAll, Exercise = form.Exercise.Trim(), Steps = form.Steps.Trim(),
                Cues = form.Cues.Trim(), Mistakes = form.Mistakes.Trim(), FileName = fileName,
                ContentType = contentType, CreatedAt = DateTimeOffset.UtcNow };
            db.CoachVideoGuides.Add(guide);
            if (!form.ShareWithAll) db.CoachVideoGuideClients.AddRange(recipients.Select(x =>
                new CoachVideoGuideClient { GuideId = guide.Id, ClientId = x }));
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch { if (File.Exists(path)) File.Delete(path); throw; }
    }

    public async Task<bool> DeleteAsync(Guid coachId, Guid guideId, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureCoachAsync(db, environment, ct);
        var guide = await db.CoachVideoGuides.SingleOrDefaultAsync(x => x.Id == guideId && x.CoachId == coachId, ct);
        if (guide is null) return false;
        db.CoachVideoGuides.Remove(guide);
        await db.SaveChangesAsync(ct);
        var path = Path.Combine(Folder, guide.FileName);
        if (File.Exists(path)) File.Delete(path);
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
