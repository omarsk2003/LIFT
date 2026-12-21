using System.Text.Json;
using System.Globalization;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public static class PlanWorkflowSnapshots
{
    public static string ProfileContext(ClientProfile p, IEnumerable<byte> days, string domain)
    {
        if (domain == "workout") return JsonSerializer.Serialize(new
        {
            p.Goal, p.GoalNote, p.BirthDate, p.HeightCm, p.StartingWeightKg, p.FitnessLevel, p.ActivityLevel,
            p.TrainingLocation, p.SessionMinutes, p.PreferredTrainingTime, p.SleepHours, p.ScheduleNotes,
            p.HealthNotes, p.HealthLimitationsStatus, p.InjuryDetails, p.RestrictedMovements, p.HealthInstructions,
            p.Sport, TrainingDays = days.Order().ToArray()
        });
        if (domain == "nutrition") return JsonSerializer.Serialize(new
        {
            p.Goal, p.GoalNote, p.BirthDate, p.HeightCm, p.StartingWeightKg, p.ActivityLevel,
            p.HealthNotes, p.HealthInstructions, p.FoodHabits, p.DietaryPreferences, p.FoodAllergyStatus,
            p.FoodAllergies, p.AvoidedFoods, p.CookingStyle
        });
        throw new ArgumentException("Unknown plan domain.");
    }

    public static async Task<string> ContentAsync(LiftDbContext db, PlanVersion plan, CancellationToken ct)
    {
        // Exclude mutable publication/review metadata; preserve exact item IDs, order, and content.
        // SQL decimal scale (123.50) and in-memory scale (123.5) must compare as the same content.
        static string? Number(decimal? value) => value?.ToString("G29", CultureInfo.InvariantCulture);
        var header = new { plan.Id, plan.ClientId, plan.PlanType, plan.VersionNumber, plan.Source,
            plan.Title, plan.Notes, plan.Calories, ProteinGrams = Number(plan.ProteinGrams),
            CarbsGrams = Number(plan.CarbsGrams), FatGrams = Number(plan.FatGrams) };
        if (plan.PlanType == "workout")
        {
            var items = await db.WorkoutPlanItems.AsNoTracking().Where(x => x.PlanVersionId == plan.Id)
                .OrderBy(x => x.DayOfWeek).ThenBy(x => x.SortOrder).ThenBy(x => x.Id).ToListAsync(ct);
            return JsonSerializer.Serialize(new { Header = header, Items = items });
        }
        if (plan.PlanType == "nutrition")
        {
            var items = await db.NutritionPlanMeals.AsNoTracking().Where(x => x.PlanVersionId == plan.Id)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToListAsync(ct);
            return JsonSerializer.Serialize(new { Header = header, Items = items });
        }
        throw new ArgumentException("Unknown plan domain.");
    }
}
