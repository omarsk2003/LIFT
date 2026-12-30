using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

public sealed class AdminAiVm
{
    public string TurnId { get; set; } = Guid.NewGuid().ToString("N");
    public string? DraftToken { get; set; }
    public IReadOnlyList<AdminAiVm> History { get; set; } = [];
    public Guid ConversationId { get; set; }
    public IReadOnlyList<AdminAiConversation> Conversations { get; set; } = [];
    public AdminAiQuickForm? QuickForm { get; set; }
    public string? Question { get; set; }
    public string? Answer { get; set; }
    public AdminAiDraft? Draft { get; set; }
    public string? Error { get; set; }
    public AdminDashboardVm? Statistics { get; set; }
    public string StatisticsFocus { get; set; } = "all";
    public AdminAiLookupVm? Lookup { get; set; }
    public AdminAiUsersVm? Users { get; set; }
    public AdminAiTable? Table { get; set; }
}

public sealed class AdminAiConversation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "New conversation";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<AdminAiVm> Turns { get; set; } = [];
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

public sealed class AdminAiQuickForm : IValidatableObject
{
    [Required, RegularExpression("statistics|create_client|create_coach|create_nutritionist|create_promo")]
    public string Action { get; set; } = "";
    [StringLength(120)] public string? FullName { get; set; }
    [StringLength(256), EmailAddress] public string? Email { get; set; }
    [StringLength(100)] public string? Specialty { get; set; }
    [StringLength(50, MinimumLength = 3), RegularExpression("[A-Za-z0-9_-]+") ] public string? Code { get; set; }
    [Range(typeof(decimal), "0.01", "99.99")] public decimal? DiscountPercent { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Action is "create_client" or "create_coach" or "create_nutritionist")
        {
            if (string.IsNullOrWhiteSpace(FullName) || FullName.Trim().Length < 2)
                yield return new("Enter a full name of at least two characters.", [nameof(FullName)]);
            if (string.IsNullOrWhiteSpace(Email)) yield return new("Enter an email address.", [nameof(Email)]);
        }
        if (Action is "create_coach" or "create_nutritionist" && string.IsNullOrWhiteSpace(Specialty))
            yield return new("Enter the specialist's specialty.", [nameof(Specialty)]);
        if (Action == "create_promo")
        {
            if (string.IsNullOrWhiteSpace(Code)) yield return new("Enter a promo code.", [nameof(Code)]);
            if (!DiscountPercent.HasValue) yield return new("Enter a discount percentage.", [nameof(DiscountPercent)]);
        }
    }
}
