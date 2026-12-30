namespace LIFT.Models;

public sealed class PlanGenerationInputs
{
    public Guid? PreviousRequestId { get; set; }
    public Guid? ReusedPlanVersionId { get; set; }
    public ClientProfile Profile { get; set; } = new();
    public byte[] TrainingDays { get; set; } = [];
    public string PlanCode { get; set; } = "";
    public string Period { get; set; } = "";
    public string RequestedDomain { get; set; } = "";
    public string Notes { get; set; } = "";
    /// <summary>Language of the client's latest message; older snapshots leave it null and fall back to Notes.</summary>
    public bool? Arabic { get; set; }
    public string? Sex { get; set; }
    public bool? AdultHealthy { get; set; }
    public decimal? Weight { get; set; }
    public Guid? MeasurementId { get; set; }
    public Guid? NutritionTargetPlanId { get; set; }
    public NutritionTargets? Targets { get; set; }
    public DateOnly Day { get; set; }
    public Guid? ConversationId { get; set; }
}

public sealed class GeneratedPlanDraft
{
    public string Domain { get; set; } = "";
    public string Title { get; set; } = "";
    public string Notes { get; set; } = "";
    public List<GeneratedExercise> Exercises { get; set; } = [];
    public List<AiMealDraft> Meals { get; set; } = [];
}

public sealed class GeneratedExercise
{
    public int Day { get; set; }
    public string Name { get; set; } = "";
    public int Sets { get; set; }
    public string Reps { get; set; } = "";
    public int DurationMinutes { get; set; }
    public string Instructions { get; set; } = "";
}
