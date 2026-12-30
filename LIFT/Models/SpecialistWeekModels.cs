namespace LIFT.Models;

public sealed record BodyReading(string Name, string Unit, decimal? Value, DateOnly? Date, decimal? Change);
public sealed record WeekFoodDay(DateOnly Day, IReadOnlyList<ClientFoodEntry> Meals)
{
    public bool Complete => Meals.Count > 0 && Meals.All(x => x.Calories.HasValue);
}
public sealed record WeekExercise(string Name, int Days, int Sets, int Reps, decimal? TopWeightKg, bool Timed)
{
    public bool WeightMissing { get; init; }
}

/// <summary>One Monday-to-Sunday week of a client's record, limited to what the viewing specialist may see.</summary>
public sealed record SpecialistWeekVm(string Role, Guid ClientId, DateOnly Start, DateOnly Today)
{
    public DateOnly End => Start.AddDays(6);
    public IReadOnlyList<BodyReading> Body { get; init; } = [];
    public IReadOnlyList<WeekFoodDay> Food { get; init; } = [];
    public NutritionTargets? Targets { get; init; }
    public IReadOnlyList<WeekExercise> Exercises { get; init; } = [];
    public IReadOnlyList<ClientWorkoutCompletion> Completions { get; init; } = [];
    public int TrainedDays { get; init; }
    public int PlannedDays { get; init; }

    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>
    /// Latest value up to the end of the week with its change from the reading before it. Fat mass is weight times
    /// fat percentage and is only given when both came from the same reading.
    /// </summary>
    public static BodyReading[] Readings(IEnumerable<ClientMeasurement> measurements, decimal? heightCm)
    {
        var rows = measurements.OrderByDescending(x => x.RecordedAt).ToArray();
        BodyReading Read(string name, string unit, Func<ClientMeasurement, decimal?> value)
        {
            var found = rows.Select(x => (Date: DateOnly.FromDateTime(x.RecordedAt.UtcDateTime), Value: value(x))).Where(x => x.Value.HasValue).Take(2).ToArray();
            return new(name, unit, found.Length > 0 ? Math.Round(found[0].Value!.Value, 1) : null, found.Length > 0 ? found[0].Date : null,
                found.Length > 1 ? Math.Round(found[0].Value!.Value, 1) - Math.Round(found[1].Value!.Value, 1) : null);
        }
        var metres = heightCm is >= 100 and <= 250 ? heightCm.Value / 100 : (decimal?)null;
        return [Read("Weight", "kg", x => x.WeightKg), Read("BMI (weight for height)", "", x => metres is { } m ? x.WeightKg / (m * m) : null),
            Read("Body fat (% of weight)", "%", x => x.BodyFatPercent), Read("Fat weight (kg)", "kg", x => x.WeightKg * x.BodyFatPercent / 100), Read("Muscle (% of weight)", "%", x => x.MusclePercent)];
    }
}
