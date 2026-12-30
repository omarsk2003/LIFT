using LIFT.Models;
using LIFT.Services;

internal static class PlanDisplayChecks
{
    public static void Run(Action<bool, string> check)
    {
        check(PlanDisplay.Day(1, false) == "Monday" && PlanDisplay.Day("7", false) == "Sunday" && PlanDisplay.Day(1, true) == "Day 1" && PlanDisplay.Day((string?)null, false) == "—", "weekly plans show weekday names");
        var tuesday = new DateOnly(2026, 12, 29);
        var week = new PlanTerm(Guid.Empty, Guid.Empty, "weekly", tuesday.AddDays(-1));
        check(new[] { 1, 3, 5 }.OrderBy(x => PlanDisplay.FromToday(x, false, tuesday)).SequenceEqual([3, 5, 1]) && PlanDisplay.FromToday("2", false, tuesday) == 0 && PlanDisplay.FromToday("1", true, tuesday) == 0, "a weekly plan starts from today's weekday");
        check(PlanDisplay.Dated(2, false, tuesday, null) == new PlanDay("Tuesday", tuesday, true, false) && PlanDisplay.Dated(5, false, tuesday, week) == new PlanDay("Friday", new(2027, 1, 1), false, false) && PlanDisplay.Dated(1, false, tuesday, null).Date == new DateOnly(2027, 1, 4), "plan days carry their next date");
        check(PlanDisplay.Dated(1, false, tuesday, week) == new PlanDay("Monday", tuesday.AddDays(-1), false, true) && !PlanDisplay.Dated(1, false, tuesday, week with { Start = tuesday }).Passed && !PlanDisplay.Dated(1, false, tuesday, week with { Start = tuesday.AddDays(-9) }).Passed, "a day that went by in a running plan is marked with its own date");
        check(PlanDisplay.Dated(1, true, tuesday, null) == new PlanDay("Day 1", null, false, false) && PlanDisplay.Dated((string?)null, false, tuesday, null).Name == "—", "a one-day plan has no weekday date");
        ClientWorkoutItemVm Item(byte day, bool done = false) => new(Guid.NewGuid(), day, "Squat", 3, "10", 5, null, done);
        ClientMealVm Meal(string name) => new(Guid.NewGuid(), name, "Eggs\n650 kcal | P 30g · C 80g · F 20g", false);
        var plans = new ClientPlansVm { WorkoutVersion = 1, NutritionVersion = 1, Term = week, WorkoutItems = [Item(1), Item(2, true), Item(2), Item(5)], Meals = [Meal("Day 2 · Breakfast"), Meal("Day 3 · Breakfast")] };
        var due = ClientToday.From(plans, tuesday);
        check(due.Workouts.Count == 2 && due.Workouts.Count(x => x.DoneToday) == 1 && due.Meals.Single().Parts.Name == "Breakfast" && due.NextWorkout?.Name == "Friday", "the dashboard shows today's exercises and meals only");
        var rest = ClientToday.From(plans, tuesday.AddDays(1));
        check(rest.HasWorkoutPlan && rest.Workouts.Count == 0 && rest.NextWorkout is { Name: "Friday" } && rest.Meals.Count == 1, "a rest day names the next workout");
        plans.Term = week with { Period = "daily" }; plans.WorkoutItems = [Item(1)]; plans.Meals = [Meal("Day 1 · Breakfast")];
        check(ClientToday.From(plans, tuesday) is { Workouts.Count: 1, Meals.Count: 1, NextWorkout: null } && !ClientToday.From(new ClientPlansVm(), tuesday).HasWorkoutPlan, "a one-day plan belongs to today and no plan stays empty");
        check(PlanExerciseCatalog.All.All(x => PlanDisplay.Exercise(x.Ar) is { Length: > 2 } name && !AiResponseLanguage.IsArabic(name) && PlanExerciseCatalog.IdOf(name) == x.Id), "every plan exercise has an English title that finds the same exercise");
        check(PlanDisplay.Exercise("Goblet squat") == "Goblet squat" && PlanDisplay.Exercise("تمرين خاص") == "تمرين خاص", "other exercise names stay as written");
        check(PlanDisplay.Exercise("تمرين سوبرمان (30 ثانية)") == "Superman (30 sec)" && PlanDisplay.Exercise("مشي (20 دقيقة)") == "Walking (20 min)" && PlanDisplay.Exercise("سكوات") == "Squat" && PlanDisplay.Exercise("لعبة خاصة (5 دقيقة)") == "لعبة خاصة (5 دقيقة)", "logged exercises are shown in English with their time");
        check(PlanVideo.Matches("Lunch: grilled tilapia with cooked pasta", "غداء: سمك بلطي مشوي مع معكرونة مسلوقة") && !PlanVideo.Matches("Lunch: grilled salmon with cooked pasta", "غداء: سمك بلطي مشوي مع معكرونة مسلوقة"), "a meal video matches in either language");
    }
}
