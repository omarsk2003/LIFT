using System.Text.Json;
using System.Text.RegularExpressions;

namespace LIFT.Services;

/// <summary>
/// Web search that prefers a self-hosted SearXNG (open source, no key; set WebSearch:SearxngUrl) and otherwise uses Ollama.
/// A provider that has no credit left is not asked again for a while, so an answer does not wait for it every time.
/// </summary>
public sealed class OpenWebSearch(HttpClient http, OllamaWebSearch ollama, IConfiguration configuration, TimeProvider clock) : IOllamaWebSearch
{
    private static long ollamaPausedUntil;
    private Uri? Searxng => Uri.TryCreate(configuration["WebSearch:SearxngUrl"], UriKind.Absolute, out var url) && url.Scheme is "http" or "https" ? url : null;
    private bool OllamaReady => ollama.IsConfigured && clock.GetUtcNow().ToUnixTimeSeconds() >= Interlocked.Read(ref ollamaPausedUntil);
    public bool IsConfigured => Searxng is not null || OllamaReady;

    public async Task<IReadOnlyList<WebSearchResult>> SearchAsync(string query, CancellationToken ct)
    {
        if (Searxng is { } address)
        {
            try
            {
                var found = await SearxngAsync(address, query, ct);
                if (found.Count > 0 || !OllamaReady) return found;
            }
            catch (Exception ex) when (OllamaReady && (ex is HttpRequestException or JsonException or InvalidDataException || ex is TaskCanceledException && !ct.IsCancellationRequested)) { }
        }
        try { return await ollama.SearchAsync(query, ct); }
        catch (HttpRequestException ex) when (ex.StatusCode is System.Net.HttpStatusCode.PaymentRequired or System.Net.HttpStatusCode.TooManyRequests or System.Net.HttpStatusCode.Unauthorized)
        {
            Interlocked.Exchange(ref ollamaPausedUntil, clock.GetUtcNow().AddMinutes(30).ToUnixTimeSeconds());
            throw;
        }
    }

    private async Task<IReadOnlyList<WebSearchResult>> SearxngAsync(Uri address, string query, CancellationToken ct)
    {
        using var response = await http.GetAsync(new Uri(address, "search?format=json&q=" + Uri.EscapeDataString(query[..Math.Min(query.Length, 300)])), ct);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var json = await JsonDocument.ParseAsync(stream, new JsonDocumentOptions { MaxDepth = 16 }, ct);
        return ReadSearxng(json.RootElement);
    }

    public static IReadOnlyList<WebSearchResult> ReadSearxng(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Invalid web search response.");
        static string Text(JsonElement item, string name, int length) => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { } text ? text[..Math.Min(text.Length, length)] : "";
        return results.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object)
            .Select(x => new WebSearchResult(Text(x, "title", 160), Text(x, "url", 500), Text(x, "content", 1200)))
            .Where(x => x.Content.Length > 0 && Uri.TryCreate(x.Url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps).Take(6).ToArray();
    }
}

public interface IOpenReference
{
    /// <summary>The encyclopedia article about exactly this dish or exercise, or null.</summary>
    Task<WebSearchResult?> FindAsync(string englishName, CancellationToken ct);
}

/// <summary>
/// Wikipedia: free, open and without a key. It describes dishes and exercises but does not state calories.
/// Its limits (mediawiki.org, Wikimedia APIs/Rate limits, 2026) are 200 requests a minute for a client whose User-Agent
/// gives a contact and 10 without one, so answers are kept, requests go one at a time, and Retry-After is respected.
/// </summary>
public sealed class WikipediaReference(HttpClient http, TimeProvider clock) : IOpenReference
{
    private sealed record Kept(WebSearchResult? Article, DateTimeOffset Until);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Kept> Articles = new(StringComparer.OrdinalIgnoreCase);
    private static readonly SemaphoreSlim OneAtATime = new(1, 1);
    private static long pausedUntil;

