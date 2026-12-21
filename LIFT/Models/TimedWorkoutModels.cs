namespace LIFT.Models;

public sealed record TimedWorkoutBlock(int ExerciseId, int Minutes);

public sealed record TimedWorkoutExercise(int Id, string Name, string Equipment);

public sealed record TimedWorkoutStep(string Name, int Minutes);

public sealed record TimedWorkoutSession(Guid Id, Guid ClientId, DateOnly Date, int AvailableMinutes,
    int WarmupMinutes, int RestMinutes, TimedWorkoutStep[] Steps)
{
    public int TotalMinutes => WarmupMinutes + RestMinutes * (Steps.Length - 1) + Steps.Sum(x => x.Minutes);
}
