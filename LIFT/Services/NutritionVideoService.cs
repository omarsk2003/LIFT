using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class NutritionVideoService(LiftDbContext db, IWebHostEnvironment environment) : INutritionVideoService
{
    private string Folder => Path.Combine(environment.ContentRootPath, "App_Data", "nutrition-videos");
    private Task<bool> Assigned(Guid specialistId, Guid clientId, CancellationToken ct) => db.SpecialistAssignments.AnyAsync(a =>
        a.SpecialistId == specialistId && a.ClientId == clientId && a.SpecialistRole == "nutritionist" && a.Status == "active" &&
        db.Subscriptions.Any(s => s.Id == a.SubscriptionId && s.Status == "active"), ct);

    public async Task<List<NutritionVideoGuide>> ForNutritionistAsync(Guid id)
    {
        await SpecialistVideoSchema.EnsureNutritionAsync(db, environment);
        return await db.NutritionVideoGuides.AsNoTracking().Where(x => x.NutritionistId == id)
            .OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync();
    }
    public async Task<List<NutritionVideoGuide>> ForClientAsync(Guid id)
    {
        await SpecialistVideoSchema.EnsureNutritionAsync(db, environment);
        return await db.NutritionVideoGuides.AsNoTracking()
        .Where(x => x.ClientId == id && db.SpecialistAssignments.Any(a => a.ClientId == id &&
            a.SpecialistId == x.NutritionistId && a.SpecialistRole == "nutritionist" && a.Status == "active" &&
            db.Subscriptions.Any(s => s.Id == a.SubscriptionId && s.Status == "active")))
        .OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync();
    }

    public async Task<string?> SaveAsync(Guid id, NutritionVideoUploadForm form, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureNutritionAsync(db, environment, ct);
        if (!await Assigned(id, form.ClientId, ct)) return "The selected client is not assigned to you.";
        if (form.Video is null || form.Video.Length is < 12 or > 80L * 1024 * 1024) return "Choose a video up to 80 MB.";
        var extension = Path.GetExtension(form.Video.FileName).ToLowerInvariant();
        var contentType = extension switch { ".mp4" => "video/mp4", ".webm" => "video/webm", ".ogg" or ".ogv" => "video/ogg", _ => null };
        if (contentType is null) return "Use an MP4, WebM or Ogg video.";
        var header = new byte[12];
        await using (var source = form.Video.OpenReadStream())
            if (await source.ReadAsync(header, ct) != header.Length) return "The video file is invalid.";
        var valid = extension switch { ".mp4" => System.Text.Encoding.ASCII.GetString(header, 4, 4) == "ftyp",
            ".webm" => header.AsSpan(0, 4).SequenceEqual(new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }),
            _ => System.Text.Encoding.ASCII.GetString(header, 0, 4) == "OggS" };
        if (!valid) return "The video file is invalid.";
        Directory.CreateDirectory(Folder);
        var fileName = Guid.NewGuid().ToString("N") + extension;
        var path = Path.Combine(Folder, fileName);
        try
        {
            await using (var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await form.Video.CopyToAsync(target, ct);
            var previous = await db.NutritionVideoGuides.Where(x => x.NutritionistId == id && x.ClientId == form.ClientId && x.MealName == form.MealName.Trim()).ToListAsync(ct);
            db.NutritionVideoGuides.RemoveRange(previous);
            db.NutritionVideoGuides.Add(new NutritionVideoGuide { Id = Guid.NewGuid(), NutritionistId = id,
                ClientId = form.ClientId, MealName = form.MealName.Trim(), Instructions = form.Instructions.Trim(),
                FileName = fileName, ContentType = contentType, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(ct);
            foreach (var old in previous) { var oldPath = Path.Combine(Folder, old.FileName); if (File.Exists(oldPath)) File.Delete(oldPath); }
            return null;
        }
        catch { if (File.Exists(path)) File.Delete(path); throw; }
    }

    public async Task<bool> DeleteAsync(Guid id, Guid guideId, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureNutritionAsync(db, environment, ct);
        var guide = await db.NutritionVideoGuides.SingleOrDefaultAsync(x => x.Id == guideId && x.NutritionistId == id, ct);
        if (guide is null) return false;
        db.NutritionVideoGuides.Remove(guide); await db.SaveChangesAsync(ct);
        var path = Path.Combine(Folder, guide.FileName); if (File.Exists(path)) File.Delete(path);
        return true;
    }
    public async Task<(Stream Stream, string ContentType)?> OpenForNutritionistAsync(Guid id, Guid guideId, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureNutritionAsync(db, environment, ct);
        return Open(await db.NutritionVideoGuides.AsNoTracking().SingleOrDefaultAsync(x => x.Id == guideId && x.NutritionistId == id, ct));
    }
    public async Task<(Stream Stream, string ContentType)?> OpenForClientAsync(Guid id, Guid guideId, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureNutritionAsync(db, environment, ct);
        return Open(await db.NutritionVideoGuides.AsNoTracking().SingleOrDefaultAsync(x => x.Id == guideId && x.ClientId == id &&
            db.SpecialistAssignments.Any(a => a.ClientId == id && a.SpecialistId == x.NutritionistId &&
                a.SpecialistRole == "nutritionist" && a.Status == "active" && db.Subscriptions.Any(s => s.Id == a.SubscriptionId && s.Status == "active")), ct));
    }
    private (Stream Stream, string ContentType)? Open(NutritionVideoGuide? guide)
    {
        if (guide is null) return null;
        var path = Path.Combine(Folder, guide.FileName);
        return File.Exists(path) ? (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read), guide.ContentType) : null;
    }
}
