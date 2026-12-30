using System.Text.Json;
using System.Text.Json.Nodes;
using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>"I ate X, log it" must reach the calendar without a confirmation step, and only when it is true and new.</summary>
internal static class AutomaticLoggingChecks
{
    public static async Task Run(LiftDbContext db, Guid client, Action<bool, string> check)
    {
        var knowledge = new ClientKnowledge(Path.GetFullPath("LIFT/App_Data/Knowledge"));
        var fake = new Model();
        var workflow = new ClientAiWorkflow(db, fake, new ClientAiWorkflowSchema(new Phase3Checks.TestEnvironment()), TimeProvider.System,
            NullLogger<ClientAiWorkflow>.Instance, null!, new ClientMealAgent(fake, knowledge));
        var profile = await db.ClientProfiles.AsNoTracking().SingleAsync(x => x.UserId == client);
        var model = await db.AiModels.FirstAsync();
        var conversation = new AiConversation { Id = Guid.NewGuid(), ClientId = client, CreatedAt = DateTimeOffset.UtcNow };
        db.AiConversations.Add(conversation); await db.SaveChangesAsync();
        ClientAiRoute Guess(string intent) => new() { Intent = intent, PlanType = "", Period = "", Sex = "", HealthyAdult = "", MealText = "", Portion = "",
            InScope = intent != "general", NeedsWeb = false, NeedsLocation = false, SearchQuery = "", Context = "none" };
        async Task<string> Say(string text, string intent = "general") => (await workflow.HandleAsync(client, profile, model, text, default,
            decision: Guess(intent), conversationId: conversation.Id, saveMeals: true))!;
        Task<int> Count() => db.ClientFoodEntries.CountAsync(x => x.ClientId == client);
        async Task<ClientFoodEntry> Last() => await db.ClientFoodEntries.AsNoTracking().Where(x => x.ClientId == client).OrderByDescending(x => x.CreatedAt).FirstAsync();

        var start = await Count();
        fake.Items = [("200 غرام أرز", "رز", "rice, white, cooked", 200), ("بيضتين", "بيض", "egg, whole, boiled", 100)];
        var reply = await Say("أكلت 200 غرام أرز وبيضتين سجلي الوجبة هاي");
        var entry = await Last();
        check(await Count() == start + 1 && entry.Day == workflow.Today && entry.Calories > 0 && entry.Protein > 0 && reply.Contains("سجّلت وجبتك"),
            "a reported meal is stored immediately with nutrition, even when the model misroutes it");
        check(entry.Description.StartsWith("أكلت 200 غرام أرز وبيضتين\n") && !entry.Description.Contains("سجلي") && entry.Description.Contains("- بيض: تقريبًا 100 غ") &&
            entry.Description.Contains("- رز: 200 غ"), "stated grams are kept and estimated portions are marked as estimates");
        check(reply.Contains($"{entry.Calories} سعرة") && (await workflow.GetAsync(client, default)).DraftId is null, "the reply reports the stored values and leaves nothing to confirm");
        var calendar = await workflow.FoodHistoryAsync(client, workflow.HistoryDay(null), default);
        check(calendar.DayEntries.Any(x => x.Food.Id == entry.Id), "the stored meal appears in the calendar that the specialists read");
        check((await Say("أكلت 200 غرام أرز وبيضتين سجلي الوجبة هاي")).Contains("قبل شوي") && await Count() == start + 1, "sending the same meal again does not duplicate it");

        fake.Items = [("200 غرام أرز", "رز", "rice, white, cooked", 350)];
        await Say("أكلت 200 غرام أرز اليوم سجليها");
        check((await Last()).Calories is null, "nutrition is left unknown when the model contradicts the stated grams");
        fake.Items = [("كبسة", "كبسة", "zzqx", 250)];
        reply = await Say("أكلت كبسة سجليها");
        check((await Last()).Description == "أكلت كبسة" && (await Last()).Calories is null && reply.Contains("بدون سعرات"), "a food without a reference is stored honestly without calories");

        var before = await Count();
        reply = await Say("مبارح أكلت رز سجليه");
        check(reply.Contains("تقويم") && await Count() == before, "yesterday's food is never stored as today's");
        foreach (var text in new[] { "بدي آكل رز شو رأيك", "ما أكلت إشي اليوم", "لو أكلت رز كم سعرة", "شو أكلت اليوم؟" })
            check(!ClientMealAgent.ExplicitLog(text), "food that was not reported for logging is not stored: " + text);
        var plan = new ClientAiWorkflowState { Intent = "plan", PlanType = "workout", DraftId = Guid.NewGuid(), Preview = "pending", UpdatedAt = DateTimeOffset.UtcNow };
        fake.Items = [("تفاحة", "تفاح", "apple, raw", 180)];
        await workflow.HandleAsync(client, profile, model, "أكلت تفاحة سجليها", default, decision: Guess("general"), currentState: plan, conversationId: conversation.Id, saveMeals: true);
        check((await Last()).Description.StartsWith("أكلت تفاحة") && plan.DraftId is not null && plan.Intent == "plan", "logging a meal keeps a plan that is waiting for confirmation");

        async Task<ClientWorkoutLog.Extraction> Workout(string text) => ClientWorkoutLog.IsRequest(text) ? await ClientWorkoutLog.AnalyzeAsync(null!, "", text, default) : throw new InvalidOperationException("not recognised");
        var report = await Workout("عملت سكوات 3 جولات 10 عدات وزن 40 كيلو وضغط 3 جولات 15 عدة سجلي التمارين هاي");
        check(report.Status == "ready" && report.Exercises is [{ Name: "سكوات", Weight: 40, Sets: 3, Reps: 10 }, { Name: "ضغط", Unit: "bodyweight", Sets: 3, Reps: 15 }],
            "several exercises in one sentence are read without questions");
        report = await Workout("عملت بلانك 3 جولات 30 ثانية ومشيت 20 دقيقة سجليهم");
        check(report.Exercises is [{ Name: "بلانك (30 ثانية)", Sets: 3 }, { Name: "مشي (20 دقيقة)", Sets: 1 }], "timed exercises keep their duration");
        check(ClientWorkoutLog.Parse("""{"status":"ready","question":"","exercises":[{"name":"ضغط صدر بالبار","weight":null,"unit":"bodyweight","sets":3,"reps":10,"weightNote":"unspecified"}]}""",
            "عملت ضغط صدر بالبار 3 جولات 10 عدات").Status == "clarify", "a weighted exercise still needs its weight");
        check(!ClientWorkoutLog.IsRequest("رح امشي 20 دقيقة") && !ClientWorkoutLog.IsRequest("كم سعرة بحرق المشي 20 دقيقة"), "planned exercise and questions are not logged");
        var saved = await workflow.RecordWorkoutLogAsync(client, conversation, "سجلي", model.Id, report, false, default);
        calendar = await workflow.FoodHistoryAsync(client, workflow.HistoryDay(null), default);
        check(saved == conversation.Id && calendar.DayWorkouts.Any(x => x.ExerciseName == "مشي (20 دقيقة)"), "logged exercises appear in the same calendar");
        var coach = calendar.WorkoutsOnly(); var nutritionist = calendar.FoodOnly();
        check(coach.MonthEntries.Count == 0 && coach.Activities.Count == 0 && coach.DayWorkouts.Count > 0, "the coach receives exercise and no food");
        check(nutritionist.Workouts.Count == 0 && nutritionist.WorkoutCompletions.Count == 0 && nutritionist.Activities.Count == 0 && nutritionist.DayEntries.Count > 0, "the nutritionist receives food and no exercise");
        check(workflow.HistoryDay(workflow.Today.AddDays(1)) == workflow.Today && workflow.HistoryDay(new DateOnly(1, 1, 1)) == workflow.Today, "calendar days outside the record fall back to today");
    }

