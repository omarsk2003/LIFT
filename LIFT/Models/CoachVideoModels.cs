using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

public sealed class CoachVideoGuide
{
    public Guid Id { get; set; }
    public Guid CoachId { get; set; }
    public bool ShareWithAll { get; set; }
    public string Exercise { get; set; } = "";
    public string Steps { get; set; } = "";
    public string Cues { get; set; } = "";
    public string Mistakes { get; set; } = "";
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public string? YouTubeUrl { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class CoachVideoGuideClient
{
    public Guid GuideId { get; set; }
    public Guid ClientId { get; set; }
}

public sealed class CoachVideoUploadForm
{
    [Required, StringLength(160)] public string Exercise { get; set; } = "";
    [Required, StringLength(1000)] public string Steps { get; set; } = "";
    [Required, StringLength(600)] public string Cues { get; set; } = "";
    [Required, StringLength(600)] public string Mistakes { get; set; } = "";
    public bool ShareWithAll { get; set; } = true;
    public List<Guid> ClientIds { get; set; } = [];
    public IFormFile? Video { get; set; }
    [StringLength(300)] public string? VideoUrl { get; set; }
}

public sealed class CoachVideoLibraryVm
{
    public List<CoachClientVm> Clients { get; set; } = [];
    public List<CoachVideoGuide> Guides { get; set; } = [];
}
