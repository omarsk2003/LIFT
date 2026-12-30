using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

/// <summary>
/// Profile answers the plan generator needs besides goals and measurements: sex for the calorie equation, and whether
/// pregnancy, breastfeeding or a medical diet rules out an automatic estimate.
/// </summary>
public sealed class ClientPersonalDetails
{
    public Guid ClientId { get; set; }
    public string? Sex { get; set; }
    public string? MedicalDietStatus { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ClientPersonalInfoForm
{
    [Required, StringLength(120, MinimumLength = 2)] public string FullName { get; set; } = "";
    [StringLength(30), RegularExpression(@"\s*\+?[0-9٠-٩ ()\-]*\s*")] public string? Phone { get; set; }
}

public sealed class ClientPasswordForm
{
    [Required] public string CurrentPassword { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 8)] public string NewPassword { get; set; } = "";
    [Required, Compare(nameof(NewPassword))] public string ConfirmPassword { get; set; } = "";
}

/// <summary>Step 0 is the personal information card; 1 to 3 are the profile form's steps.</summary>
public sealed record MissingProfileItem(string Label, int Step);
public sealed record ClientAccountVm(string FullName, string Email, string? Phone, string? PhotoUrl, bool HasPassword,
    DateTimeOffset MemberSince, string PlanName, int CompletePercent, IReadOnlyList<MissingProfileItem> Missing);
