using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

public sealed class ClientDashboardVm
{
    public string Name { get; set; } = "";
    public string PlanName { get; set; } = "Free";
    public string? CoachName { get; set; }
    public string? NutritionistName { get; set; }
    public int ActivityCount { get; set; }
    public decimal? LatestWeightKg { get; set; }
    public List<ClientMeasurement> RecentMeasurements { get; set; } = [];
    public List<ClientDashboardDayVm> RecentDays { get; set; } = [];
    public int UnreadNotifications { get; set; }
    public bool ProfileComplete { get; set; }
    public LIFT.Services.ClientToday? Today { get; set; }
    public LIFT.Services.PlanTerm? Term { get; set; }
}

public sealed record ClientDashboardDayVm(DateOnly Date, int Workouts, int Meals);

public sealed class ClientProfileForm : IValidatableObject
{
    [Required, StringLength(120, MinimumLength = 2)] public string FullName { get; set; } = "";
    [StringLength(30)] public string? Phone { get; set; }
    [StringLength(100)] public string? Goal { get; set; }
    [StringLength(500)] public string? GoalNote { get; set; }
    public DateOnly? BirthDate { get; set; }
    [Range(80, 250)] public decimal? HeightCm { get; set; }
    [Range(20, 500)] public decimal? StartingWeightKg { get; set; }
    [StringLength(40)] public string? FitnessLevel { get; set; }
    [StringLength(40)] public string? ActivityLevel { get; set; }
    [StringLength(40)] public string? TrainingLocation { get; set; }
    [Range(5, 300)] public short? SessionMinutes { get; set; }
    [StringLength(40)] public string? PreferredTrainingTime { get; set; }
    [Range(0, 24)] public decimal? SleepHours { get; set; }
    [StringLength(500)] public string? ScheduleNotes { get; set; }
    [StringLength(1000)] public string? HealthNotes { get; set; }
    [Required, RegularExpression("none|has|unsure")] public string HealthLimitationsStatus { get; set; } = "none";
    [StringLength(1000)] public string? InjuryDetails { get; set; }
    [StringLength(500)] public string? RestrictedMovements { get; set; }
    [StringLength(500)] public string? HealthInstructions { get; set; }
    [StringLength(500)] public string? FoodHabits { get; set; }
    [StringLength(500)] public string? DietaryPreferences { get; set; }
    [Required, RegularExpression("none|has|unsure")] public string FoodAllergyStatus { get; set; } = "none";
    [StringLength(500)] public string? FoodAllergies { get; set; }
    [StringLength(500)] public string? AvoidedFoods { get; set; }
    [StringLength(40)] public string? CookingStyle { get; set; }
    [StringLength(80)] public string? Sport { get; set; }
    [RegularExpression("male|female")] public string? Sex { get; set; }
    [RegularExpression("none|has|unsure")] public string? MedicalDietStatus { get; set; }
    public List<byte> TrainingDays { get; set; } = [];
    public bool CompleteOnboarding { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CompleteOnboarding && string.IsNullOrWhiteSpace(Goal))
            yield return new ValidationResult("Choose a primary goal.", [nameof(Goal)]);
        if (CompleteOnboarding && string.IsNullOrWhiteSpace(FitnessLevel))
            yield return new ValidationResult("Choose your fitness level.", [nameof(FitnessLevel)]);
        if (CompleteOnboarding && string.IsNullOrWhiteSpace(ActivityLevel))
            yield return new ValidationResult("Choose your activity level.", [nameof(ActivityLevel)]);
        if (CompleteOnboarding && HealthLimitationsStatus == "has" && string.IsNullOrWhiteSpace(InjuryDetails))
            yield return new ValidationResult("Describe the injury or movement limitation.", [nameof(InjuryDetails)]);
        if (CompleteOnboarding && FoodAllergyStatus == "has" && string.IsNullOrWhiteSpace(FoodAllergies))
            yield return new ValidationResult("List the foods you are allergic to.", [nameof(FoodAllergies)]);
    }
}

