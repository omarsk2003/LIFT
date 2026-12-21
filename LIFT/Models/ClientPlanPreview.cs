namespace LIFT.Models;

public sealed class ClientPlanPreview
{
    public PlanRequest Request { get; set; } = new();
    public List<PlanVersion> Plans { get; set; } = [];
    public List<WorkoutPlanItem> Exercises { get; set; } = [];
    public List<NutritionPlanMeal> Meals { get; set; } = [];
    public List<PlanReviewDecision> Reviews { get; set; } = [];
    public Dictionary<Guid, string> ReviewerNames { get; set; } = [];
}
