using System.Text.RegularExpressions;

namespace LIFT.Services;

public static class AdminStatisticsRequest
{
    public static string Reply(string question, LIFT.Models.AdminDashboardVm stats, IReadOnlyDictionary<string, int> totals, string? requestedFocus = null)
    {
        var arabic = AiResponseLanguage.IsArabic(question);
        var focus = requestedFocus ?? Focus(question);
        if (focus == "revenue")
        {
            var year = stats.MonthlyRevenue.Select(x => x.Year).DefaultIfEmpty(DateTime.UtcNow.Year).Max();
            var usd = stats.MonthlyRevenue.Where(x => x.Year == year && x.Currency == "USD").Sum(x => x.Total);
            return arabic ? $"إجمالي الإيرادات المعروضة لسنة {year}: {usd:0.00} USD. بتقدر تحوّلها للدينار من الرسم تحت."
                : $"Revenue for {year} is {usd:0.00} USD. You can switch the chart to JOD below.";
        }
        var results = new List<string>();
        void Count(string role, string arabicName, string englishName, int active)
        {
            var total = totals.GetValueOrDefault(role);
            results.Add(arabic ? $"عدد {arabicName} في المنصة: {total}، منهم {active} نشطين." : $"There are {total} {englishName} on the platform, including {active} active accounts.");
        }
        if (focus == "accounts" && Regex.IsMatch(question, "coach|كوتش|مدرب", RegexOptions.IgnoreCase)) Count("coach", "الكوتشات", "coaches", stats.ActiveCoaches);
        if (focus == "accounts" && Regex.IsMatch(question, "nutritionist|اخصائ|أخصائ", RegexOptions.IgnoreCase)) Count("nutritionist", "أخصائيي التغذية", "nutritionists", stats.ActiveNutritionists);
        if (Regex.IsMatch(question, "client|عميل|عملاء", RegexOptions.IgnoreCase) && focus == "accounts") Count("client", "العملاء", "clients", stats.ActiveClients);
        if (results.Count > 0) return string.Join("\n", results) + (arabic ? "\nالرسم تحت بيوضّح توزيع الحسابات النشطة." : "\nThe chart below shows the active account breakdown.");
        return arabic
            ? $"الحسابات النشطة: {stats.ActiveClients} عميل، {stats.ActiveCoaches} كوتش، و{stats.ActiveNutritionists} أخصائي تغذية. الاشتراكات النشطة: {stats.ActiveSubscriptions}. عرضتلك الرسومات المطلوبة تحت."
            : $"There are {stats.ActiveClients} active clients, {stats.ActiveCoaches} active coaches, {stats.ActiveNutritionists} active nutritionists, and {stats.ActiveSubscriptions} active subscriptions. The requested charts are below.";
    }

    public static string? Focus(string question, string? previousQuestion)
    {
        if (AdminAiConversationContext.NeedsDiscussion(question)) return null;
        var direct = Focus(question);
        if (direct is not null) return direct;
        if (Focus(previousQuestion ?? "") is not null && question.Length < 100 &&
            Regex.IsMatch(question.Trim(), @"^(و|and\b|what about\b)", RegexOptions.IgnoreCase) &&
            Regex.IsMatch(question, "coach|nutritionist|client|كوتش|مدرب|اخصائ|أخصائ|عملاء|عميل", RegexOptions.IgnoreCase))
            return Focus("كم عدد " + question);
        return null;
    }

    public static string? Focus(string question)
    {
        if (AdminAiConversationContext.NeedsDiscussion(question)) return null;
        if (Regex.IsMatch(question, @"كيف|كيفية|كيفيه|أضيف|اضيف|إضافة|اضافة|\bhow\s+(?!many\b)", RegexOptions.IgnoreCase)) return null;
        if (Regex.IsMatch(question, "create|delete|remove|update|suspend|approve|reject|أضف|اضف|انشئ|أنشئ|احذف|عدّل|عدل|علّق|علق", RegexOptions.IgnoreCase)) return null;
        if (!Regex.IsMatch(question, "إحص|احص|statistic|analytics|chart|graph|plot|count|total|how many|number of|percentage|distribution|breakdown|trend|revenue|growth|رسم|رسوم|مخطط|نمو|ايراد|إيراد|دخل|عدد|كم|نسب|توزيع", RegexOptions.IgnoreCase)) return null;
        if (Regex.IsMatch(question, "revenue|income|ايراد|إيراد|دخل", RegexOptions.IgnoreCase)) return "revenue";
        if (Regex.IsMatch(question, "growth|registration|نمو|تسجيل", RegexOptions.IgnoreCase)) return "growth";
        if (Regex.IsMatch(question, "subscription|subscriber|plan|اشتراك|اشتراكات|مشترك|باق", RegexOptions.IgnoreCase)) return "subscriptions";
        if (Regex.IsMatch(question, "client|coach|nutritionist|account|عميل|عملاء|كوتش|مدرب|اخصائ|أخصائ|حساب", RegexOptions.IgnoreCase)) return "accounts";
        return "all";
    }
}
