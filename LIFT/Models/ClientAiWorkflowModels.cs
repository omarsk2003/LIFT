using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

public sealed class ClientAiSession
{
    public Guid ClientId { get; set; }
    public string StateJson { get; set; } = "{}";
    public byte[] Version { get; set; } = [];
}

public sealed class ClientFoodEntry
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public DateOnly Day { get; set; }
    public string Description { get; set; } = "";
    public decimal? Protein { get; set; }
    public decimal? Carbs { get; set; }
    public decimal? Fat { get; set; }
    public int? Calories { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class ClientWorkoutEntry
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public DateOnly Day { get; set; }
    public string ExerciseName { get; set; } = "";
    public decimal? WeightKg { get; set; }
    public int Sets { get; set; }
    public int Reps { get; set; }
    public string WeightNote { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class ClientMealSuggestion
{
    public Guid MessageId { get; set; }
    public string Description { get; set; } = "";
    public string? ComponentsJson { get; set; }
    public string? LoggedComponentsJson { get; set; }
    public int? Calories { get; set; }
    public decimal? Protein { get; set; }
    public decimal? Carbs { get; set; }
    public decimal? Fat { get; set; }
    public DateTimeOffset? LoggedAt { get; set; }
}

public sealed class ClientAiWorkflowState
{
    public Guid? MealAgentConversationId { get; set; }
    public string? MealAgentRequest { get; set; }
    public List<LIFT.Services.ClientMealAgent.Step> MealAgentSteps { get; set; } = [];
    public bool MealAgentAwaitingDetails { get; set; }
    public string Intent { get; set; } = "general";
    public string? PlanType { get; set; }
    public string? Period { get; set; }
    public string? Sex { get; set; }
    public bool? AdultHealthy { get; set; }
    public DateTimeOffset? SpecialistReviewRequestedAt { get; set; }
    public string? MealText { get; set; }
    public string? Portion { get; set; }
    public Guid? DraftId { get; set; }
    public Guid? BasePlanId { get; set; }
    public int ProfileRevision { get; set; }
    public DateOnly Day { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public string? Preview { get; set; }
    public NutritionTargets? Targets { get; set; }
    public List<AiMealDraft> Meals { get; set; } = [];
    public ClientFoodEntry? Food { get; set; }
    public PlanGenerationInputs? PlanPreparation { get; set; }
    public string? PlanRequestNotes { get; set; }
}

public sealed record NutritionTargets(int Calories, decimal Protein, decimal Carbs, decimal Fat, string Source);
public sealed class AiMealDraft
{
    public int Day { get; set; } = 1;
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Protein { get; set; }
    public decimal Carbs { get; set; }
    public decimal Fat { get; set; }
    public int Calories => (int)Math.Round(4 * Protein + 4 * Carbs + 9 * Fat);
}

public sealed class ClientAiConfirmForm
{
    [Required] public Guid DraftId { get; set; }
    public Guid? ConversationId { get; set; }
    public bool Cancel { get; set; }
    public bool ConfirmProfile { get; set; }
    [Range(0, 300)] public decimal? Protein { get; set; }
    [Range(0, 500)] public decimal? Carbs { get; set; }
    [Range(0, 200)] public decimal? Fat { get; set; }
}

public sealed class ClientPlanCancelForm
{
    [Required] public Guid RequestId { get; set; }
    [Required] public string Version { get; set; } = "";
}
