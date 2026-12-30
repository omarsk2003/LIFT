using System.Text.RegularExpressions;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;
namespace LIFT.Services;

public static class AdminAiLiveDirectory
{
    public static async Task<AdminAiVm?> AnswerAsync(LiftDbContext db, string question, string? previous, CancellationToken ct)
    {
        var text = question.ToLowerInvariant();
        if (Regex.IsMatch(text, @"\b(create|delete|remove|update|change|suspend|approve|reject)\b|احذف|عدل|أنشئ|انشئ")) return null;
        var plans = Regex.IsMatch(text, "subscr|sups|supsc|suscr|premium|preimum|plan|اشتراك|باقة");
        var people = Regex.IsMatch(text, "client|coach|nutrition|omar|عميل|عملاء|مدرب|تغذية|عمر");
        if (!people && !(plans && Regex.IsMatch(text,"them|their|each|منهم"))) return null;
        if (AdminAiConversationContext.NeedsDiscussion(question) || AdminAiSystemKnowledge.IsHowTo(question)) return null;
        var role = Regex.IsMatch(text,"client|عميل|عملاء") ? "client" : Regex.IsMatch(text,"coach|مدرب") ? "coach" : Regex.IsMatch(text,"nutritionist|nutritionists|اخصائي|أخصائي") ? "nutritionist" : "client";
        var query = db.Users.AsNoTracking().Where(x => x.Role == role);
        if (Regex.IsMatch(text,"omar|عمر") || (Regex.IsMatch(text,"them|their|each|منهم") && Regex.IsMatch(previous ?? "","omar|عمر",RegexOptions.IgnoreCase)))
            query = query.Where(x => x.FullName.Contains("Omar") || x.FullName.Contains("عمر"));
        if (Regex.IsMatch(text,"premium|preimum"))
            query = query.Where(x => db.Subscriptions.Any(s => s.ClientId == x.Id && s.Status == "active" && db.SubscriptionPlans.Any(p => p.Id == s.PlanId && p.Code == "premium")));
        if (Regex.IsMatch(text, @"\bactive\b|نشط")) query = query.Where(x => x.Status == "active");
        if (Regex.IsMatch(text, @"\bpending\b|معلق|قيد")) query = query.Where(x => x.Status == "pending");
        var total = await query.CountAsync(ct);
        var users = await query.OrderBy(x => x.FullName).ThenBy(x=>x.Id).Take(50).Select(x=>new {x.Id,x.FullName,x.Email,x.Status}).ToListAsync(ct);
        var ids = users.Select(x=>x.Id).ToArray();
        var rows = await (from s in db.Subscriptions.AsNoTracking() join p in db.SubscriptionPlans on s.PlanId equals p.Id where ids.Contains(s.ClientId) orderby s.StartsAt descending select new {s.ClientId,p.Name,s.Status}).ToListAsync(ct);
        var arabic = AiResponseLanguage.IsArabic(question);
        var roleName = role == "coach" ? "مدرب" : role == "nutritionist" ? "أخصائي تغذية" : "عميل";
        string Status(string value) => !arabic ? value : value switch
        {
            "active" => "نشط", "pending" => "قيد الانتظار", "expired" => "منتهي",
            "suspended" => "موقوف", "cancelled" => "ملغى", "blocked" => "محظور", _ => value
        };
        var answer = (arabic ? $"نتائج قاعدة البيانات: {total} حساب {roleName} مطابق. المعروض: {users.Count}.\n"
            : $"Live database results: {total} matching {role} accounts. Showing {users.Count}.\n") +
            string.Join("\n", users.Select(u => $"{u.FullName} ({u.Email}) — " + (arabic ? "حالة الحساب: " : "account: ") + Status(u.Status) +
                (role == "client" ? (arabic ? "؛ الاشتراكات: " : "; subscriptions: ") +
                    (rows.Any(r => r.ClientId == u.Id) ? string.Join(", ", rows.Where(r => r.ClientId == u.Id).Take(5).Select(r => $"{r.Name} ({Status(r.Status)})"))
                        : arabic ? "لا يوجد اشتراك مسجل" : "no subscription recorded") : "")));
        return new() {Question=question,Answer=answer};
    }
}


