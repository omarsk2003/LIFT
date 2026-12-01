using LIFT.Models;

namespace LIFT.Services;

public static class ClientAiNutritionPolicy
{
    // Mifflin-St Jeor REE: https://pubmed.ncbi.nlm.nih.gov/2305711/
    // Initial estimates are maintenance estimates for healthy adults, not a therapeutic prescription.
    public static NutritionTargets? Estimate(ClientProfile profile, decimal? weight, string? sex, bool? healthyAdult, DateOnly day)
    {
        if (healthyAdult != true || sex is not ("male" or "female") || profile.BirthDate is null ||
            profile.HeightCm is not (>= 120 and <= 230) || weight is not (>= 40 and <= 250)) return null;
        var age = day.Year - profile.BirthDate.Value.Year;
        if (profile.BirthDate.Value > day.AddYears(-age)) age--;
        if (age is < 18 or > 80) return null;
        var multiplier = profile.ActivityLevel?.Trim().ToLowerInvariant() switch
        {
            "low" => 1.2m, "light" => 1.375m, "moderate" => 1.55m, "high" => 1.725m,
            _ => 0m
        };
        if (multiplier == 0) return null;
        var resting = 10 * weight.Value + 6.25m * profile.HeightCm.Value - 5 * age + (sex == "male" ? 5 : -161);
        var calories = (int)(Math.Round(resting * multiplier / 10) * 10);
        if (calories is < 1200 or > 4500) return null;
        var protein = Math.Round(calories * .20m / 4, 1);
        var fat = Math.Round(calories * .30m / 9, 1);
        var carbs = Math.Round((calories - protein * 4 - fat * 9) / 4, 1);
        return new(calories, protein, carbs, fat, "Estimated maintenance · Mifflin-St Jeor · specialist review required");
    }

    public static bool ValidTargets(NutritionTargets targets) => targets.Calories is >= 1200 and <= 5000 &&
        targets.Protein is > 0 and <= 500 && targets.Carbs is > 0 and <= 800 && targets.Fat is > 0 and <= 300 &&
        Math.Abs(4 * targets.Protein + 4 * targets.Carbs + 9 * targets.Fat - targets.Calories) <= targets.Calories * .10m;

    public static bool ValidMeals(IReadOnlyList<AiMealDraft> meals, int days, NutritionTargets targets)
    {
        if (days is not (1 or 7) || meals.Count < days || meals.Count > days * 6 || meals.Any(x =>
            x is null || x.Day < 1 || x.Day > days || string.IsNullOrWhiteSpace(x.Name) || x.Name.Length > 80 ||
            string.IsNullOrWhiteSpace(x.Description) || x.Description.Length > 700 ||
            x.Protein is < 0 or > 200 || x.Carbs is < 0 or > 300 || x.Fat is < 0 or > 120)) return false;
        return Enumerable.Range(1, days).All(day =>
        {
            var daily = meals.Where(x => x.Day == day).ToList();
            return daily.Count is >= 1 and <= 6 && Math.Abs(daily.Sum(x => x.Calories) - targets.Calories) <= targets.Calories * .10m &&
                Math.Abs(daily.Sum(x => x.Protein) - targets.Protein) <= Math.Max(10, targets.Protein * .15m) &&
                Math.Abs(daily.Sum(x => x.Carbs) - targets.Carbs) <= Math.Max(10, targets.Carbs * .15m) &&
                Math.Abs(daily.Sum(x => x.Fat) - targets.Fat) <= Math.Max(5, targets.Fat * .15m);
        });
    }

    public static List<AiMealDraft> FitPortions(List<AiMealDraft> meals, int days, NutritionTargets targets)
    {
        if (ValidMeals(meals, days, targets)) return meals;
        if (days is not (1 or 7) || meals.Count > days * 6 || meals.Any(x => x is null ||
            x.Protein is < 0 or > 200 || x.Carbs is < 0 or > 300 || x.Fat is < 0 or > 120)) return meals;
        var scaled = new List<AiMealDraft>();
        for (var day = 1; day <= days; day++)
        {
            var daily = meals.Where(x => x.Day == day).ToList();
            var calories = daily.Sum(x => x.Calories);
            if (calories <= 0) return meals;
            var factor = (decimal)targets.Calories / calories;
            if (factor is < .75m or > 1.5m) return meals;
            foreach (var meal in daily)
                scaled.Add(new AiMealDraft { Day = day, Name = meal.Name,
                    Description = meal.Description + $"\nحجم الحصة / Portion: multiply ALL listed ingredient quantities by {factor:0.00} (estimated).",
                    Protein = Math.Round(meal.Protein * factor, 2), Carbs = Math.Round(meal.Carbs * factor, 2),
                    Fat = Math.Round(meal.Fat * factor, 2) });
        }
        // Scaling changes every ingredient quantity and macro together; ratios must still pass the same checks.
        return ValidMeals(scaled, days, targets) ? scaled : meals;
    }
}
