using System.Text.RegularExpressions;

namespace LIFT.Services;

public static class AdminAiConversationContext
{
    // These requests need explanation and reasoning, rather than a canned report.
    public static bool NeedsDiscussion(string question) => Regex.IsMatch(question,
        @"\b(why|explain|analy[sz]e|compare|recommend|suggest|improve|interpret|insights?|strategy)\b|ليش|لماذا|فسر|فسّر|اشرح|حلل|حلّل|تحليل|قارن|مقارن|اقترح|اقتراح|تنصح|نصيح|توصي|تحسين|استراتيجي",
        RegexOptions.IgnoreCase);

    public static IReadOnlyList<OllamaChatMessage> Messages(string system, string question, IReadOnlyList<LIFT.Models.AdminAiVm> history)
    {
        var messages = new List<OllamaChatMessage> { new("system", system) };
        // Keep both sides of the conversation, bounded similarly to client chat.
        foreach (var turn in history.TakeLast(6))
        {
            if (!string.IsNullOrWhiteSpace(turn.Question)) messages.Add(new("user", Clip(turn.Question)));
            if (!string.IsNullOrWhiteSpace(turn.Answer)) messages.Add(new("assistant", Clip(turn.Answer)));
        }
        messages.Add(new("user", question));
        return messages;
    }

    private static string Clip(string text) => text[..Math.Min(1400, text.Length)];

    public static string? ForRequest(string question, string? previous)
    {
        if (string.IsNullOrWhiteSpace(previous)) return null;
        if (AdminAiSystemKnowledge.IsHowTo(previous)) return null;
        // Completed reports provide no missing fields for a new operation.
        if (AdminUserDirectory.RequestedRoles(previous) is not null ||
            AdminStatisticsRequest.Focus(previous) is not null) return null;
        // Instructions and independent questions start a new topic, even when short.
        if (Regex.IsMatch(question, @"كيف|كيفية|كيفيه|ممكن|يمكنني|أضيف|اضيف|إضافة|اضافة|\b(how|can|create|add|delete|remove|update|change|show|report)\b|أضف|اضف|أنشئ|انشئ|احذف|عدل|عدّل|اعرض", RegexOptions.IgnoreCase)) return null;
        return question.Length <= 250 ? previous : null;
    }
}