public sealed class ClientProfileVm
{
    public string Email { get; set; } = "";
    public ClientProfileForm Form { get; set; } = new();
    public int ProfileRevision { get; set; }
    public ClientAccountVm? Account { get; set; }
}

public sealed record ClientWorkoutItemVm(Guid Id, byte Day, string Name, short? Sets, string? Reps,
    short? DurationMinutes, string? Instructions, bool DoneToday);
public sealed record ClientMealVm(Guid Id, string Name, string? Description, bool DoneToday);
public sealed class ClientPlansVm
{
    public bool CanGenerateTimedWorkout { get; set; }
    public int TimedWorkoutMinutes { get; set; }
    public string TimedWorkoutEquipment { get; set; } = "bodyweight";
    public TimedWorkoutSession? TimedWorkout { get; set; }
    public string? TimedWorkoutToken { get; set; }
    public int[] TimedWorkoutCompleted { get; set; } = [];
    public List<CoachVideoGuide> CoachVideos { get; set; } = [];
    public List<NutritionVideoGuide> NutritionVideos { get; set; } = [];
    public List<NutritionGuidanceVm> CoachGuidance { get; set; } = [];
    public List<NutritionGuidanceVm> NutritionGuidance { get; set; } = [];
    public int WaterMlToday { get; set; }
    public string PlanName { get; set; } = "";
    public string? WorkoutTitle { get; set; }
    public int? WorkoutVersion { get; set; }
    public string? WorkoutPeriod { get; set; }
    public LIFT.Services.PlanTerm? Term { get; set; }
    public bool WorkoutNeedsReview { get; set; }
    public List<ClientWorkoutItemVm> WorkoutItems { get; set; } = [];
    public string? NutritionTitle { get; set; }
    public int? NutritionVersion { get; set; }
    public bool NutritionNeedsReview { get; set; }
    public int? Calories { get; set; }
    public decimal? ProteinGrams { get; set; }
    public decimal? CarbsGrams { get; set; }
    public decimal? FatGrams { get; set; }
    public List<ClientMealVm> Meals { get; set; } = [];
}

public sealed class ClientActivityForm
{
    [Required, RegularExpression("workout|meal|other")] public string ActivityType { get; set; } = "";
    [Required] public DateOnly ActivityDate { get; set; }
    [StringLength(200)] public string? Label { get; set; }
}

public sealed class ClientMeasurementForm
{
    [Range(typeof(decimal), "20", "500")] public decimal WeightKg { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal? BodyFatPercent { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal? MusclePercent { get; set; }
}

/// <summary>A weekly review of the seven days ending on ProgressDate.</summary>
public sealed class ClientProgressForm : IValidatableObject
{
    public DateOnly ProgressDate { get; set; } = LIFT.Services.ClientLocalDate.Today;
    [Range(typeof(decimal), "20", "500")] public decimal? WeightKg { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal? BodyFatPercent { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal? MusclePercent { get; set; }
    [StringLength(140)] public string? Notes { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ProgressDate == default || ProgressDate > LIFT.Services.ClientLocalDate.Today)
            yield return new ValidationResult("Choose today or an earlier date.", [nameof(ProgressDate)]);
        if (ProgressDate.DayNumber < 6)
            yield return new ValidationResult("Choose a date that includes a full week.", [nameof(ProgressDate)]);
        if ((BodyFatPercent.HasValue || MusclePercent.HasValue) && !WeightKg.HasValue)
            yield return new ValidationResult("Include your weight when recording body measurements.", [nameof(WeightKg)]);
        if (!WeightKg.HasValue && string.IsNullOrWhiteSpace(Notes))
            yield return new ValidationResult("Add your weight or notes.");
    }
}

public sealed class ClientProgressVm {
    public ClientProgressForm Form { get; set; } = new();
    public bool OpenProgressDialog { get; set; }
    public List<ClientActivityLog> Activities { get; set; } = [];
    public List<ClientMeasurement> Measurements { get; set; } = [];
}

public sealed class ClientNotificationsVm
{
    public List<LiftNotification> Items { get; set; } = [];
}
