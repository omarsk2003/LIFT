using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>Marking a plan item done writes it to the calendar once, with its details, and undoing it leaves nothing behind.</summary>
internal static class PlanCompletionChecks
{
    public static async Task RunAsync(LiftDbContext db, Func<string, Task<Guid>> client, Guid coach, Guid nutritionist, Action<bool, string> check)
    {
        var day = new DateOnly(2026, 12, 29); var now = DateTimeOffset.UtcNow;
        ClientWorkoutEntry? Entry(string name, string? reps, short? minutes = 10, short? sets = 3) =>
            ClientWorkoutLog.FromPlan(new WorkoutPlanItem { ExerciseName = name, Reps = reps, DurationMinutes = minutes, Sets = sets }, Guid.NewGuid(), day, now);
        check(Entry("تمرين الضغط", "12-15") is { Sets: 3, Reps: 12, WeightNote: "bodyweight", WeightKg: null }, "a rep range is recorded at its lower end");
        check(Entry("تمرين سوبرمان", "30 sec") is { ExerciseName: "تمرين سوبرمان (30 ثانية)", Sets: 3, Reps: 1 } && Entry("ملاكمة الظل", "10 min", sets: 1) is { ExerciseName: "ملاكمة الظل (10 دقيقة)", Sets: 1 }, "timed plan exercises keep their duration");
        check(Entry("Incline walk", null, 20, null) is { ExerciseName: "Incline walk (20 min)", Sets: 1 } && Entry("Rest", null, null) is null, "duration-only items are recorded and items without numbers are not invented");
        check(Entry("Goblet squat", "10") is { WeightNote: "unspecified", WeightKg: null } && Entry("طحن البطن بالكيبل", "12") is { WeightNote: "unspecified" } && Entry("رفع الرجل الجانبي", "12") is { WeightNote: "bodyweight" }, "an unknown equipment weight is not called bodyweight");

        var id = await client("premium");
        PlanVersion Plan(string type, Guid by) => new() { Id = Guid.NewGuid(), ClientId = id, PlanType = type, VersionNumber = 1, Title = "Completion plan", Status = "approved",
            Source = "specialist", ReviewedBy = by, ApprovedAt = now, CreatedAt = now, PublishedAt = now, ProfileRevision = 0 };
        var workout = Plan("workout", coach); var nutrition = Plan("nutrition", nutritionist);
        db.PlanVersions.AddRange(workout, nutrition); await db.SaveChangesAsync();
        var push = new WorkoutPlanItem { Id = Guid.NewGuid(), PlanVersionId = workout.Id, DayOfWeek = 1, ExerciseName = "تمرين الضغط", Sets = 3, Reps = "12-15", DurationMinutes = 10 };
        var lunch = new NutritionPlanMeal { Id = Guid.NewGuid(), PlanVersionId = nutrition.Id, MealName = "Day 1 · غداء: سمك مع أرز", Description = "سمك 150 غرام، أرز 200 غرام\n650 kcal | P 40.5g · C 80g · F 18.2g" };
        var plain = new NutritionPlanMeal { Id = Guid.NewGuid(), PlanVersionId = nutrition.Id, SortOrder = 1, MealName = "Overnight oats", Description = "Oats and yogurt." };
        db.AddRange(push, lunch, plain); await db.SaveChangesAsync();
        var service = new ClientService(db, TimeProvider.System);
        var workflow = new ClientAiWorkflow(db, null!, new ClientAiWorkflowSchema(new Phase3Checks.TestEnvironment()), TimeProvider.System, NullLogger<ClientAiWorkflow>.Instance, null!);
        Task<ClientFoodHistoryVm> Calendar() => workflow.FoodHistoryAsync(id, workflow.Today, default);

        check(await service.TogglePlanItemAsync(id, push.Id, "workout") && await service.TogglePlanItemAsync(id, lunch.Id, "meal") && await service.TogglePlanItemAsync(id, plain.Id, "meal"), "plan items are marked done");
        var calendar = await Calendar();
        check(calendar.DayWorkouts is [{ ExerciseName: "تمرين الضغط", Sets: 3, Reps: 12 }] && calendar.DayWorkoutCompletions.Count == 0, "a completed exercise appears once in the calendar with sets and reps");
        var fish = calendar.DayEntries.Single(x => x.Food.Description.StartsWith("غداء: سمك مع أرز"));
        check(calendar.DayEntries.Count == 2 && fish is { FromPlan: true, Food: { Calories: 650, Protein: 40.5m, Carbs: 80m, Fat: 18.2m } } && !fish.Food.Description.Contains("kcal"), "a logged plan meal appears once in the calendar with its calories and macros");
        check(calendar.DayEntries.Single(x => x.Food.Description.StartsWith("Overnight oats")).Food.Calories is null, "a plan meal without calories is logged without inventing them");
        var plans = await service.GetPlansAsync(id);
        check(plans.WorkoutItems.Single().DoneToday && plans.Meals.All(x => x.DoneToday), "the plan page shows the items as done");
        var today = (await service.GetDashboardAsync(id)).RecentDays[^1];
        check(today is { Workouts: 1, Meals: 2 } && (await service.GetDashboardAsync(id)).ActivityCount == 3, "the dashboard counts each completed item once");
        check((await workflow.SpecialistWeekAsync(coach, "coach", id, null, default)) is { Exercises: [{ Sets: 3, Reps: 36, WeightMissing: false }], Completions.Count: 0, TrainedDays: 1 } &&
            (await workflow.SpecialistWeekAsync(nutritionist, "nutritionist", id, null, default))!.Food.SelectMany(x => x.Meals).Sum(x => x.Calories) == 650, "the coach and nutritionist see it in their weekly reports");

        check(await service.TogglePlanItemAsync(id, push.Id, "workout") && await service.TogglePlanItemAsync(id, lunch.Id, "meal") && await service.TogglePlanItemAsync(id, plain.Id, "meal"), "plan items are unmarked");
        calendar = await Calendar();
        check(calendar.DayWorkouts.Count == 0 && calendar.DayWorkoutCompletions.Count == 0 && calendar.DayEntries.Count == 0 && !await db.ActivityLogs.AnyAsync(x => x.ClientId == id), "unmarking removes the calendar records completely");
        await service.TogglePlanItemAsync(id, push.Id, "workout");
        check(await workflow.RemoveWorkoutHistoryAsync(id, (await Calendar()).DayWorkouts.Single().Id, default) && !(await service.GetPlansAsync(id)).WorkoutItems.Single().DoneToday, "removing it from the calendar unmarks it in the plan");
        check(!await service.TogglePlanItemAsync(await client("premium"), push.Id, "workout"), "another client cannot complete this plan");
        workout.PublishedAt = nutrition.PublishedAt = null; await db.SaveChangesAsync();
    }
}
