using System.Text.RegularExpressions;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class AdminAiLookup(LiftDbContext db)
{
    public static string? Kind(string question)
    {
        if (AdminAiSystemKnowledge.IsHowTo(question) || AdminAiConversationContext.NeedsDiscussion(question)) return null;
        if (Regex.IsMatch(question, "delete|remove|update|create|احذف|عدّل|عدل|أضف|اضف", RegexOptions.IgnoreCase)) return null;
        if (Regex.IsMatch(question, "progress|تقدم|تقدّم|قياسات|وزن", RegexOptions.IgnoreCase)) return "progress";
        if (Regex.IsMatch(question, "certificate|certification|شهاد|pdf", RegexOptions.IgnoreCase)) return "certificates";
        return null;
    }

    public static IReadOnlyList<AdminAiPersonVm> Match(string question, IReadOnlyList<AdminAiPersonVm> people)
    {
        var emails = Regex.Matches(question, @"[A-Za-z0-9.!#$%&'*+/=?^_`{|}~-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}")
            .Select(x => x.Value.TrimEnd('.')).ToArray();
        if (emails.Length > 0)
            return people.Where(p => emails.Contains(p.Email, StringComparer.OrdinalIgnoreCase)).ToArray();
        var exact = people.Where(p => Regex.IsMatch(question, @"(?<![\p{L}\p{N}])" + Regex.Escape(p.Name) + @"(?![\p{L}\p{N}])", RegexOptions.IgnoreCase)).ToArray();
        if (exact.Length > 0)
        {
            var longest = exact.Max(x => x.Name.Length);
            return exact.Where(x => x.Name.Length == longest).ToArray();
        }
        // Partial names are useful, but multiple matches must be selected by the admin.
        var text = Regex.Replace(question, @"\b(show|display|view|give|me|the|of|for|a|an|client|customer|coach|nutritionist|specialist|certificate|certificates|certification|progress|pdf|please|اعرضلي|اظهرلي|أظهرلي|اعطيني|أعطيني|اعرض|اظهر|أظهر|عرض|بدي|اريد|أريد|شهادة|شهاده|شهادات|الكوتش|كوتش|المدرب|مدرب|الأخصائية|الاخصائية|الاخصائيه|الأخصائي|الاخصائي|العميل|عميل|تقدم|تقدّم|تقدمه|تقدّمها|تقدمه|لعميل|للعميل|معين|اسمه|اسمها|بالاسم|بالايميل|لو|سمحت)\b", " ", RegexOptions.IgnoreCase);
        var tokens = Regex.Matches(text, @"[\p{L}\p{N}]+").Select(x => x.Value).Where(x => x.Length >= 2).ToArray();
        return tokens.Length == 0 ? [] : people.Where(p => tokens.All(t => p.Name.Contains(t, StringComparison.OrdinalIgnoreCase))).ToArray();
    }

    public async Task<AdminAiLookupVm?> FindAsync(string question, CancellationToken ct)
    {
        var kind = Kind(question);
        if (kind is null) return null;
        var people = await db.Users.AsNoTracking()
            .Where(x => kind == "progress" ? x.Role == "client" : x.Role == "coach" || x.Role == "nutritionist")
            .OrderBy(x => x.FullName).ThenBy(x => x.Email)
            .Select(x => new AdminAiPersonVm(x.Id, x.FullName, x.Email, x.Role)).ToListAsync(ct);
        var matches = Match(question, people);
        if (matches.Count == 1) return await GetAsync(kind, matches[0].Id, ct);
        return new() { Kind = kind, Matches = matches.Take(20).ToArray(), Message = matches.Count == 0
            ? "No matching person found. Enter their full name or exact email address."
            : "More than one person matches. Choose the correct account by name and email." };
    }

    public async Task<AdminAiLookupVm?> GetAsync(string kind, Guid personId, CancellationToken ct)
    {
        if (kind is not ("progress" or "certificates")) return null;
        var person = await db.Users.AsNoTracking()
            .Where(x => x.Id == personId && (kind == "progress" ? x.Role == "client" : x.Role == "coach" || x.Role == "nutritionist"))
            .Select(x => new AdminAiPersonVm(x.Id, x.FullName, x.Email, x.Role)).SingleOrDefaultAsync(ct);
        if (person is null) return null;
        var result = new AdminAiLookupVm { Kind = kind, Person = person };
        if (kind == "certificates")
        {
            result.Certificates = await db.SpecialistCertificates.AsNoTracking().Where(x => x.SpecialistId == personId)
                .OrderByDescending(x => x.UploadedAt).ThenBy(x => x.Id)
                .Select(x => new AdminCertificateVm(x.Id, x.OriginalFileName, x.UploadedAt)).ToListAsync(ct);
            result.Message = result.Certificates.Count == 0 ? "This specialist has no uploaded PDF certificates." : "Uploaded PDF certificates";
        }
        else
        {
            var now = DateTimeOffset.UtcNow;
            result.Measurements = (await db.Measurements.AsNoTracking().Where(x => x.ClientId == personId && x.RecordedAt <= now)
                .OrderByDescending(x => x.RecordedAt).ThenByDescending(x => x.Id).Take(30).ToListAsync(ct)).Reverse<ClientMeasurement>().ToArray();
            var today = DateOnly.FromDateTime(now.UtcDateTime);
            var since = today.AddDays(-27);
            result.Activities = await db.ActivityLogs.AsNoTracking().Where(x => x.ClientId == personId && x.ActivityDate >= since && x.ActivityDate <= today)
                .OrderBy(x => x.ActivityDate).ThenBy(x => x.Id).ToListAsync(ct);
            result.Message = "Latest 30 measurement records and activity from the last 28 days · UTC";
        }
        return result;
    }
}
