using System.Net.Http.Json;
using System.Text.Json;
using System.Text;
using System.Diagnostics;

namespace LIFT.Services;

public sealed class OllamaClient(HttpClient http, ILogger<OllamaClient>? logger = null) : IOllamaClient
{
    public async Task<string> ChatStreamAsync(string model, IReadOnlyList<OllamaChatMessage> messages,
        int maxTokens, Func<string, Task> onDelta, CancellationToken ct, int contextTokens = 16384)
    {
        var timer = Stopwatch.StartNew();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(http.Timeout);
        ct = timeout.Token;
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/chat")
        {
            Content = JsonContent.Create(new { model, messages = messages.Select(x => new { role = x.Role, content = x.Content, images = x.Images }),
                stream = true, think = false, options = new { temperature = 0.2, num_predict = maxTokens, num_ctx = contextTokens } })
        };
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var filter = new OllamaStreamText();
        var answer = new StringBuilder();
        var received = 0;
        var done = false;
        async Task Emit(string delta)
        {
            if (delta.Length == 0) return;
            if (answer.Length + delta.Length > 6000) throw new InvalidDataException("AI response too large.");
            answer.Append(delta);
            await onDelta(delta);
        }
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            received += line.Length;
            if (received > 1_000_000) throw new InvalidDataException("AI stream too large.");
            if (string.IsNullOrWhiteSpace(line)) continue;
            using var json = JsonDocument.Parse(line);
            var root = json.RootElement;
            if (root.TryGetProperty("error", out _)) throw new InvalidDataException("AI stream failed.");
            if (root.TryGetProperty("message", out var message) && message.TryGetProperty("content", out var content))
                await Emit(filter.Append(content.GetString() ?? ""));
            if (root.TryGetProperty("done", out var completed) && completed.GetBoolean())
            {
                if (root.TryGetProperty("done_reason", out var reason) && reason.GetString() == "length")
                    throw new InvalidDataException("AI response exceeded its output budget.");
                done = true;
                break;
            }
        }
        if (!done) throw new InvalidDataException("AI stream ended before completion.");
        await Emit(filter.Finish());
        if (string.IsNullOrWhiteSpace(answer.ToString())) throw new InvalidDataException("AI returned no final answer.");
        logger?.LogInformation("Ollama {Model} streamed answer in {ElapsedMs}ms; output characters {Characters}", model, timer.ElapsedMilliseconds, answer.Length);
        return answer.ToString();
    }

    public async Task<string> ChatAsync(string model, IReadOnlyList<OllamaChatMessage> messages,
        object? format, int maxTokens, CancellationToken ct, int contextTokens = 4096)
    {
        var timer = Stopwatch.StartNew();
        var request = new
        {
            model, messages = messages.Select((x, i) => new { role = x.Role,
                content = i == messages.Count - 1 && x.Role == "user" ? x.Content + "\n/no_think" : x.Content,
                images = x.Images }).ToArray(),
            stream = false, think = false, format,
            options = new { temperature = 0.2, num_predict = maxTokens, num_ctx = contextTokens }
        };
        using var response = await http.PostAsJsonAsync("api/chat", request, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Ollama returned {(int)response.StatusCode}.");
        }
        var body = await response.Content.ReadAsStringAsync(ct);
        if (body.Length > 1_000_000) throw new InvalidDataException("AI response too large.");
        using var json = JsonDocument.Parse(body);
        if (json.RootElement.TryGetProperty("done_reason", out var reason) && reason.GetString() == "length")
            throw new InvalidDataException("AI response exceeded its output budget.");
        var content = json.RootElement.GetProperty("message").GetProperty("content").GetString();
        if (string.IsNullOrWhiteSpace(content)) throw new InvalidDataException("AI response was empty.");
        content = System.Text.RegularExpressions.Regex.Replace(content,
            @"<think>[\s\S]*?</think>", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
        if (string.IsNullOrWhiteSpace(content)) throw new InvalidDataException("AI returned no final answer.");
        logger?.LogInformation("Ollama {Model} completed {Kind} in {ElapsedMs}ms; output characters {Characters}",
            model, format is null ? "chat" : "structured request", timer.ElapsedMilliseconds, content.Length);
        return content;
    }
}
