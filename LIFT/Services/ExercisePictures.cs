using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace LIFT.Services;

public interface IExercisePictures
{
    /// <summary>The message tag which shows start and end pictures of this exercise, or null when there are none.</summary>
    Task<string?> TagAsync(string englishName, CancellationToken ct);
}

/// <summary>
/// RepDB's free illustrations, loaded from its own published repository at one fixed version. Its licence allows use inside
/// an application with a visible credit and forbids republishing the collection, so no copy is kept here.
/// Only the exercise name is requested; nothing about the client leaves the app.
/// </summary>
public sealed class RepDbPictures(HttpClient http, ILogger<RepDbPictures> logger) : IExercisePictures
{
    public const string Address = "https://cdn.jsdelivr.net/gh/RepDB/exercise-dataset@b4b592fcb22bd74cb78ec177bd6ba670049b7f36/images/flat/";
    private static readonly ConcurrentDictionary<string, string> Known = new();

    public static string[] Candidates(string englishName)
    {
        var slug = Regex.Replace(Regex.Replace(englishName.ToLowerInvariant(), @"\b(?:exercise|the|a|an|with|using|how to do)\b", " "), "[^a-z0-9]+", "-").Trim('-');
        if (slug.Length is < 3 or > 60) return [];
        var names = new List<string> { slug, slug.EndsWith('s') ? slug[..^1] : slug + "s" };
        foreach (var name in names.ToArray())
        {
            if (name.Contains("dumbbell")) names.Add(name.Replace("dumbbell", "db"));
            if (name.StartsWith("barbell-")) names.Add(name["barbell-".Length..]);
            if (name.Contains("triceps")) names.Add(name.Replace("triceps", "tricep"));
            if (name.Contains("biceps")) names.Add(name.Replace("biceps", "bicep"));
        }
        return names.Distinct().Take(6).ToArray();
    }

    public async Task<string?> TagAsync(string englishName, CancellationToken ct)
    {
        // A known exercise without pictures stays without them; a similar name could show another movement.
        if (ClientExerciseGuides.SubjectOf(englishName) is { } subject) return subject.Tag;
        if (GymVisualPictures.Search(englishName) is { } animation) return GymVisualPictures.TagPrefix + animation.File;
        foreach (var name in Candidates(englishName))
        {
            if (Known.TryGetValue(name, out var tag)) { if (tag.Length > 0) return tag; continue; }
            try
            {
                var found = await ExistsAsync(name + "-start", ct) ? DumbbellDemonstrations.RemoteTag(name, held: false)
                    : await ExistsAsync(name + "-main", ct) ? DumbbellDemonstrations.RemoteTag(name, held: true) : "";
                Known[name] = found;
                if (found.Length > 0) return found;
            }
            // Pictures are an extra; the written explanation is still sent.
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException && !ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Exercise pictures are unavailable");
                return null;
            }
        }
        return null;
    }

    private async Task<bool> ExistsAsync(string file, CancellationToken ct)
    {
        using var response = await http.SendAsync(new HttpRequestMessage(HttpMethod.Head, Address + file + ".webp"), ct);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return false;
        response.EnsureSuccessStatusCode();
        return true;
    }
}
