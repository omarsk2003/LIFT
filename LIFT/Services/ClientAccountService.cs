using System.ComponentModel.DataAnnotations;
using LIFT.Data;
using LIFT.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

/// <summary>A person's own account: contact details, photo and password. Coaches and nutritionists share the photo and password rules.</summary>
public sealed class ClientAccountService(LiftDbContext db, ClientAiWorkflowSchema schema, IPasswordHasher<LiftUser> hasher,
    IWebHostEnvironment environment, TimeProvider clock, ILogger<ClientAccountService> logger)
{
    public const int MaxPhotoBytes = 5 * 1024 * 1024;
    // Kept outside wwwroot so a photo is only served after an access check.
    private string Folder => Path.Combine(environment.ContentRootPath, "App_Data", "profile-photos");

    public async Task<ClientAccountVm> GetAsync(Guid id, CancellationToken ct)
    {
        await schema.EnsureAsync(db, ct);
        var user = await db.Users.AsNoTracking().SingleAsync(x => x.Id == id && x.Role == "client", ct);
        var profile = await db.ClientProfiles.AsNoTracking().SingleAsync(x => x.UserId == id, ct);
        var details = await PlanDetailsAsync(id, ct);
        var trains = await db.ClientTrainingDays.AnyAsync(x => x.ClientId == id, ct);
        var plan = await (from sub in db.Subscriptions join item in db.SubscriptionPlans on sub.PlanId equals item.Id
            where sub.ClientId == id && sub.Status == "active" orderby sub.StartsAt descending select item.Name).FirstOrDefaultAsync(ct);
        (string Label, int Step, bool Filled)[] items = [
            ("Phone", 0, !string.IsNullOrWhiteSpace(user.Phone)), 
            ("Primary goal", 1, !string.IsNullOrWhiteSpace(profile.Goal)),
            ("Sex", 2, details?.Sex is not null), ("Birth date", 2, profile.BirthDate is not null), ("Starting weight", 2, profile.StartingWeightKg is not null),
            ("Height", 2, profile.HeightCm is not null), ("Fitness level", 2, !string.IsNullOrWhiteSpace(profile.FitnessLevel)),
            ("Activity level", 2, !string.IsNullOrWhiteSpace(profile.ActivityLevel)),
            ("Workout location", 3, !string.IsNullOrWhiteSpace(profile.TrainingLocation)), ("Workout days", 3, trains),
            ("Available time", 3, profile.SessionMinutes is not null), ("Special diet", 3, details?.MedicalDietStatus is not null)];
        return new(user.FullName, user.Email, user.Phone, user.PhotoUrl, !string.IsNullOrEmpty(user.PasswordHash), user.CreatedAt,
            plan ?? "Free Plan", items.Count(x => x.Filled) * 100 / items.Length,
            items.Where(x => !x.Filled).Select(x => new MissingProfileItem(x.Label, x.Step)).ToArray());
    }

    public async Task SavePersonalInfoAsync(Guid id, ClientPersonalInfoForm form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new(form), validateAllProperties: true);
        var user = await db.Users.SingleAsync(x => x.Id == id && x.Role == "client", ct);
        user.FullName = form.FullName.Trim();
        user.Phone = string.IsNullOrWhiteSpace(form.Phone) ? null : form.Phone.Trim();
        await db.SaveChangesAsync(ct);
    }

    public async Task<ClientPersonalDetails?> PlanDetailsAsync(Guid id, CancellationToken ct)
    {
        await schema.EnsureAsync(db, ct);
        return await db.ClientPersonalDetails.AsNoTracking().SingleOrDefaultAsync(x => x.ClientId == id, ct);
    }

    /// <summary>Saves the profile answers that only the plan generator uses.</summary>
    public async Task SavePlanDetailsAsync(Guid id, string? sex, string? medicalDietStatus, CancellationToken ct)
    {
        if (sex is not (null or "" or "male" or "female") || medicalDietStatus is not (null or "" or "none" or "has" or "unsure"))
            throw new ValidationException("Invalid profile answer.");
        await schema.EnsureAsync(db, ct);
        var details = await db.ClientPersonalDetails.SingleOrDefaultAsync(x => x.ClientId == id, ct);
        if (details is null) db.ClientPersonalDetails.Add(details = new() { ClientId = id });
        details.Sex = string.IsNullOrEmpty(sex) ? null : sex;
        details.MedicalDietStatus = string.IsNullOrEmpty(medicalDietStatus) ? null : medicalDietStatus;
        details.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Returns an error to show, or null with the new sign-in version when the password changed.</summary>
    public async Task<(string? Error, int AuthVersion)> ChangePasswordAsync(Guid id, ClientPasswordForm form, CancellationToken ct, string role = "client")
    {
        var user = await db.Users.AsNoTracking().SingleAsync(x => x.Id == id && x.Role == role && x.Status == "active", ct);
        if (string.IsNullOrEmpty(user.PasswordHash)) return ("This account signs in with Google. Use the password reset email to add a password.", 0);
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, form.CurrentPassword) == PasswordVerificationResult.Failed)
            return ("Current password is incorrect.", 0);
        if (form.NewPassword == form.CurrentPassword) return ("Choose a password different from the current one.", 0);
        var hash = hasher.HashPassword(user, form.NewPassword);
        // The version change signs out every other device; the caller refreshes this one.
        var changed = await db.Users.Where(x => x.Id == id && x.AuthVersion == user.AuthVersion && x.PasswordHash == user.PasswordHash)
            .ExecuteUpdateAsync(x => x.SetProperty(p => p.PasswordHash, hash).SetProperty(p => p.AuthVersion, p => p.AuthVersion + 1), ct);
        if (changed != 1) return ("Your account changed in another window. Reload the page and try again.", 0);
        logger.LogInformation("{Role} {UserId} changed own password", role, id);
        return (null, user.AuthVersion + 1);
    }

    public static string? PhotoExtension(ReadOnlySpan<byte> header) =>
        header.Length < 12 ? null
        : header[0] == 0xff && header[1] == 0xd8 && header[2] == 0xff ? ".jpg"
        : header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ? ".png"
        : header[..4].SequenceEqual("RIFF"u8) && header.Slice(8, 4).SequenceEqual("WEBP"u8) ? ".webp" : null;

    public async Task<string?> SavePhotoAsync(Guid id, IFormFile? photo, CancellationToken ct, string role = "client")
    {
        if (photo is null || photo.Length == 0) return "Choose a photo to upload.";
        if (photo.Length > MaxPhotoBytes) return "Choose a photo smaller than 5 MB.";
        using var memory = new MemoryStream();
        await photo.CopyToAsync(memory, ct);
        var bytes = memory.ToArray();
        // The content decides the type; the uploaded name is never used.
        if (PhotoExtension(bytes) is not { } extension) return "Use a JPG, PNG or WebP photo.";
        var user = await db.Users.SingleAsync(x => x.Id == id && x.Role == role, ct);
        Directory.CreateDirectory(Folder);
        var version = Guid.NewGuid().ToString("N");
        var path = Path.Combine(Folder, $"{id:N}-{version}{extension}");
        await File.WriteAllBytesAsync(path, bytes, ct);
        user.PhotoUrl = role switch { "coach" => "/Coach", "nutritionist" => "/Nutritionist", _ => "/Client" } + "/Photo?v=" + version;
        try { await db.SaveChangesAsync(ct); }
        catch { File.Delete(path); throw; }
        DeleteFiles(id, except: path);
        return null;
    }

    public async Task RemovePhotoAsync(Guid id, CancellationToken ct, string role = "client")
    {
        var user = await db.Users.SingleAsync(x => x.Id == id && x.Role == role, ct);
        user.PhotoUrl = null;
        await db.SaveChangesAsync(ct);
        DeleteFiles(id, except: null);
    }

    /// <summary>The caller must already have checked that the viewer may see this client.</summary>
    public (string Path, string ContentType)? FindPhoto(Guid id)
    {
        var path = Files(id).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        return path is null ? null : (path, Path.GetExtension(path) switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" });
    }

    /// <summary>A specialist's photo is part of the profile clients choose from, so any signed-in client may see it. Client photos are never returned here.</summary>
    public async Task<(string Path, string ContentType)?> FindSpecialistPhotoAsync(Guid id, CancellationToken ct) =>
        await db.Users.AnyAsync(x => x.Id == id && (x.Role == "coach" || x.Role == "nutritionist") && x.Status == "active" && x.PhotoUrl != null, ct) ? FindPhoto(id) : null;

    /// <summary>The address a client uses for a specialist's own uploaded photo.</summary>
    public static string? SpecialistPhotoUrl(Guid id, string? photoUrl) =>
        photoUrl?.IndexOf("/Photo?v=", StringComparison.Ordinal) is > 0 and var at ? $"/Client/SpecialistPhoto/{id}?v={photoUrl[(at + 9)..]}" : null;

    public Task<bool> IsAssignedAsync(Guid specialistId, string role, Guid clientId, CancellationToken ct) => db.SpecialistAssignments.AnyAsync(a =>
        a.SpecialistId == specialistId && a.ClientId == clientId && a.SpecialistRole == role && a.Status == "active" &&
        db.Subscriptions.Any(s => s.Id == a.SubscriptionId && s.Status == "active"), ct);

    private string[] Files(Guid id) => Directory.Exists(Folder) ? Directory.GetFiles(Folder, $"{id:N}-*") : [];

    private void DeleteFiles(Guid id, string? except)
    {
        foreach (var file in Files(id).Where(x => !string.Equals(x, except, StringComparison.OrdinalIgnoreCase)))
            try { File.Delete(file); }
            catch (IOException error) { logger.LogWarning(error, "An old profile photo could not be removed for {ClientId}", id); }
    }
}
