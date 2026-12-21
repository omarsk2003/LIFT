using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LIFT.Services;

public sealed record WebSearchResult(string Title, string Url, string Content);

public interface IOllamaWebSearch
{
    bool IsConfigured { get; }
    Task<IReadOnlyList<WebSearchResult>> SearchAsync(string query, CancellationToken ct);
}

public sealed class OllamaWebSearch(HttpClient http, IConfiguration configuration) : IOllamaWebSearch
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(configuration["Ollama:WebSearchApiKey"]);

    public async Task<IReadOnlyList<WebSearchResult>> SearchAsync(string query, CancellationToken ct)
    {
        var key = configuration["Ollama:WebSearchApiKey"];
        if (string.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("Ollama web search is not configured.");
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/web_search")
        {
            Content = JsonContent.Create(new { query = query[..Math.Min(query.Length, 300)], max_results = 5 })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var json = await JsonDocument.ParseAsync(stream, new JsonDocumentOptions { MaxDepth = 8 }, ct);
        if (!json.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Invalid web search response.");
        return results.EnumerateArray().Take(5).Select(x => new WebSearchResult(
            x.TryGetProperty("title", out var title) ? title.GetString() ?? "" : "",
            x.TryGetProperty("url", out var url) ? url.GetString() ?? "" : "",
            x.TryGetProperty("content", out var content) ? content.GetString() ?? "" : ""))
            .Where(x => Uri.TryCreate(x.Url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            .Select(x => x with { Title = x.Title[..Math.Min(x.Title.Length, 160)],
                Content = x.Content[..Math.Min(x.Content.Length, 1200)] }).ToList();
    }
}
