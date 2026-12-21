using System.Text.RegularExpressions;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class AdminUserDirectory(LiftDbContext db)
{
    public static readonly string[] AllRoles = ["client", "coach", "nutritionist", "admin"];
    public static string[]? RequestedRoles(string question, string? previous = null)
    {
        const RegexOptions ignoreCase = RegexOptions.IgnoreCase;
        if (AdminAiConversationContext.NeedsDiscussion(question) || AdminAiSystemKnowledge.IsHowTo(question)) return null;
        if (Regex.IsMatch(question, @"صلاحيات|مهام|دور |يقدر|بيقدر|permissions|capabilities|responsibilities", ignoreCase)) return null;
        if (Regex.IsMatch(question, @"كيف|كيفية|كيفيه|أضيف|اضيف|إضافة|اضافة|\bhow\b", ignoreCase)) return null;
        if (Regex.IsMatch(question, "create|add |delete|remove|update|suspend|approve|reject|أضف|اضف|انشئ|أنشئ|احذف|عدّل|عدل|علّق|علق|شهاد|certificate|pdf|progress|تقدم|تقدّم|وزن|ايراد|إيراد|revenue|growth|نمو|تسجيل|subscription|اشتراك", ignoreCase)) return null;
        var roles = new List<string>();
        if (Regex.IsMatch(question, "coach|كوتش|مدرب", ignoreCase)) roles.Add("coach");
        if (Regex.IsMatch(question, "nutritionist|specialist|اخصائ|أخصائ", ignoreCase)) roles.Add("nutritionist");
        if (Regex.IsMatch(question, "client|customer|كلاينت|عميل|عملاء|زبائن", ignoreCase)) roles.Add("client");
        if (Regex.IsMatch(question, @"\badmins?\b|الأدمن|الادمن|المدراء", ignoreCase)) roles.Add("admin");
        if (roles.Count > 0) return roles.ToArray();
        if (Regex.IsMatch(question, "users|المستخدمين|المستخدمون|كل الحسابات|جميع الحسابات|all accounts|all people", ignoreCase)) return AllRoles.ToArray();
        if (previous is not null && RequestedRoles(previous) is not null && Regex.IsMatch(question, "الاثنين|الإثنين|الاتنين|both", ignoreCase)) return ["coach", "nutritionist"];
        return null;
    }

    public static string Reply(AdminAiUsersVm users, bool arabic)
    {
        var names = users.Roles.Select(role => role switch { "coach" => arabic ? "الكوتشات" : "coaches", "nutritionist" => arabic ? "أخصائيي التغذية" : "nutritionists", "client" => arabic ? "العملاء" : "clients", _ => arabic ? "الأدمن" : "admins" });
        var subject = users.Roles.Count == AllRoles.Length ? (arabic ? "كل المستخدمين" : "all users") : string.Join(arabic ? " و" : " and ", names);
        return arabic ? $"عدد {subject} في المنصة: {users.Total}، منهم {users.Active} نشطين. الجدول تحت فيه بياناتهم."
            : $"There are {users.Total} {subject} on the platform, including {users.Active} active accounts. Their details are in the table below.";
    }

    public async Task<AdminAiUsersVm> GetAsync(string[] roles, int page, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking().Where(x => roles.Contains(x.Role));
        var total = await query.CountAsync(ct);
        var active = await query.CountAsync(x => x.Status == "active", ct);
        const int pageSize = 50;
        var pages = Math.Max(1, (total + pageSize - 1) / pageSize);
        page = Math.Clamp(page, 1, pages);
        var rows = await query.OrderBy(x => x.FullName).ThenBy(x => x.Email).ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new AdminAiUserRow(x.Id, x.FullName, x.Email, x.Role, x.Status, x.CreatedAt)).ToListAsync(ct);
        return new(roles, total, active, page, pages, rows);
    }
}
