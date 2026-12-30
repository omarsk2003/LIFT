using LIFT.Models;

namespace LIFT.Services;

/// <summary>Where a specialist's video lives: an uploaded file, or a YouTube address with no file.</summary>
public sealed record StoredVideo(string FileName, string ContentType, string? YouTubeUrl);

/// <summary>The one place that accepts a specialist's video, shared by the coach and the nutritionist.</summary>
public static class SpecialistVideoStore
{
    public const string InvalidFile = "The video file is invalid.";

    /// <summary>Checks and stores what was submitted. Exactly one of the two results is set.</summary>
    public static async Task<(StoredVideo? Video, string? Error)> SaveAsync(string folder, IFormFile? file, string? url, CancellationToken ct)
    {
        if (file is null && string.IsNullOrWhiteSpace(url)) return (null, "Add a video file or a YouTube link.");
        if (file is not null && !string.IsNullOrWhiteSpace(url)) return (null, "Choose a video file or a YouTube link, not both.");
        if (file is null)
        {
            var link = url!.Trim();
            if (!link.Contains("://")) link = "https://" + link;
            var id = PlanVideo.From("", link, null).YouTubeId;
            return id is null ? (null, "Use a valid YouTube video link.") : (new("", "youtube", "https://www.youtube.com/embed/" + id), null);
        }
        if (file.Length is < 12 or > 80L * 1024 * 1024) return (null, "Choose a video up to 80 MB.");
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var contentType = extension switch { ".mp4" => "video/mp4", ".webm" => "video/webm", ".ogg" or ".ogv" => "video/ogg", _ => null };
        if (contentType is null) return (null, "Use an MP4, WebM or Ogg video.");
        var header = new byte[12];
        await using (var source = file.OpenReadStream())
            if (await source.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct) != header.Length) return (null, InvalidFile);
        var valid = extension switch
        {
            ".mp4" => System.Text.Encoding.ASCII.GetString(header, 4, 4) == "ftyp",
            ".webm" => header.AsSpan(0, 4).SequenceEqual(new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }),
            _ => System.Text.Encoding.ASCII.GetString(header, 0, 4) == "OggS"
        };
        if (!valid) return (null, InvalidFile);
        Directory.CreateDirectory(folder);
        var name = Guid.NewGuid().ToString("N") + extension;
        try
        {
            await using var target = new FileStream(Path.Combine(folder, name), FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await file.CopyToAsync(target, ct);
        }
        catch { Delete(folder, name); throw; }
        return (new(name, contentType, null), null);
    }

    public static void Delete(string folder, string? fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return;
        var path = Path.Combine(folder, Path.GetFileName(fileName));
        if (File.Exists(path)) File.Delete(path);
    }
}
