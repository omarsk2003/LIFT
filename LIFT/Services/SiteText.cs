using System.Text.Json;
using System.Text.RegularExpressions;

namespace LIFT.Services;

// Application-owned UI copy only. Never translates database records or arbitrary chat text.
public sealed class SiteText(IWebHostEnvironment environment)
{
    private readonly Dictionary<string, Dictionary<string, string>> catalogs = new();
    private readonly object gate = new();
    public string Translate(string source, string language)
    {
        if (string.IsNullOrEmpty(source)) return source;
        Dictionary<string, string> catalog;
        lock (gate)
        {
            if (!catalogs.TryGetValue(language, out catalog!))
            {
                var file = Path.Combine(environment.WebRootPath, "Shared", "Locales", language == "ar" ? "ar.json" : "en.json");
                catalog = File.Exists(file) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file)) ?? [] : [];
                if (language == "en")
                {
                    var arabicFile = Path.Combine(environment.WebRootPath, "Shared", "Locales", "ar.json");
                    if (File.Exists(arabicFile))
                        foreach (var entry in JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(arabicFile)) ?? [])
                            catalog.TryAdd(entry.Value, entry.Key);
                }
                catalogs[language] = catalog;
            }
        }
        var normalized = Regex.Replace(source, @"\s+", " ").Trim();
        if (catalog.TryGetValue(normalized, out var exact)) return exact;
        foreach (var entry in catalog.Where(x => x.Key.Contains("{{0}}", StringComparison.Ordinal)).OrderByDescending(x => x.Key.Length))
        {
            var parts = Regex.Split(entry.Key, @"(\{\{\d+\}\})");
            if (Regex.Replace(entry.Key, @"\{\{\d+\}\}|\W", "").Length < 5) continue;
            var captures = new List<string>();
            var expression = string.Concat(parts.Select(part =>
            {
                if (!Regex.IsMatch(part, @"^\{\{\d+\}\}$")) return Regex.Escape(part);
                captures.Add(part); return "(.+?)";
            }));
            var match = Regex.Match(normalized, "^" + expression + "$", RegexOptions.Singleline, TimeSpan.FromMilliseconds(100));
            if (!match.Success) continue;
            var values = captures.Select((key, index) => (key, value: match.Groups[index + 1].Value))
                .GroupBy(x => x.key).ToDictionary(x => x.Key, x => x.First().value);
            return Regex.Replace(entry.Value, @"\{\{\d+\}\}", placeholder => values.GetValueOrDefault(placeholder.Value, placeholder.Value));
        }
        return source;
    }

    public static string Language(HttpContext context) => context.Request.Cookies["LIFT.Language"] == "ar" ? "ar" : "en";
}
