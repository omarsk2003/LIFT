namespace LIFT.Models;

public sealed record TimedWorkoutBlock(int ExerciseId, int Minutes);

public sealed record TimedWorkoutExercise(int Id, string Name, string Equipment);

public sealed record TimedWorkoutStep(string Name, int Minutes);

public sealed record TimedWorkoutSession(Guid Id, Guid ClientId, DateOnly Date, int AvailableMinutes,
    int WarmupMinutes, int RestMinutes, TimedWorkoutStep[] Steps)
{
    public int TotalMinutes => WarmupMinutes + RestMinutes * (Steps.Length - 1) + Steps.Sum(x => x.Minutes);
}

public sealed class TimedWorkoutState
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public string SessionJson { get; set; } = "";
    public string CompletedJson { get; set; } = "[]";
    public string Equipment { get; set; } = "bodyweight";
    public int ProfileRevision { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
}

public sealed record SavedTimedWorkout(TimedWorkoutSession Session, int[] Completed, string Equipment);
public sealed record TimedWorkoutSaveResult(bool Success, bool Closed, string? Error = null);
