using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class NutritionVideoService(LiftDbContext db, IWebHostEnvironment environment) : INutritionVideoService
{
    private string Folder => Path.Combine(environment.ContentRootPath, "App_Data", "nutrition-videos");

    public async Task<List<NutritionVideoGuide>> ForNutritionistAsync(Guid id)
    {
        await SpecialistVideoSchema.EnsureNutritionAsync(db, environment);
        return await db.NutritionVideoGuides.AsNoTracking().Where(x => x.NutritionistId == id)
            .OrderByDescending(x => x.CreatedAt).Take(1000).ToListAsync();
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

    private Task<Guid[]> AssignedClientsAsync(Guid id, CancellationToken ct) => db.SpecialistAssignments.Where(a =>
        a.SpecialistId == id && a.SpecialistRole == "nutritionist" && a.Status == "active" &&
        db.Subscriptions.Any(s => s.Id == a.SubscriptionId && s.Status == "active")).Select(a => a.ClientId).Distinct().ToArrayAsync(ct);

    private static (Guid[] Clients, string? Error) Recipients(Guid[] assigned, bool everyone, IEnumerable<Guid> chosen)
    {
        var clients = everyone ? assigned : chosen.Distinct().ToArray();
        return clients.Length is 0 or > 100 ? ([], "Choose between 1 and 100 assigned clients.")
            : clients.Except(assigned).Any() ? ([], "A selected client is not assigned to you.") : (clients, null);
    }

    // The same video is stored once per client, so every change covers all of its rows.
    private async Task<List<NutritionVideoGuide>> CopiesAsync(Guid id, Guid guideId, CancellationToken ct)
    {
        var guide = await db.NutritionVideoGuides.SingleOrDefaultAsync(x => x.Id == guideId && x.NutritionistId == id, ct);
        return guide is null ? [] : await db.NutritionVideoGuides.Where(x => x.NutritionistId == id && x.MealName == guide.MealName &&
            x.Instructions == guide.Instructions && x.FileName == guide.FileName && x.YouTubeUrl == guide.YouTubeUrl).ToListAsync(ct);
    }

    private async Task DeleteUnusedAsync(IEnumerable<string> fileNames, CancellationToken ct)
    {
        foreach (var name in fileNames.Where(x => x.Length > 0).Distinct())
            if (!await db.NutritionVideoGuides.AnyAsync(x => x.FileName == name, ct)) SpecialistVideoStore.Delete(Folder, name);
    }

    public async Task<string?> SaveAsync(Guid id, NutritionVideoUploadForm form, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureNutritionAsync(db, environment, ct);
        var (clients, problem) = Recipients(await AssignedClientsAsync(id, ct), form.ShareWithAll, form.ClientIds);
        if (problem is not null) return problem;
        var (video, error) = await SpecialistVideoStore.SaveAsync(Folder, form.Video, form.VideoUrl, ct);
        if (video is null) return error;
        var meal = form.MealName.Trim();
        var previous = await db.NutritionVideoGuides.Where(x => x.NutritionistId == id && clients.Contains(x.ClientId) && x.MealName == meal).ToListAsync(ct);
        try
        {
            db.NutritionVideoGuides.RemoveRange(previous);
            db.NutritionVideoGuides.AddRange(clients.Select(client => new NutritionVideoGuide { Id = Guid.NewGuid(), NutritionistId = id,
                ClientId = client, MealName = meal, Instructions = form.Instructions.Trim(), FileName = video.FileName,
                ContentType = video.ContentType, YouTubeUrl = video.YouTubeUrl, CreatedAt = DateTimeOffset.UtcNow }));
            await db.SaveChangesAsync(ct);
        }
        catch { SpecialistVideoStore.Delete(Folder, video.FileName); throw; }
        await DeleteUnusedAsync(previous.Select(x => x.FileName), ct);
        return null;
    }

    public async Task<string?> ChangeVideoAsync(Guid id, SpecialistVideoChangeForm form, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureNutritionAsync(db, environment, ct);
        var copies = await CopiesAsync(id, form.Id, ct);
        if (copies.Count == 0) return "This video is no longer available.";
        var (video, error) = await SpecialistVideoStore.SaveAsync(Folder, form.Video, form.VideoUrl, ct);
        if (video is null) return error;
        var old = copies[0].FileName;
        try
        {
            foreach (var copy in copies) { copy.FileName = video.FileName; copy.ContentType = video.ContentType; copy.YouTubeUrl = video.YouTubeUrl; }
            await db.SaveChangesAsync(ct);
        }
        catch { SpecialistVideoStore.Delete(Folder, video.FileName); throw; }
        await DeleteUnusedAsync([old], ct);
        return null;
    }

    public async Task<string?> AssignAsync(Guid id, SpecialistVideoAssignForm form, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureNutritionAsync(db, environment, ct);
        var copies = await CopiesAsync(id, form.Id, ct);
        if (copies.Count == 0) return "This video is no longer available.";
        var assigned = await AssignedClientsAsync(id, ct);
        var (clients, problem) = Recipients(assigned, form.ShareWithAll, form.ClientIds);
        if (problem is not null) return problem;
        var source = copies[0];
        var ids = copies.Select(x => x.Id).ToArray();
        // One video per meal and client: another video for the same meal gives way to this one. Former clients' rows stay.
        var replaced = await db.NutritionVideoGuides.Where(x => x.NutritionistId == id && clients.Contains(x.ClientId) &&
            x.MealName == source.MealName && !ids.Contains(x.Id)).ToListAsync(ct);
        db.NutritionVideoGuides.RemoveRange(replaced);
        db.NutritionVideoGuides.RemoveRange(copies.Where(x => assigned.Contains(x.ClientId) && !clients.Contains(x.ClientId)));
        db.NutritionVideoGuides.AddRange(clients.Where(x => copies.All(c => c.ClientId != x)).Select(client => new NutritionVideoGuide
        {
            Id = Guid.NewGuid(), NutritionistId = id, ClientId = client, MealName = source.MealName, Instructions = source.Instructions,
            FileName = source.FileName, ContentType = source.ContentType, YouTubeUrl = source.YouTubeUrl, CreatedAt = source.CreatedAt
        }));
        await db.SaveChangesAsync(ct);
        await DeleteUnusedAsync(replaced.Select(x => x.FileName), ct);
        return null;
    }

    public async Task<bool> DeleteAsync(Guid id, Guid guideId, CancellationToken ct)
    {
        await SpecialistVideoSchema.EnsureNutritionAsync(db, environment, ct);
        var copies = await CopiesAsync(id, guideId, ct);
        if (copies.Count == 0) return false;
        db.NutritionVideoGuides.RemoveRange(copies);
        await db.SaveChangesAsync(ct);
        await DeleteUnusedAsync(copies.Select(x => x.FileName), ct);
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
