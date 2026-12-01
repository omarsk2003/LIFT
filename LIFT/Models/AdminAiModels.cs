using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

public sealed class AdminAiVm
{
    public string? Question { get; set; }
    public string? Answer { get; set; }
    public AdminAiDraft? Draft { get; set; }
    public string? Error { get; set; }
    public AdminDashboardVm? Statistics { get; set; }
}

public sealed class AdminAiDraft
{
    public string Action { get; set; } = "answer";
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? Specialty { get; set; }
    public string? Code { get; set; }
    public decimal? DiscountPercent { get; set; }
    public System.Text.Json.JsonElement? Parameters { get; set; }
}

public sealed class AdminAiQuestionForm
{
    [Required, StringLength(2000)] public string Question { get; set; } = "";
}

public sealed class AdminAiConfirmForm
{
    [Required] public string Token { get; set; } = "";
    public string? Password { get; set; }
    public string? CurrentPassword { get; set; }
    public IFormFile? Certificate { get; set; }
    public IFormFile? Photo { get; set; }
}

public sealed class AdminAiPhotoForm { }