    /// <summary>The contact is optional and only sent when the site owner has configured one.</summary>
    public static string UserAgent(string? contact)
    {
        var clean = Regex.Replace(contact ?? "", @"[^A-Za-z0-9@:/._+-]", "");
        return "FitnessAssistantBot/1.0" + (clean.Length > 0 ? $" ({clean})" : "");
    }

    private static readonly string[] Filler = ["with", "and", "the", "of", "a", "an", "in", "exercise", "dish", "food", "meat", "chicken", "lamb", "beef", "palestinian", "jordanian", "lebanese", "syrian", "egyptian", "traditional", "form", "technique"];

    public async Task<WebSearchResult?> FindAsync(string englishName, CancellationToken ct)
    {
        var name = Regex.Replace(Regex.Replace(englishName, @"[^A-Za-z\s'-]", " "), @"\s+", " ").Trim();
        if (name.Length < 3) return null;
        name = name[..Math.Min(name.Length, 80)];
        if (Known(name, out var kept)) return kept;
        await OneAtATime.WaitAsync(ct);
        try
        {
            if (Known(name, out kept)) return kept;
            if (clock.GetUtcNow().ToUnixTimeSeconds() < Interlocked.Read(ref pausedUntil)) return null;
            var article = await RequestAsync(name, ct);
            if (Articles.Count > 2000) Articles.Clear();
            Articles[name] = new(article, clock.GetUtcNow().AddDays(article is null ? 1 : 30));
            return article;
        }
        finally { OneAtATime.Release(); }
    }

    private bool Known(string name, out WebSearchResult? article)
    {
        article = null;
        if (!Articles.TryGetValue(name, out var kept) || kept.Until <= clock.GetUtcNow()) return false;
        article = kept.Article;
        return true;
    }

    private async Task<WebSearchResult?> RequestAsync(string name, CancellationToken ct)
    {
        using var response = await http.GetAsync("w/api.php?action=query&generator=search&gsrlimit=3&prop=extracts&exintro=1&explaintext=1&exlimit=3&redirects=1&format=json&formatversion=2&gsrsearch=" + Uri.EscapeDataString(name), ct);
        if (response.StatusCode is System.Net.HttpStatusCode.TooManyRequests or System.Net.HttpStatusCode.ServiceUnavailable)
        {
            var wait = response.Headers.RetryAfter is { } retry ? retry.Delta ?? retry.Date - clock.GetUtcNow() ?? TimeSpan.FromMinutes(1) : TimeSpan.FromMinutes(1);
            Interlocked.Exchange(ref pausedUntil, clock.GetUtcNow().Add(wait < TimeSpan.FromSeconds(5) ? TimeSpan.FromSeconds(5) : wait).ToUnixTimeSeconds());
        }
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var json = await JsonDocument.ParseAsync(stream, default, ct);
        return Pick(json.RootElement, name);
    }

    public static WebSearchResult? Pick(JsonElement root, string name)
    {
        static string[] Words(string value) => Regex.Matches(value.ToLowerInvariant(), "[a-z]+").Select(x => x.Value.Length > 3 ? x.Value.TrimEnd('s') : x.Value).Where(x => x.Length > 1 && !Filler.Contains(x)).ToArray();
        if (!root.TryGetProperty("query", out var query) || !query.TryGetProperty("pages", out var pages)) return null;
        var wanted = Words(name);
        if (wanted.Length == 0) return null;
        // Search always returns something; only an article whose title is this name is about it.
        return pages.EnumerateArray().Select(x => (Title: x.GetProperty("title").GetString() ?? "", Id: x.GetProperty("pageid").GetInt64(),
                Text: x.TryGetProperty("extract", out var extract) ? extract.GetString() ?? "" : ""))
            .Where(x => x.Text.Length > 60 && Words(x.Title) is { Length: > 0 } title && title.All(wanted.Contains) && wanted.All(title.Contains))
            .Select(x => new WebSearchResult(x.Title, "https://en.wikipedia.org/?curid=" + x.Id, x.Text[..Math.Min(x.Text.Length, 1200)])).FirstOrDefault();
    }
}
