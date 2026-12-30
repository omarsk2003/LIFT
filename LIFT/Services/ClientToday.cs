using LIFT.Models;

namespace LIFT.Services;

/// <summary>What the client's published plans hold for one date: the dashboard answer to "what do I do today?".</summary>
public sealed record ClientToday(DateOnly Date, bool HasWorkoutPlan, bool HasNutritionPlan, List<ClientWorkoutItemVm> Workouts, List<ClientTodayMeal> Meals, PlanDay? NextWorkout)
{
    public static ClientToday From(ClientPlansVm plans, DateOnly today)
    {
        var number = PlanDisplay.Number(today);
        var daily = plans.Term?.Period == "daily";
        var oneDay = daily || plans.Term is null && PlanDisplay.OneDay(plans.WorkoutItems.Select(x => (int)x.Day));
        var next = oneDay ? null : plans.WorkoutItems.Select(x => (int)x.Day).Distinct().Where(x => x != number)
            .OrderBy(x => PlanDisplay.FromToday(x, false, today)).Select(x => (int?)x).FirstOrDefault();
        var meals = plans.Meals.Select(x => new ClientTodayMeal(x, PlanReviewMeal.From(new NutritionMealVm(x.Name, x.Description)))).ToList();
        var allMeals = daily || plans.Term is null && PlanDisplay.OneDay(meals.Select(x => x.Parts.Day));
        return new(today, plans.WorkoutVersion is not null, plans.NutritionVersion is not null,
            plans.WorkoutItems.Where(x => oneDay || x.Day == number).ToList(),
            meals.Where(x => allMeals || x.Parts.Day is null || x.Parts.Day == number.ToString()).ToList(),
            next is null ? null : PlanDisplay.Dated(next, false, today, plans.Term));
    }
}

public sealed record ClientTodayMeal(ClientMealVm Item, PlanReviewMeal Parts);
