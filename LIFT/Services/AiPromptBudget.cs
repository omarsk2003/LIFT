namespace LIFT.Services;

public static class AiPromptBudget
{
    // Preserve the authoritative system prompt and the complete current question.
    // Drop old exchanges first, and fail explicitly rather than silently losing records.
    public static IReadOnlyList<OllamaChatMessage> Fit(IReadOnlyList<OllamaChatMessage> messages, int budget = 14500)
    {
        var result = messages.ToList();
        while (result.Sum(x => ClientAiConversationContext.EstimateTokens(x.Content)) > budget && result.Count > 2)
        {
            var removable = result.FindIndex(1, result.Count - 2, x => x.Role != "system");
            if (removable < 0) break;
            result.RemoveAt(removable);
        }
        if (result.Sum(x => ClientAiConversationContext.EstimateTokens(x.Content)) > budget)
            throw new InvalidDataException("AI context exceeds its input budget; narrow the question.");
        return result;
    }
}
