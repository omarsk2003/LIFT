using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

public sealed class NutritionVideoGuide
{
    public Guid Id { get; set; }
    public Guid NutritionistId { get; set; }
    public Guid ClientId { get; set; }
    public string MealName { get; set; } = "";
    public string Instructions { get; set; } = "";
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public string? YouTubeUrl { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class NutritionVideoUploadForm
{
    [Required] public Guid ClientId { get; set; }
    [Required, StringLength(160)] public string MealName { get; set; } = "";
    [Required, StringLength(1000)] public string Instructions { get; set; } = "";
    [Required] public IFormFile? Video { get; set; }
}
