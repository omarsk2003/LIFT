using System.Text.Json;

namespace LIFT.Services;

public sealed record OllamaChatMessage(string Role, string Content, IReadOnlyList<string>? Images = null);

public interface IOllamaClient
{
    Task<string> ChatAsync(string model, IReadOnlyList<OllamaChatMessage> messages,
        object? format, int maxTokens, CancellationToken cancellationToken, int contextTokens = 4096);

    async Task<string> ChatStreamAsync(string model, IReadOnlyList<OllamaChatMessage> messages,
        int maxTokens, Func<string, Task> onDelta, CancellationToken ct, int contextTokens = 16384)
    {
        var answer = await ChatAsync(model, messages, null, maxTokens, ct, contextTokens);
        await onDelta(answer);
        return answer;
    }
}
