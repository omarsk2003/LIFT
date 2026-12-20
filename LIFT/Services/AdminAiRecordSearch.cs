using System.Text.RegularExpressions;

namespace LIFT.Services;

public static class AdminAiRecordSearch
{
    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "for", "and", "client", "coach", "nutritionist", "specialist", "admin", "account", "user", "please",
        "show", "find", "update", "edit", "change", "status", "suspend", "block", "active", "suspended", "blocked", "create",
        "progress", "report", "email", "name", "phone", "why", "how", "what", "about", "their", "this", "with", "from",
        "العميل", "عميل", "الكوتش", "كوتش", "المدرب", "مدرب", "اعرض", "اعرضلي", "اظهر", "أظهر", "ابحث", "عن", "حساب",
        "عدل", "عدّل", "غير", "غيّر", "حالة", "حاله", "احظر", "علق", "علّق", "المستخدم", "الأخصائي", "الاخصائي",
        "ليش", "لماذا", "كيف", "كم", "عدد", "بدي", "أريد", "اريد", "من", "في", "على", "لو", "سمحت"
    };

    public static string[] NameTokens(string text) => Regex.Matches(text, @"[\p{L}]{3,}")
        .Select(x => x.Value).Where(x => !StopWords.Contains(x)).Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToArray();

    public static IEnumerable<T> Relevant<T>(IEnumerable<T> records, string question, Func<T, string> text)
    {
        var tokens = NameTokens(question);
        return records.OrderByDescending(row =>
        {
            var value = text(row);
            return Regex.Matches(value, @"[\p{L}\p{N}@._-]+")
                .Sum(part => question.Contains(part.Value, StringComparison.OrdinalIgnoreCase) ? part.Length : 0)
                + tokens.Count(token => value.Contains(token, StringComparison.OrdinalIgnoreCase));
        });
    }
}
