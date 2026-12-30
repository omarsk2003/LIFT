using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

public sealed class ClientFoodHistoryForm
{
    public Guid? Id { get; set; }
    public DateOnly Day { get; set; }
    [Required, StringLength(2000)] public string Description { get; set; } = "";
    [Range(0, 10000)] public int? Calories { get; set; }
    [Range(0, 1000)] public decimal? Protein { get; set; }
    [Range(0, 1000)] public decimal? Carbs { get; set; }
    [Range(0, 1000)] public decimal? Fat { get; set; }
}

public sealed record ClientFoodHistoryEntry(ClientFoodEntry Food, bool FromPlan);
public sealed record ClientWorkoutCompletion(DateOnly Day, string Label, DateTimeOffset CompletedAt);
public sealed class ClientWorkoutHistoryForm
{
    public Guid? Id { get; set; }
    public DateOnly Day { get; set; }
    [Required, StringLength(200)] public string ExerciseName { get; set; } = "";
    [Range(1, 100)] public int Sets { get; set; } = 3;
    [Range(1, 500)] public int Reps { get; set; } = 10;
    [Range(typeof(decimal), "0", "1500")] public decimal? WeightKg { get; set; }
    [Required, RegularExpression("bodyweight|each|total|unspecified")] public string WeightNote { get; set; } = "bodyweight";
}
public sealed record ClientFoodHistoryVm(DateOnly Day, DateOnly Today, IReadOnlyList<ClientFoodHistoryEntry> MonthEntries)
{
    /// <summary>What a coach may see: exercise only.</summary>
    public ClientFoodHistoryVm WorkoutsOnly() => this with { MonthEntries = [], Activities = [] };
    /// <summary>What a nutritionist may see: food only.</summary>
    public ClientFoodHistoryVm FoodOnly() => this with { Workouts = [], WorkoutCompletions = [], Activities = [] };
    public IReadOnlyList<ClientFoodHistoryEntry> DayEntries => MonthEntries.Where(x => x.Food.Day == Day).ToArray();
    public IReadOnlyList<ClientWorkoutEntry> Workouts { get; init; } = [];
    public IReadOnlyList<ClientWorkoutEntry> DayWorkouts => Workouts.Where(x => x.Day == Day).ToArray();
    public IReadOnlyList<ClientWorkoutCompletion> WorkoutCompletions { get; init; } = [];
    public IReadOnlyList<ClientWorkoutCompletion> DayWorkoutCompletions => WorkoutCompletions.Where(x => x.Day == Day).ToArray();
    public IReadOnlyList<ClientActivityLog> Activities { get; init; } = [];
    public IReadOnlyList<ClientActivityLog> DayActivities => Activities.Where(x => x.ActivityDate == Day).ToArray();
}
