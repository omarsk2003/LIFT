using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

public sealed class SpecialistVideoChangeForm
{
    [Required] public Guid Id { get; set; }
    public IFormFile? Video { get; set; }
    [StringLength(300)] public string? VideoUrl { get; set; }
}

public sealed class SpecialistVideoAssignForm
{
    [Required] public Guid Id { get; set; }
    public bool ShareWithAll { get; set; }
    public List<Guid> ClientIds { get; set; } = [];
}

public sealed record GuidanceClient(Guid Id, string Name, string Email = "");

/// <summary>One line of the library. Id is any stored row of the video; ClientIds are the current clients who see it.</summary>
public sealed record GuidanceVideoRow(Guid Id, string Name, PlanVideo Video, bool ForAll, IReadOnlyList<Guid> ClientIds,
    string Steps, string? Cues, string? Mistakes, DateTimeOffset CreatedAt);

/// <summary>The guidance page shared by the coach and the nutritionist.</summary>
public sealed record GuidancePage(bool Coach, IReadOnlyList<GuidanceClient> Clients, IReadOnlyList<GuidanceVideoRow> Videos,
    IReadOnlyList<NutritionGuidanceVm> Notes)
{
    public static GuidancePage From(CoachGuidancePageVm page, Func<Guid, string?> file)
    {
        var clients = page.Clients.Select(x => new GuidanceClient(x.ClientId, x.Name, x.Email)).ToArray();
        var known = clients.Select(x => x.Id).ToHashSet();
        return new(true, clients, page.Videos.Select(x => new GuidanceVideoRow(x.Id, x.Exercise, PlanVideo.From(x.Exercise, x.YouTubeUrl, file(x.Id)),
            x.ShareWithAll, page.VideoClients.Where(c => c.GuideId == x.Id && known.Contains(c.ClientId)).Select(c => c.ClientId).ToArray(),
            x.Steps, x.Cues, x.Mistakes, x.CreatedAt)).ToArray(), page.Notes);
    }

    public static GuidancePage From(NutritionGuidancePageVm page, Func<Guid, string?> file)
    {
        var clients = page.Clients.Select(x => new GuidanceClient(x.ClientId, x.Name, x.Email)).ToArray();
        var known = clients.Select(x => x.Id).ToHashSet();
        // A meal video is stored once per client; the same video for several clients is one line.
        return new(false, clients, page.Videos.GroupBy(x => (x.MealName, x.Instructions, x.FileName, x.YouTubeUrl)).Select(group =>
        {
            var x = group.First();
            var ids = group.Select(v => v.ClientId).Where(known.Contains).Distinct().ToArray();
            return new GuidanceVideoRow(x.Id, x.MealName, PlanVideo.From(x.MealName, x.YouTubeUrl, file(x.Id)),
                clients.Length > 1 && ids.Length == clients.Length, ids, x.Instructions, null, null, group.Max(v => v.CreatedAt));
        }).ToArray(), page.Notes);
    }
}