    public static async Task RunAccess(LiftDbContext db, Func<string, Task<Guid>> client, Guid coach, Guid nutritionist, Action<bool, string> check)
    {
        var workflow = new ClientAiWorkflow(db, null!, new ClientAiWorkflowSchema(new Phase3Checks.TestEnvironment()), TimeProvider.System,
            NullLogger<ClientAiWorkflow>.Instance, null!);
        foreach (var (code, coachSees, nutritionistSees) in new[] { ("ai_coach", true, false), ("ai_nutritionist", false, true), ("premium", true, true), ("ai", false, false), ("free", false, false) })
        {
            var id = await client(code);
            var subscription = await db.Subscriptions.SingleAsync(x => x.ClientId == id);
            // A leftover assignment for a service the subscription does not include must not open the record.
            foreach (var (person, role) in new[] { (coach, "coach"), (nutritionist, "nutritionist") })
                if (!await db.SpecialistAssignments.AnyAsync(x => x.ClientId == id && x.SpecialistRole == role))
                    db.SpecialistAssignments.Add(new SpecialistAssignment { Id = Guid.NewGuid(), ClientId = id, SubscriptionId = subscription.Id,
                        SpecialistId = person, SpecialistRole = role, AssignedAt = DateTimeOffset.UtcNow });
            db.ClientFoodEntries.Add(new() { Id = Guid.NewGuid(), ClientId = id, Day = workflow.Today, Description = "rice", CreatedAt = DateTimeOffset.UtcNow });
            db.ClientWorkoutEntries.Add(new() { Id = Guid.NewGuid(), ClientId = id, Day = workflow.Today, ExerciseName = "Push-up", Sets = 3, Reps = 12, WeightNote = "bodyweight", CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
            var training = await workflow.SpecialistRecordAsync(coach, "coach", id, null, default);
            var food = await workflow.SpecialistRecordAsync(nutritionist, "nutritionist", id, null, default);
            check((training is { DayWorkouts.Count: 1, MonthEntries.Count: 0 }) == coachSees && (training is null) == !coachSees, $"{code}: coach sees exercise only when included");
            check((food is { DayEntries.Count: 1, Workouts.Count: 0 }) == nutritionistSees && (food is null) == !nutritionistSees, $"{code}: nutritionist sees food only when included");
            check((await workflow.RecordViewerRolesAsync(id, default)).Order().SequenceEqual(new[] { coachSees ? "coach" : null, nutritionistSees ? "nutritionist" : null }.OfType<string>()), $"{code}: the client is told exactly who can see the record");
            check(await workflow.SpecialistRecordAsync(Guid.NewGuid(), "coach", id, null, default) is null && await workflow.SpecialistRecordAsync(coach, "nutritionist", id, null, default) is null, $"{code}: another specialist or role sees nothing");
            var start = SpecialistWeekVm.WeekStart(workflow.Today);
            DateTimeOffset At(int offset) => new(start.AddDays(offset).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero);
            var body175 = await db.ClientProfiles.SingleAsync(x => x.UserId == id); body175.HeightCm = 175;
            db.Measurements.AddRange(new() { Id = Guid.NewGuid(), ClientId = id, RecordedAt = At(-7), WeightKg = 82, BodyFatPercent = 25, MusclePercent = 38 },
                new() { Id = Guid.NewGuid(), ClientId = id, RecordedAt = At(0), WeightKg = 80, BodyFatPercent = 24 });
            db.ClientFoodEntries.Add(new() { Id = Guid.NewGuid(), ClientId = id, Day = start.AddDays(-1), Description = "last week", Calories = 999, CreatedAt = DateTimeOffset.UtcNow });
            db.ClientWorkoutEntries.Add(new() { Id = Guid.NewGuid(), ClientId = id, Day = start, ExerciseName = "push-up", Sets = 2, Reps = 10, WeightNote = "bodyweight", CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
            var coachWeek = await workflow.SpecialistWeekAsync(coach, "coach", id, null, default);
            var foodWeek = await workflow.SpecialistWeekAsync(nutritionist, "nutritionist", id, null, default);
            check(coachWeek is null == !coachSees && foodWeek is null == !nutritionistSees, $"{code}: weekly report follows the subscription");
            if (coachWeek is not null) check(coachWeek is { Food.Count: 0, Targets: null, Exercises: [{ Sets: 5, Reps: 56 }] } && coachWeek.TrainedDays == (workflow.Today == start ? 1 : 2), $"{code}: coach week totals exercise and holds no food");
            if (foodWeek is not null) check(foodWeek is { Exercises.Count: 0, Completions.Count: 0, TrainedDays: 0 } && foodWeek.Food.SelectMany(x => x.Meals).Select(x => x.Description).SequenceEqual(["rice"]) &&
                foodWeek.Food.Count == workflow.Today.DayNumber - start.DayNumber + 1, $"{code}: nutritionist week holds this week's food only");
            if ((coachWeek ?? foodWeek) is { } week)
            {
                var body = week.Body.ToDictionary(x => x.Name);
                check(body["Weight"] is { Value: 80m, Change: -2m } && body["BMI (weight for height)"].Value == 26.1m && body["Body fat (% of weight)"] is { Value: 24m, Change: -1m } && body["Fat weight (kg)"] is { Value: 19.2m, Change: -1.3m } &&
                    body["Muscle (% of weight)"] is { Value: 38m, Change: null } && body["Muscle (% of weight)"].Date == start.AddDays(-7), $"{code}: body composition uses the latest reading of each value");
                var earlier = await workflow.SpecialistWeekAsync(week.Role == "coach" ? coach : nutritionist, week.Role, id, start.AddDays(-7), default);
                check(earlier!.Body[0].Value == 82m && earlier.Start == start.AddDays(-7), $"{code}: an earlier week does not show later measurements");
            }
            subscription.EndsAt = DateTimeOffset.UtcNow.AddMinutes(-1); await db.SaveChangesAsync();
            check(await workflow.SpecialistWeekAsync(coach, "coach", id, null, default) is null && await workflow.SpecialistWeekAsync(nutritionist, "nutritionist", id, null, default) is null, $"{code}: an expired subscription closes the weekly report");
            check(await workflow.SpecialistRecordAsync(coach, "coach", id, null, default) is null && await workflow.SpecialistRecordAsync(nutritionist, "nutritionist", id, null, default) is null, $"{code}: an expired subscription closes the record");
        }
    }

    private sealed class Model : IOllamaClient
    {
        public (string Evidence, string Label, string Food, decimal Grams)[] Items = [];
        public Task<string> ChatAsync(string model, IReadOnlyList<OllamaChatMessage> messages, object? format, int maxTokens, CancellationToken cancellationToken, int contextTokens = 4096)
        {
            var fields = JsonSerializer.SerializeToNode(format)!["properties"]!.AsObject();
            if (fields.ContainsKey("items")) return Task.FromResult(JsonSerializer.Serialize(new { status = "ready", question = "",
                items = Items.Select(x => new { evidence = x.Evidence, label = x.Label, food = x.Food, grams = x.Grams }) }));
            var choice = new JsonObject();
            foreach (var (name, field) in fields) choice[name] = field!["enum"]![0]!.GetValue<long>();
            return Task.FromResult(choice.ToJsonString());
        }
    }
}
