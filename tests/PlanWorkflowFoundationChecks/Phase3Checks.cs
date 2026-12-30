using System.Text.Json;
using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

internal static class Phase3Checks
{
    private static ClientAiWorkflow ConsumptionWorkflow(LiftDbContext db) =>
        new(db, new GenerationModel(), new ClientAiWorkflowSchema(new TestEnvironment()), TimeProvider.System,
            NullLogger<ClientAiWorkflow>.Instance, null!);

    internal static async Task CheckNutritionConsumersAsync(LiftDbContext db, Guid client, Guid? planId,
        int? daily, int? lunch, Action<bool, string> check)
    {
        var workflow = ConsumptionWorkflow(db);
        var target = await workflow.LunchTargetAsync(client, default);
        check(target?.Calories == lunch && target?.DailyCalories == daily, "Lifty lunch target resolves accepted nutrition version");
        var profile = await db.ClientProfiles.AsNoTracking().SingleAsync(x => x.UserId == client);
        using var photo = JsonDocument.Parse(await workflow.PhotoMealContextAsync(client, profile, default));
        var photoPlan = photo.RootElement.GetProperty("ApprovedPlan");
        check(daily is null ? photoPlan.ValueKind == JsonValueKind.Null : photoPlan.GetProperty("Calories").GetInt32() == daily,
            "photo meal context resolves accepted daily calories");
        using var context = JsonDocument.Parse(await workflow.ContextAsync(client, default, "nutrition"));
        var plans = context.RootElement.GetProperty("ApprovedPlans");
        check(planId is null ? plans.GetArrayLength() == 0 : plans.GetArrayLength() == 1 &&
            plans[0].GetProperty("Id").GetGuid() == planId, "general AI nutrition context excludes unaccepted plan versions");
        check((await new ClientService(db, TimeProvider.System).GetPlansAsync(client)).Calories == daily, "client nutrition page uses the same active target");
    }

    internal static async Task<(Guid Conversation, Guid Message, int Model)> CheckCalendarConsumersAsync(
        LiftDbContext db, Guid client, int daily, Action<bool, string> check)
    {
        var workflow = ConsumptionWorkflow(db);
        var now = DateTimeOffset.UtcNow;
        var conversation = new AiConversation { Id = Guid.NewGuid(), ClientId = client, Title = "Synthetic calendar test", CreatedAt = now };
        var model = new AiModel { ModelKey = "synthetic-calendar", DisplayName = "Synthetic calendar", Purpose = "chat", Provider = "ollama", CreatedAt = now };
        db.AiModels.Add(model); db.AiConversations.Add(conversation); await db.SaveChangesAsync();
        var message = new AiMessage { Id = Guid.NewGuid(), ConversationId = conversation.Id, Role = "assistant", Body = "Synthetic serving",
            ModelName = ClientSuggestedMeal.SuggestionTag, CreatedAt = now, AiModelId = model.Id };
        var suggestion = ClientSuggestedMeal.Create("Synthetic meal", [new("رز", 200,
            new ClientKnowledge.Food(1, "Synthetic rice", 150, 3, 1, 30, []))]);
        suggestion.MessageId = message.Id;
        db.AiMessages.Add(message); db.ClientMealSuggestions.Add(suggestion); await db.SaveChangesAsync();
        var knowledge = new ClientKnowledge(Path.Combine(Path.GetTempPath(), "LIFT-empty-knowledge-test"));
        check(await workflow.RecordSuggestedMealAsync(client, conversation.Id, message.Id, "اليوم أكلت نص الوجبة", model.Id,
            ClientSuggestedMeal.Confirmation.AdjustedPortion, false, knowledge, default), "partial meal saved against accepted plan");
        var reply = await db.AiMessages.Where(x => x.ConversationId == conversation.Id && x.Role == "assistant")
            .OrderByDescending(x => x.CreatedAt).Select(x => x.Body).FirstAsync();
        check(reply.Contains($"{daily - 150} سعرة"), "remaining calories use accepted target while replacement waits");
        await workflow.RecordWorkoutLogAsync(client, conversation, "Synthetic exercise", model.Id,
            new ClientWorkoutLog.Extraction("ready", "", [new("Bench press", 50, "kg", 3, 10, "total")]), false, default);
        db.ActivityLogs.Add(new ClientActivityLog { Id = Guid.NewGuid(), ClientId = client, ActivityType = "workout",
            ActivityDate = workflow.Today, Label = "Completed timed workout", CompletedAt = now });
        await db.SaveChangesAsync();
        var calendar = await workflow.FoodHistoryAsync(client, workflow.Today, default);
        check(calendar.DayEntries.Count == 1 && calendar.DayEntries[0].Food.Calories == 150 &&
            calendar.DayWorkouts is [{ WeightKg: 50, Sets: 3, Reps: 10 }] && calendar.DayWorkoutCompletions.Count == 1,
            "unaccepted replacement does not prevent food or exercise history; completed workout also appears");
        return (conversation.Id, message.Id, model.Id);
    }

    internal static async Task CheckCalendarBalanceAsync(LiftDbContext db, Guid client,
        (Guid Conversation, Guid Message, int Model) prior, int daily, Action<bool, string> check)
    {
        var workflow = ConsumptionWorkflow(db);
        var knowledge = new ClientKnowledge(Path.Combine(Path.GetTempPath(), "LIFT-empty-knowledge-test"));
        await workflow.RecordSuggestedMealAsync(client, prior.Conversation, prior.Message, "أكلت نفس الوجبة", prior.Model,
            ClientSuggestedMeal.Confirmation.SamePortion, false, knowledge, default);
        var reply = await db.AiMessages.Where(x => x.ConversationId == prior.Conversation && x.Role == "assistant")
            .OrderByDescending(x => x.CreatedAt).Select(x => x.Body).FirstAsync();
        check(reply.Contains($"{daily - 150} سعرة") && (await workflow.FoodAsync(client, default)).Count == 1,
            "new accepted target changes remaining calories without rewriting or duplicating prior intake");
    }

    internal static async Task CheckCalendarEditingAsync(LiftDbContext db, Guid client, Guid other, Action<bool, string> check)
    {
        var workflow = ConsumptionWorkflow(db);
        var today = workflow.Today;
        var yesterday = today.AddDays(-1);
        var meal = new ClientFoodHistoryForm { Day = yesterday, Description = "Chicken 120 g and rice 150 g", Calories = 450, Protein = 35 };
        check(await workflow.SaveFoodHistoryAsync(client, meal, default), "calendar adds a missed meal to yesterday");
        var entry = await db.ClientFoodEntries.SingleAsync(x => x.ClientId == client);
        meal.Id = entry.Id; meal.Description = "Chicken 100 g and rice 100 g"; meal.Calories = 350;
        check(!await workflow.SaveFoodHistoryAsync(other, meal, default), "calendar refuses editing another client's meal");
        check(await workflow.SaveFoodHistoryAsync(client, meal, default), "calendar corrects actual meal quantities");
        check(!await workflow.RemoveFoodHistoryAsync(other, entry.Id, default), "calendar refuses removing another client's meal");
        var exercise = new ClientWorkoutHistoryForm { Day = yesterday, ExerciseName = "Dumbbell row", WeightNote = "each", WeightKg = 12, Sets = 3, Reps = 10 };
        check(await workflow.SaveWorkoutHistoryAsync(client, exercise, default), "calendar records actual weight, sets and reps on selected day");
        var workout = await db.ClientWorkoutEntries.SingleAsync(x => x.ClientId == client);
        exercise.Id = workout.Id; exercise.Sets = 4;
        check(!await workflow.SaveWorkoutHistoryAsync(other, exercise, default) &&
            !await workflow.RemoveWorkoutHistoryAsync(other, workout.Id, default), "calendar workout mutations enforce ownership");
        check(await workflow.SaveWorkoutHistoryAsync(client, exercise, default), "calendar corrects workout performance");
        var performed = new ClientActivityLog { Id = Guid.NewGuid(), ClientId = client, ActivityDate = yesterday,
            ActivityType = "workout", Label = "Partial AI workout (1/2): Walk", CompletedAt = DateTimeOffset.UtcNow };
        var planMeal = new ClientActivityLog { Id = Guid.NewGuid(), ClientId = client, ActivityDate = yesterday,
            ActivityType = "meal", Label = "Lunch", CompletedAt = DateTimeOffset.UtcNow };
        var activity = new ClientActivityLog { Id = Guid.NewGuid(), ClientId = client, ActivityDate = yesterday,
            ActivityType = "other", Label = "Evening walk", CompletedAt = DateTimeOffset.UtcNow };
        db.ActivityLogs.AddRange(performed, planMeal, activity); await db.SaveChangesAsync();
        var calendar = await workflow.FoodHistoryAsync(client, yesterday, default);
        check(calendar.DayEntries.Count == 2 && calendar.DayWorkouts is [{ Sets: 4, WeightKg: 12 }] &&
            calendar.DayWorkoutCompletions.Single().Label.StartsWith("Partial") && calendar.DayActivities.Count == 1,
            "calendar uses performed date for backdated activities and includes partial sessions and other activity");
        var current = await workflow.FoodHistoryAsync(client, today, default);
        check(current.DayEntries.Count == 0 && current.DayWorkouts.Count == 0 && current.DayWorkoutCompletions.Count == 0 &&
            current.DayActivities.Count == 0, "calendar does not move yesterday's records to the day they were entered");
        var correctedPlanMeal = new ClientFoodHistoryForm { Id = planMeal.Id, Day = yesterday, Description = "Half lunch", Calories = 250, Protein = 20 };
        check(await workflow.SaveFoodHistoryAsync(client, correctedPlanMeal, default), "calendar edits actual quantities of a plan meal");
        calendar = await workflow.FoodHistoryAsync(client, yesterday, default);
        check(calendar.DayEntries.Count == 2 && calendar.DayEntries.Single(x => x.FromPlan).Food.Calories == 250 &&
            await db.ActivityLogs.AnyAsync(x => x.Id == planMeal.Id), "corrected plan meal counted once with completion preserved");
        var dashboard = await new ClientService(db, TimeProvider.System).GetDashboardAsync(client);
        var day = dashboard.RecentDays.Single(x => x.Date == yesterday);
        check(day.Meals == 2 && day.Workouts == 2 && dashboard.ActivityCount == 5,
            "dashboard counts calendar entries and plan meals without duplication");
        correctedPlanMeal.Day = today;
        check(await workflow.SaveFoodHistoryAsync(client, correctedPlanMeal, default) &&
            (await workflow.FoodAsync(client, default)).Count == 1, "today's AI food context counts corrected plan meal once");
        check(await workflow.RemoveFoodHistoryAsync(client, planMeal.Id, default) &&
            !await db.ActivityLogs.AnyAsync(x => x.Id == planMeal.Id), "removing corrected plan meal also removes its completion");
        var monthBefore = new DateOnly(today.Year, today.Month, 1).AddDays(-1);
        db.ActivityLogs.Add(new ClientActivityLog { Id = Guid.NewGuid(), ClientId = client, ActivityDate = monthBefore,
            ActivityType = "workout", Label = "Prior month session", CompletedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        check((await workflow.FoodHistoryAsync(client, monthBefore, default)).DayWorkoutCompletions.Count == 1 &&
            !(await workflow.FoodHistoryAsync(client, today, default)).WorkoutCompletions.Any(x => x.Label == "Prior month session"),
            "calendar month boundaries follow activity date even when entered later");
        exercise.Id = null; exercise.Day = today.AddDays(1);
        check(!await workflow.SaveWorkoutHistoryAsync(client, exercise, default), "calendar rejects future workout date at service boundary");
        exercise.Day = today; exercise.Sets = 0;
        check(!await workflow.SaveWorkoutHistoryAsync(client, exercise, default), "calendar rejects invalid exercise metrics");
        exercise.Sets = 3; exercise.WeightKg = null;
        check(!await workflow.SaveWorkoutHistoryAsync(client, exercise, default), "calendar requires weight for weighted exercises");
        exercise.WeightNote = "bodyweight";
        check(await workflow.SaveWorkoutHistoryAsync(client, exercise, default), "calendar permits explicitly bodyweight performance");
        meal.Day = today.AddDays(1);
        check(!await workflow.SaveFoodHistoryAsync(client, meal, default), "calendar rejects future meal date at service boundary");
        check(await workflow.RemoveWorkoutHistoryAsync(client, workout.Id, default) &&
            await workflow.RemoveFoodHistoryAsync(client, entry.Id, default), "calendar removes only owned food and exercise records");
        check(ClientLocalDate.From(new DateTimeOffset(2026, 12, 20, 21, 30, 0, TimeSpan.Zero)) == new DateOnly(2026, 12, 21),
            "client day crosses midnight in Amman before UTC midnight");
    }

    public static async Task RunAsync(LiftDbContext db, Func<string, Task<Guid>> client, Action<bool, string> check, Func<LiftDbContext> open)
    {
        var clock = TimeProvider.System;
        var fake = new GenerationModel();
        var schema = new PlanWorkflowSchema(null!);
        var access = new PlanWorkflowAccess(db, clock);
        var flow = new PlanWorkflowService(db, new PlanWorkflowGate(db, access, clock), clock);
        var generator = new PlanGenerationService(db, fake, schema, access, new PlanRequestService(db, access, clock), flow,
            clock, NullLogger<PlanGenerationService>.Instance, new ClientKnowledge(Path.GetFullPath("LIFT/App_Data/Knowledge")));
        db.AiModels.AddRange(new AiModel { DisplayName = "Synthetic workout", ModelKey = "phase3-workout", Purpose = "workout_plan", Provider = "ollama", IsActive = true },
            new AiModel { DisplayName = "Synthetic nutrition", ModelKey = "phase3-nutrition", Purpose = "nutrition_plan", Provider = "ollama", IsActive = true });
        await db.SaveChangesAsync();
        ClientAiWorkflowState State(string domain) => new() { Intent = "plan", PlanType = domain, Period = "daily", Sex = "male", AdultHealthy = true };
        ClientAiConfirmForm Form(ClientAiWorkflowState state) => new() { DraftId = state.DraftId!.Value, ConfirmProfile = true };
        var coachClient = await client("ai_coach"); var state = State("workout");
        var preview = await generator.PrepareAsync(coachClient, state, "A daily workout please", default);
        check(state.DraftId is not null && state.PlanPreparation is not null && preview.Contains("Confirm data"), "phase3 prepares data confirmation");
        check(fake.Calls == 0 && !await db.PlanRequests.AnyAsync(x => x.ClientId == coachClient), "phase3 performs no generation/request before confirmation");
        var form = Form(state); form.ConfirmProfile = false;
        check(!(await generator.ConfirmAsync(coachClient, form, state, default)).Success && fake.Calls == 0, "phase3 requires explicit profile checkbox");
        form.ConfirmProfile = true;
        check((await generator.ConfirmAsync(coachClient, form, state, default)).Success, "phase3 coach draft generation succeeds");
        var request = await db.PlanRequests.SingleAsync(x => x.ClientId == coachClient);
        var component = await db.PlanRequestComponents.SingleAsync(x => x.RequestId == request.Id);
        var draft = await db.PlanVersions.SingleAsync(x => x.Id == component.PlanVersionId);
        check(request.Status == "pending_review" && component.ValidatedAt is not null && component.ApprovalId is null, "phase3 validated component awaits professional review");
        check(draft.Status == "pending_review" && draft.PublishedAt is null && !await db.PlanActivations.AnyAsync(x => x.ClientId == coachClient), "phase3 draft is never published or activated");
        var notices = await db.Notifications.Where(x => x.TargetUrl != null && x.TargetUrl.Contains(coachClient.ToString())).ToListAsync();
        check(notices.Count == 1 && notices[0].TargetUrl!.EndsWith("#ai-plan-" + draft.Id), "phase3 specialist notification opens exact plan");
        var reviewer = await db.Users.SingleAsync(x => x.Id == notices[0].UserId);
        check(reviewer.Role == "coach", "phase3 workout notification goes to coach");
        var calls = fake.Calls;
        check((await generator.ConfirmAsync(coachClient, form, state, default)).Success && fake.Calls == calls, "phase3 retry cannot call model twice");
        check(await db.Notifications.CountAsync(x => x.TargetUrl != null && x.TargetUrl.Contains(coachClient.ToString())) == 1, "phase3 retry cannot duplicate specialist notification");
        check(await PlanWorkflowSchema.IsManagedPlanAsync(db, draft.Id), "phase3 generated plan is protected from legacy publication");
        check(!(await new CoachService(db).ReviewAiPlanAsync(reviewer.Id, new CoachAiReviewForm { PlanId = draft.Id, Decision = "approve" })), "phase3 legacy coach approval cannot publish new workflow draft");
        using (var snapshot = JsonDocument.Parse((await db.PlanProfileConfirmations.SingleAsync(x => x.Id == request.ProfileConfirmationId)).SnapshotJson))
            check(snapshot.RootElement.GetProperty("GenerationInputs").GetProperty("Period").GetString() == "daily", "phase3 confirmed generation inputs persist in immutable snapshot");

        var nutritionClient = await client("ai_nutritionist"); var nutritionState = State("nutrition");
        await generator.PrepareAsync(nutritionClient, nutritionState, "خطة غذائية يومية", default);
        check((await generator.ConfirmAsync(nutritionClient, Form(nutritionState), nutritionState, default)).Success, "phase3 nutrition-only generation succeeds");
        var foodRequest = await db.PlanRequests.SingleAsync(x => x.ClientId == nutritionClient);
        var foodComponent = await db.PlanRequestComponents.SingleAsync(x => x.RequestId == foodRequest.Id);
        var foodPlan = await db.PlanVersions.SingleAsync(x => x.Id == foodComponent.PlanVersionId);
        var targets = nutritionState.PlanPreparation!.Targets!;
        check(foodPlan.Calories == targets.Calories && foodPlan.ProteinGrams == targets.Protein, "phase3 nutrition uses confirmed server targets");
        check(await db.NutritionPlanMeals.CountAsync(x => x.PlanVersionId == foodPlan.Id) == 3, "phase3 validated daily meals are saved");
        var nutritionNotice = await db.Notifications.SingleAsync(x => x.TargetUrl != null && x.TargetUrl.Contains(nutritionClient.ToString()));
        check((await db.Users.SingleAsync(x => x.Id == nutritionNotice.UserId)).Role == "nutritionist", "phase3 nutrition notification goes to nutritionist");
        var weeklyClient = await client("ai_nutritionist"); var weeklyState = State("nutrition"); weeklyState.Period = "weekly";
        await generator.PrepareAsync(weeklyClient, weeklyState, "Weekly meals", default);
        var callsBeforeWeek = fake.Calls;
        check((await generator.ConfirmAsync(weeklyClient, Form(weeklyState), weeklyState, default)).Success && fake.Calls - callsBeforeWeek == 7,
            "weekly nutrition uses seven bounded daily generations");
        var weeklyPlan = await db.PlanVersions.SingleAsync(x => x.ClientId == weeklyClient);
        var weeklyMeals = await db.NutritionPlanMeals.Where(x => x.PlanVersionId == weeklyPlan.Id).ToListAsync();
        check(weeklyMeals.Count == 21 && Enumerable.Range(1, 7).All(day => weeklyMeals.Count(x => x.MealName.StartsWith($"Day {day} · ")) == 3),
            "daily batches remap to exactly three meals on every weekly day");
        var failedWeek = await client("ai_nutritionist"); var failedWeeklyState = State("nutrition"); failedWeeklyState.Period = "weekly";
        await generator.PrepareAsync(failedWeek, failedWeeklyState, "Weekly meals", default);
        fake.FailFromCall = fake.Calls + 3;
        check(!(await generator.ConfirmAsync(failedWeek, Form(failedWeeklyState), failedWeeklyState, default)).Success,
            "failure in a later daily batch fails the complete weekly request");
        fake.FailFromCall = null;
        check(!await db.PlanVersions.AnyAsync(x => x.ClientId == failedWeek) &&
            !await db.Notifications.AnyAsync(x => x.TargetUrl != null && x.TargetUrl.Contains(failedWeek.ToString())),
            "partial weekly batches leave no persisted plans or review notifications");
        check(!(await new NutritionistService(db).ReviewAiPlanAsync(nutritionNotice.UserId,
            new NutritionAiReviewForm { PlanId = foodPlan.Id, Decision = "approve" })), "phase3 legacy nutrition approval cannot publish new draft");

        var premium = await client("premium"); var premiumState = State("workout");
        await generator.PrepareAsync(premium, premiumState, "Daily plan", default);
        check((await generator.ConfirmAsync(premium, Form(premiumState), premiumState, default)).Success, "phase3 premium generates both required domains");
        var premiumRequest = await db.PlanRequests.SingleAsync(x => x.ClientId == premium);
        check(await db.PlanRequestComponents.CountAsync(x => x.RequestId == premiumRequest.Id) == 2 && premiumRequest.Status == "pending_review", "phase3 premium has one request and two validated components");
        check(await db.Notifications.CountAsync(x => x.TargetUrl != null && x.TargetUrl.Contains(premium.ToString())) == 2, "phase3 premium notifies both assigned specialists");

        var failed = await client("premium"); var failedState = State("workout");
        await generator.PrepareAsync(failed, failedState, "Daily plan", default);
        fake.FailNutrition = true;
        check(!(await generator.ConfirmAsync(failed, Form(failedState), failedState, default)).Success, "phase3 invalid nutrition fails premium request");
        fake.FailNutrition = false;
        check((await db.PlanRequests.SingleAsync(x => x.ClientId == failed)).Status == "generation_failed", "phase3 failed request is observable");
        check(!await db.PlanVersions.AnyAsync(x => x.ClientId == failed) &&
            !await db.Notifications.AnyAsync(x => x.TargetUrl != null && x.TargetUrl.Contains(failed.ToString())), "phase3 partial generation leaves no plan or notification");
        check(await db.AiPlanGenerations.CountAsync(x => x.ClientId == failed && x.Status == "failed") == 2, "phase3 failed runs are retained for both domains");
        calls = fake.Calls;
        check(!(await generator.ConfirmAsync(failed, Form(failedState), failedState, default)).Success && fake.Calls == calls, "phase3 failed request is not silently rerun");

        var changed = await client("ai_coach"); var changedState = State("workout");
        await generator.PrepareAsync(changed, changedState, "Daily plan", default);
        var profile = await db.ClientProfiles.SingleAsync(x => x.UserId == changed); profile.HeightCm++; await db.SaveChangesAsync();
        calls = fake.Calls;
        check(!(await generator.ConfirmAsync(changed, Form(changedState), changedState, default)).Success && fake.Calls == calls &&
            !await db.PlanRequests.AnyAsync(x => x.ClientId == changed), "phase3 stale profile confirmation cannot start generation");
        var free = await client("free"); var freeState = State("workout");
        await generator.PrepareAsync(free, freeState, "Daily plan", default);
        check(freeState.DraftId is null && fake.Calls == calls, "phase3 free package remains excluded");

        var unknown = await client("ai_nutritionist"); var unknownState = State("nutrition"); unknownState.Sex = null; unknownState.AdultHealthy = null;
        await generator.PrepareAsync(unknown, unknownState, "Daily food plan", default);
        check(unknownState.DraftId is null && fake.Calls == calls, "phase3 missing calculation confirmations cannot be inferred");

        var raceClient = await client("ai_coach"); var raceState = State("workout");
        await generator.PrepareAsync(raceClient, raceState, "Daily plan", default);
        fake.Block = true;
        var pending = generator.ConfirmAsync(raceClient, Form(raceState), raceState, default);
        await fake.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await using (var other = open())
        {
            var otherAccess = new PlanWorkflowAccess(other, clock);
            var peer = new PlanGenerationService(other, fake, schema, otherAccess, new PlanRequestService(other, otherAccess, clock),
                new PlanWorkflowService(other, new PlanWorkflowGate(other, otherAccess), clock), clock, NullLogger<PlanGenerationService>.Instance, new ClientKnowledge(Path.GetFullPath("LIFT/App_Data/Knowledge")));
            calls = fake.Calls;
            check((await peer.ConfirmAsync(raceClient, Form(raceState), raceState, default)).Success && fake.Calls == calls,
                "phase3 simultaneous confirmation sees existing claim without another model call");
        }
        fake.Release.TrySetResult(); check((await pending).Success, "phase3 first claimant completes after duplicate confirmation");
        check(await db.PlanVersions.CountAsync(x => x.ClientId == raceClient) == 1 &&
            await db.Notifications.CountAsync(x => x.TargetUrl != null && x.TargetUrl.Contains(raceClient.ToString())) == 1,
            "phase3 concurrent confirmations persist one plan and notification");

        var cancelledClient = await client("ai_coach"); var cancelledState = State("workout");
        await generator.PrepareAsync(cancelledClient, cancelledState, "Daily plan", default);
        fake.ResetBlock();
        var cancelledGeneration = generator.ConfirmAsync(cancelledClient, Form(cancelledState), cancelledState, default);
        await fake.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await using (var other = open())
        {
            var cancelling = await other.PlanRequests.SingleAsync(x => x.ClientId == cancelledClient);
            var cancellingFlow = new PlanWorkflowService(other, new PlanWorkflowGate(other, new PlanWorkflowAccess(other, clock)), clock);
            check((await cancellingFlow.CancelAsync(cancelledClient, cancelling.Id, cancelling.Version)).Success, "phase3 generation can be cancelled while model is running");
        }
        fake.Release.TrySetResult();
        check(!(await cancelledGeneration).Success, "phase3 late model result cannot revive cancelled request");
        check(!await db.PlanVersions.AnyAsync(x => x.ClientId == cancelledClient) &&
            !await db.Notifications.AnyAsync(x => x.TargetUrl != null && x.TargetUrl.Contains(cancelledClient.ToString())),
            "phase3 cancellation leaves no late draft or notification");
        fake.Block = false;

        var chatClient = await client("ai_coach");
        var chatFlow = new ClientAiWorkflow(db, fake, new ClientAiWorkflowSchema(new TestEnvironment()), clock,
            NullLogger<ClientAiWorkflow>.Instance, generator);
        var chatProfile = await db.ClientProfiles.AsNoTracking().SingleAsync(x => x.UserId == chatClient);
        var chatModel = await db.AiModels.FirstAsync(x => x.ModelKey == "phase3-workout");
        var route = new ClientAiRoute { Intent = "plan", PlanType = "workout", Period = "daily", Sex = "", HealthyAdult = "",
            MealText = "", Portion = "", InScope = true, NeedsWeb = false, NeedsLocation = false, SearchQuery = "", Context = "workout" };
        calls = fake.Calls;
        await chatFlow.HandleAsync(chatClient, chatProfile, chatModel, "Create a daily workout plan", default,
            decision: route, currentState: new ClientAiWorkflowState());
        var savedState = await chatFlow.GetAsync(chatClient, default);
        check(savedState.PlanPreparation is not null && savedState.DraftId is not null && calls == fake.Calls,
            "phase3 chat entry persists confirmation without calling generation model");
        check((await chatFlow.ConfirmAsync(chatClient, Form(savedState), default)).Success,
            "phase3 chat confirmation reaches generation service");
        check((await chatFlow.GetAsync(chatClient, default)).DraftId is null &&
            (await db.PlanRequests.SingleAsync(x => x.ClientId == chatClient)).Status == "pending_review",
            "phase3 chat clears confirmation and exposes persisted request status");
        ClientAiRoute General() => new() { Intent = "general", PlanType = "", Period = "", Sex = "", HealthyAdult = "",
            MealText = "", Portion = "", InScope = true, NeedsWeb = false, NeedsLocation = false, SearchQuery = "", Context = "none" };
        foreach (var text in new[] { "كيف الغي الطلب", "بدي ألغي طلب الخطة", "How do I cancel my plan request?" })
        {
            var reply = await chatFlow.HandleAsync(chatClient, chatProfile, chatModel, text, default, decision: General(), currentState: new ClientAiWorkflowState());
            check(reply is not null && (reply.Contains("ما انلغى") || reply.Contains("still open")) &&
                (await db.PlanRequests.AsNoTracking().SingleAsync(x => x.ClientId == chatClient)).Status == "pending_review", "chat never claims an open request was cancelled: " + text);
        }
        var languageClient = await client("premium");
        foreach (var (text, isArabic) in new[] { ("اعمل خطة تغذية وتمارين حسب ملفي", true), ("Create a nutrition and workout plan from my profile", false) })
            foreach (var known in new[] { false, true })
            {
                // The earlier note is in the other language: only the latest message may decide.
                var languageState = new ClientAiWorkflowState { Intent = "plan", PlanType = "workout", Period = "weekly", PlanRequestNotes = isArabic ? "Earlier English request text" : "طلب سابق بالعربي",
                    Sex = known ? "male" : null, AdultHealthy = known ? true : null };
                var reply = await generator.PrepareAsync(languageClient, languageState, text, default, isArabic);
                check(isArabic ? !System.Text.RegularExpressions.Regex.IsMatch(reply.Replace("Mifflin-St Jeor", ""), "[A-Za-z]{3,}") : !System.Text.RegularExpressions.Regex.IsMatch(reply, "[\u0600-\u06ff]"),
                    $"plan reply uses one language (arabic: {isArabic}, confirmation: {known})");
            }
        // Wrong data reported while a confirmation is open must stop it, whatever intent the model guessed.
        var fixClient = await client("premium");
        var fixProfile = await db.ClientProfiles.AsNoTracking().SingleAsync(x => x.UserId == fixClient);
        ClientAiRoute Guess(string intent) => new() { Intent = intent, PlanType = "", Period = "", Sex = "", HealthyAdult = "",
            MealText = "", Portion = "", InScope = intent != "general", NeedsWeb = false, NeedsLocation = false, SearchQuery = "", Context = "none" };
        async Task<ClientAiWorkflowState> Pending()
        {
            await chatFlow.HandleAsync(fixClient, fixProfile, chatModel, "اعمل خطة تمارين حسب ملفي", default, decision: Guess("plan"),
                currentState: new ClientAiWorkflowState { Sex = "male", AdultHealthy = true });
            return await chatFlow.GetAsync(fixClient, default);
        }
        foreach (var text in new[] { "بياناتي غلط", "المعلومات مش صحيحة", "وزني غلط", "في غلط بالمعلومات", "وزني 75 مش 80", "بدي أعدل طولي", "هاد غلط", "غلط",
            "هدفي تغير", "نسيت أحكي عندي حساسية من البيض", "بياناتي غلط بدي خطة جديدة", "My data is wrong", "The weight is incorrect", "I want to change my goal", "that's wrong information" })
            foreach (var guess in new[] { "general", "plan", "clarify" })
            {
                var old = await Pending();
                var oldDraft = old.DraftId; // the handler edits this state in place
                check(oldDraft is not null, "confirmation is open before the correction");
                var reply = await chatFlow.HandleAsync(fixClient, fixProfile, chatModel, text, default, decision: Guess(guess), currentState: old);
                var after = await chatFlow.GetAsync(fixClient, default);
                check(after.DraftId is null && after.PlanPreparation is null && reply is not null && (reply.Contains("ملفي الشخصي") || reply.Contains("My profile page")),
                    $"wrong data stops the confirmation and points to the profile ({guess}): {text}");
                check(!(await chatFlow.ConfirmAsync(fixClient, new ClientAiConfirmForm { DraftId = oldDraft!.Value, ConfirmProfile = true }, default)).Success &&
                    !await db.PlanRequests.AnyAsync(x => x.ClientId == fixClient), "the stopped confirmation cannot create a plan");
            }
        var resumed = await Pending();
        await chatFlow.HandleAsync(fixClient, fixProfile, chatModel, "بياناتي غلط", default, decision: Guess("general"), currentState: resumed);
        await chatFlow.HandleAsync(fixClient, fixProfile, chatModel, "عدلت بياناتي", default, decision: Guess("general"));
        check((await chatFlow.GetAsync(fixClient, default)).DraftId is not null, "saying the profile was updated prepares a new confirmation");
        var assistant = new ClientAiService(db, fake, null!, NullLogger<ClientAiService>.Instance, chatFlow, null!, null!, null!, null!, new PlanWorkflowSchema(null!), null!);
        AiConversation Thread(string body, int minutes)
        {
            var thread = new AiConversation { Id = Guid.NewGuid(), ClientId = fixClient, Title = "draft scope", CreatedAt = DateTimeOffset.UtcNow.AddMinutes(minutes) };
            db.AiConversations.Add(thread);
            db.AiMessages.Add(new AiMessage { Id = Guid.NewGuid(), ConversationId = thread.Id, Role = "assistant", Body = body, CreatedAt = thread.CreatedAt });
            return thread;
        }
        var preparing = Thread((await chatFlow.GetAsync(fixClient, default)).Preview!, -5); var unrelated = Thread("Hello", -1); await db.SaveChangesAsync();
        check((await assistant.GetAsync(fixClient, default, preparing.Id)).Workflow.DraftId is not null, "the conversation that prepared a plan keeps its confirmation");
        check((await assistant.GetAsync(fixClient, default, newChat: true)) is { Workflow.DraftId: null, Messages.Count: 0 } && (await assistant.GetAsync(fixClient, default, unrelated.Id)).Workflow.DraftId is null, "a new or unrelated conversation starts without it");
        check((await chatFlow.GetAsync(fixClient, default)).DraftId is not null, "opening a new conversation does not discard the confirmation");
        var stale = await chatFlow.GetAsync(fixClient, default);
        await db.ClientProfiles.Where(x => x.UserId == fixClient).ExecuteUpdateAsync(x => x.SetProperty(p => p.ProfileRevision, p => p.ProfileRevision + 1).SetProperty(p => p.StartingWeightKg, p => p.StartingWeightKg + 5));
        db.ChangeTracker.Clear();
        check(!(await chatFlow.ConfirmAsync(fixClient, new ClientAiConfirmForm { DraftId = stale.DraftId!.Value, ConfirmProfile = true }, default)).Success &&
            !await db.PlanRequests.AnyAsync(x => x.ClientId == fixClient), "a confirmation prepared before a profile edit cannot create a plan");
        var openReply = await chatFlow.HandleAsync(chatClient, chatProfile, chatModel, "بياناتي غلط", default, decision: Guess("general"), currentState: new ClientAiWorkflowState());
        check(openReply!.Contains("إلغاء الطلب"), "wrong data with an open request explains cancelling it");
        var planState = new ClientAiWorkflowState { Intent = "plan", PlanType = "workout", DraftId = Guid.NewGuid() };
        foreach (var text in new[] { "بياناتي صح", "ما في غلط بالبيانات", "كم سعرة بالتفاح؟", "تمام", "Everything is correct" })
            check(ClientAiRouting.ApplyRules(text, planState, Guess("clarify")).Intent == "clarify", "ordinary replies do not stop a confirmation as wrong data: " + text);
        foreach (var text in new[] { "كيف تغير وزني؟", "How has my weight changed?", "وزني 75", "التمرين هاد غلط لأيام التدريب؟", "شو الغلط في أكلي" })
            check(ClientAiRouting.ApplyRules(text, new(), General()).Intent == "general", "questions without a confirmation keep their meaning: " + text);
        check(ClientAiRouting.ApplyRules("أنا حامل وبياناتي غلط", planState, Guess("general")) is { } medical && medical.Intent is "refer" , "medical referral still outranks data corrections");

        // Plan facts come from the profile; the chat asks only for what it leaves open.
        var factsClient = await client("ai_nutritionist");
        var account = new ClientAccountService(db, new ClientAiWorkflowSchema(new TestEnvironment()), new Microsoft.AspNetCore.Identity.PasswordHasher<LiftUser>(), new TestEnvironment(), TimeProvider.System, NullLogger<ClientAccountService>.Instance);
        async Task<(string Reply, ClientAiWorkflowState State)> AskPlan(ClientAiWorkflowState? from = null)
        {
            var person = await db.ClientProfiles.AsNoTracking().SingleAsync(x => x.UserId == factsClient);
            var text = await chatFlow.HandleAsync(factsClient, person, chatModel, "اعمل خطة تغذية حسب ملفي", default, decision: Guess("plan"), currentState: from ?? new ClientAiWorkflowState());
            return (text!, await chatFlow.GetAsync(factsClient, default));
        }
        var asked = await AskPlan();
        check(asked.State.DraftId is null && asked.Reply.Contains("الجنس") && asked.Reply.Contains("حمية") && asked.Reply.Contains("ملفي الشخصي"), "a plan request names every missing profile fact");
        await account.SavePlanDetailsAsync(factsClient, "female", null, default);
        asked = await AskPlan();
        check(asked.State.DraftId is null && !asked.Reply.Contains("الجنس") && asked.Reply.Contains("حمية"), "a saved fact is not asked again");
        await account.SavePlanDetailsAsync(factsClient, "female", "none", default);
        asked = await AskPlan(new ClientAiWorkflowState { Sex = "male" });
        check(asked.State.DraftId is not null && asked.State.PlanPreparation!.Sex == "female" && asked.State.PlanPreparation.AdultHealthy == true && asked.Reply.Contains("أنثى"), "a complete profile goes straight to confirmation and overrides old chat answers");
        await account.SavePlanDetailsAsync(factsClient, "male", "none", default);
        check(!(await chatFlow.ConfirmAsync(factsClient, new ClientAiConfirmForm { DraftId = asked.State.DraftId!.Value, ConfirmProfile = true }, default)).Success &&
            !await db.PlanRequests.AnyAsync(x => x.ClientId == factsClient), "changing a profile fact after the preview stops the old confirmation");
        foreach (var status in new[] { "has", "unsure" })
        {
            await account.SavePlanDetailsAsync(factsClient, "male", status, default);
            asked = await AskPlan(new ClientAiWorkflowState { AdultHealthy = true });
            check(asked.State.DraftId is null && asked.Reply.Contains("أخصائي التغذية"), "a special diet answer sends calorie targets to the nutritionist: " + status);
        }
        await account.SavePlanDetailsAsync(factsClient, "male", "none", default);
        var birth = await db.ClientProfiles.AsNoTracking().Where(x => x.UserId == factsClient).Select(x => x.BirthDate).SingleAsync();
        await db.ClientProfiles.Where(x => x.UserId == factsClient).ExecuteUpdateAsync(x => x.SetProperty(p => p.BirthDate, DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-17)));
        asked = await AskPlan();
        check(asked.State.DraftId is null, "a client under 18 never gets an automatic calorie estimate");
        await db.ClientProfiles.Where(x => x.UserId == factsClient).ExecuteUpdateAsync(x => x.SetProperty(p => p.BirthDate, birth));

        var summary = await account.GetAsync(factsClient, default);
        check(summary.CompletePercent is > 0 and < 100 && summary.Missing.Any(x => x.Label == "Phone" && x.Step == 0) && summary.Missing.All(x => x.Label is not ("Sex" or "Special diet")), "the profile lists what is still missing");
        var hasher = new Microsoft.AspNetCore.Identity.PasswordHasher<LiftUser>();
        await db.Users.Where(x => x.Id == factsClient).ExecuteUpdateAsync(x => x.SetProperty(p => p.PasswordHash, hasher.HashPassword(new LiftUser(), "Old-test-pass1")));
        var version = await db.Users.AsNoTracking().Where(x => x.Id == factsClient).Select(x => x.AuthVersion).SingleAsync();
        ClientPasswordForm Passwords(string current, string next) => new() { CurrentPassword = current, NewPassword = next, ConfirmPassword = next };
        check((await account.ChangePasswordAsync(factsClient, Passwords("wrong", "New-test-pass1"), default)).Error is not null &&
            (await account.ChangePasswordAsync(factsClient, Passwords("Old-test-pass1", "Old-test-pass1"), default)).Error is not null, "a wrong or unchanged password is refused");
        var passwordResult = await account.ChangePasswordAsync(factsClient, Passwords("Old-test-pass1", "New-test-pass1"), default);
        var stored = await db.Users.AsNoTracking().SingleAsync(x => x.Id == factsClient);
        check(passwordResult.Error is null && passwordResult.AuthVersion == version + 1 && stored.AuthVersion == version + 1 &&
            hasher.VerifyHashedPassword(stored, stored.PasswordHash, "New-test-pass1") != Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed, "a new password is stored hashed and signs out other devices");
        await db.Users.Where(x => x.Id == factsClient).ExecuteUpdateAsync(x => x.SetProperty(p => p.PasswordHash, ""));
        check((await account.ChangePasswordAsync(factsClient, Passwords("", "New-test-pass1"), default)).Error!.Contains("Google"), "a Google account is sent to the reset email");
        var root = Path.Combine(Path.GetTempPath(), "lift-photo-checks-" + Guid.NewGuid().ToString("N"));
        try
        {
            var photos = new ClientAccountService(db, new ClientAiWorkflowSchema(new TestEnvironment()), hasher, new TestEnvironment { ContentRootPath = root }, TimeProvider.System, NullLogger<ClientAccountService>.Instance);
            Microsoft.AspNetCore.Http.FormFile Upload(byte[] bytes, string name) => new(new MemoryStream(bytes), 0, bytes.Length, "photo", name);
            var jpeg = new byte[64]; jpeg[0] = 0xff; jpeg[1] = 0xd8; jpeg[2] = 0xff;
            check(await photos.SavePhotoAsync(factsClient, Upload(System.Text.Encoding.UTF8.GetBytes("<script>alert(1)</script>"), "photo.jpg"), default) is not null &&
                await photos.SavePhotoAsync(factsClient, Upload(new byte[ClientAccountService.MaxPhotoBytes + 1], "big.jpg"), default) is not null && photos.FindPhoto(factsClient) is null, "files that are not photos, or are too large, are refused");
            check(await photos.SavePhotoAsync(factsClient, Upload(jpeg, "../../evil.html"), default) is null && await photos.SavePhotoAsync(factsClient, Upload(jpeg, "second.png"), default) is null &&
                Directory.GetFiles(root, "*", SearchOption.AllDirectories) is [var only] && only.EndsWith(".jpg") && photos.FindPhoto(factsClient)!.Value.ContentType == "image/jpeg", "a new photo replaces the old one and ignores the uploaded name");
            check(await photos.IsAssignedAsync(nutritionNotice.UserId, "nutritionist", factsClient, default) && !await photos.IsAssignedAsync(nutritionNotice.UserId, "coach", factsClient, default) &&
                !await photos.IsAssignedAsync(Guid.NewGuid(), "nutritionist", factsClient, default), "only the assigned specialist can open a client photo");
            var specialist = nutritionNotice.UserId;
            check(await photos.SavePhotoAsync(specialist, Upload(jpeg, "me.jpg"), default, "nutritionist") is null && (await new NutritionistWorkspaceService(db).GetProfileAsync(specialist)).PhotoUrl!.StartsWith("/Nutritionist/Photo?v="), "a nutritionist can add an own photo");
            check(await photos.FindSpecialistPhotoAsync(specialist, default) is not null && await photos.FindSpecialistPhotoAsync(factsClient, default) is null, "clients can open specialist photos but never another client's photo");
            check((await new ClientInteractionService(db, null!).GetMessagesAsync(factsClient, null)).Assigned.Single(x => x.SpecialistId == specialist).PhotoUrl!.StartsWith("/Client/SpecialistPhoto/" + specialist), "the client sees the specialist's photo address");
            var refused = false; try { await photos.SavePhotoAsync(specialist, Upload(jpeg, "me.jpg"), default, "coach"); } catch (InvalidOperationException) { refused = true; }
            check(refused, "an account can only be changed under its own role");
            await db.Users.Where(x => x.Id == specialist).ExecuteUpdateAsync(x => x.SetProperty(p => p.PasswordHash, hasher.HashPassword(new LiftUser(), "Old-test-pass1")));
            check((await photos.ChangePasswordAsync(specialist, Passwords("wrong", "New-test-pass1"), default, "nutritionist")).Error is not null && (await photos.ChangePasswordAsync(specialist, Passwords("Old-test-pass1", "New-test-pass1"), default, "nutritionist")).Error is null, "a specialist changes the password with the current one");
            db.ChangeTracker.Clear(); await photos.RemovePhotoAsync(specialist, default, "nutritionist");
            check(photos.FindPhoto(specialist) is null && photos.FindPhoto(factsClient) is not null, "removing one photo leaves the others");
            var directory = new AdminService(db, NullLogger<AdminService>.Instance, new TestEnvironment());
            await db.Users.Where(x => x.Id == factsClient).ExecuteUpdateAsync(x => x.SetProperty(p => p.Status, "suspended"));
            var suspended = await directory.GetDashboardAsync(null, 1, 1, 1, default, "suspended");
            check(suspended.Clients.Any(x => x.Id == factsClient) && suspended.Clients.All(x => x.Status == "suspended") && (await directory.GetDashboardAsync(null, 1, 1, 1, default, "active")).Clients.All(x => x.Status == "active"), "the admin status filter covers every page of clients");
            check((await directory.GetDashboardAsync(null, 1, 1, 1, default, role: "nutritionist")).Active is { Count: > 0 } found && found.All(x => x.Role == "nutritionist"), "the admin role filter returns only that role");
            await db.Users.Where(x => x.Id == factsClient).ExecuteUpdateAsync(x => x.SetProperty(p => p.Status, "active"));
            var adminNotices = new AdminNotificationService(db, TimeProvider.System);
            var noticeAdmin = new LiftUser { Id = Guid.NewGuid(), FullName = "Notice Admin", Email = Guid.NewGuid().ToString("N") + "@notice.test", PasswordHash = "x", Role = "admin", Status = "active", CreatedAt = DateTimeOffset.UtcNow };
            var applicant = new LiftUser { Id = Guid.NewGuid(), FullName = "Old Applicant", Email = Guid.NewGuid().ToString("N") + "@notice.test", PasswordHash = "x", Role = "coach", Status = "pending", CreatedAt = DateTimeOffset.UtcNow.AddDays(-90) };
            db.Users.AddRange(noticeAdmin, applicant); await db.SaveChangesAsync();
            var firstNotices = await adminNotices.ListAsync(noticeAdmin.Id, default);
            var application = firstNotices.SingleOrDefault(x => x.Name == "Old Applicant");
            check(application is { Waiting: true, Unread: true, Url: "/Admin/Specialists" } && firstNotices.Any(x => x.Group == "account"), "admin notifications list waiting requests of any age and recent clients");
            check(await adminNotices.ReadAsync(noticeAdmin.Id, application!.Id, default) == "/Admin/Specialists" && await adminNotices.ReadAsync(noticeAdmin.Id, application.Id, default) == "/Admin/Specialists" &&
                !(await adminNotices.ListAsync(noticeAdmin.Id, default)).Single(x => x.Id == application.Id).Unread && await db.Notifications.CountAsync(x => x.UserId == noticeAdmin.Id) == 1, "opening a notification marks it read once");
            check((await adminNotices.ListAsync(Guid.NewGuid(), default)).All(x => x.Unread) && await adminNotices.ReadAsync(noticeAdmin.Id, Guid.NewGuid(), default) is null, "read state belongs to one admin and unknown notifications are refused");
            await adminNotices.ReadAsync(noticeAdmin.Id, null, default);
            check((await adminNotices.PageAsync(noticeAdmin.Id, "unread", 1, default)) is { Unread: 0, Items.Count: 0 }, "all notifications can be marked as read");
            db.ChangeTracker.Clear(); await db.Users.Where(x => x.Id == applicant.Id).ExecuteUpdateAsync(x => x.SetProperty(p => p.Status, "rejected"));
            await photos.RemovePhotoAsync(factsClient, default);
            check(photos.FindPhoto(factsClient) is null && await db.Users.AsNoTracking().Where(x => x.Id == factsClient).Select(x => x.PhotoUrl).SingleAsync() is null, "removing a photo deletes the file");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        db.ChangeTracker.Clear();

        check(ClientAiRouting.ApplyRules("كيف الغي الاشتراك", new(), General()).Intent == "general" &&
            ClientAiRouting.ApplyRules("الغي الطلب القديم واعمل خطة تغذية جديدة", new(), General()).Intent == "plan", "cancel wording does not capture subscriptions or new plan requests");

        var reviews = new PlanReviewService(db);
        var informationVersion = Convert.ToBase64String(foodComponent.Version);
        check(await reviews.DecideAsync(nutritionNotice.UserId, "nutrition", foodPlan.Id, "request_information", "Please clarify meal timing through Messages", informationVersion), "phase4 request information pauses review");
        check(!await reviews.DecideAsync(nutritionNotice.UserId, "nutrition", foodPlan.Id, "approve", "", informationVersion), "phase4 paused review cannot be approved directly");
        check(await reviews.DecideAsync(nutritionNotice.UserId, "nutrition", foodPlan.Id, "resume_review", "Client clarified timing in Messages; no profile changes", informationVersion), "phase4 specialist resumes after documented client reply");
        var reviewVersion = Convert.ToBase64String(component.Version);
        check(!await reviews.DecideAsync(nutritionNotice.UserId, "workout", draft.Id, "approve", "", reviewVersion), "phase4 wrong specialist cannot approve workout");
        check(!await reviews.DecideAsync(reviewer.Id, "workout", draft.Id, "reject", "", reviewVersion), "phase4 nonapproval requires reason");
        check(!await reviews.DecideAsync(reviewer.Id, "workout", draft.Id, "approve", "", "AQ=="), "phase4 stale review version rejected");
        check(await reviews.DecideAsync(reviewer.Id, "workout", draft.Id, "approve", "", reviewVersion), "phase4 exact coach review saved");
        check((await db.PlanRequests.SingleAsync(x => x.Id == request.Id)).Status == "ready_for_acceptance" && draft.PublishedAt is null &&
            !await db.PlanActivations.AnyAsync(x => x.ClientId == coachClient), "phase4 approval creates readiness without publication or activation");
        check(!await reviews.DecideAsync(reviewer.Id, "workout", draft.Id, "approve", "", reviewVersion), "phase4 duplicate approval cannot append another decision");
        var premiumComponents = await db.PlanRequestComponents.Where(x => x.RequestId == premiumRequest.Id).ToListAsync();
        var pc = premiumComponents.Single(x => x.Domain == "workout");
        check(await reviews.DecideAsync(reviewer.Id, "workout", pc.PlanVersionId, "approve", "", Convert.ToBase64String(pc.Version)) &&
            premiumRequest.Status == "pending_review", "phase4 premium first approval remains pending");
        pc = premiumComponents.Single(x => x.Domain == "nutrition");
        check(await reviews.DecideAsync(nutritionNotice.UserId, "nutrition", pc.PlanVersionId, "approve", "", Convert.ToBase64String(pc.Version)) &&
            (await db.PlanRequests.AsNoTracking().SingleAsync(x => x.Id == premiumRequest.Id)).Status == "ready_for_acceptance", "phase4 premium ready only after both reviews");
        var chatRequest = await db.PlanRequests.SingleAsync(x => x.ClientId == chatClient);
        var chatComponent = await db.PlanRequestComponents.SingleAsync(x => x.RequestId == chatRequest.Id);
        check(await reviews.DecideAsync(reviewer.Id, "workout", chatComponent.PlanVersionId, "request_changes", "Use a shorter session", Convert.ToBase64String(chatComponent.Version)),
            "phase4 specialist can request documented changes");
        var oldPlanId = chatComponent.PlanVersionId;
        check(await new CoachService(db).SavePlanAsync(reviewer.Id, new WorkoutPlanForm { ClientId = chatClient, Publish = true,
            Title = "Shorter walk", ExercisesText = "1 | Walk | 1 | easy | 5 | Comfortable pace" }), "phase4 manual edit creates a new version for review");
        check(chatComponent.PlanVersionId != oldPlanId && chatComponent.ApprovalId is null && chatRequest.Status == "pending_review" &&
            !await db.PlanVersions.AnyAsync(x => x.ClientId == chatClient && x.PublishedAt != null), "phase4 manual replacement preserves old version without publishing");

        var acceptance = new ClientPlanAcceptance(db, new PlanWorkflowGate(db, access));
        check(await acceptance.PreviewAsync(nutritionClient, request.Id, default) is null, "phase5 preview hides another client's plan");
        var previewModel = await acceptance.PreviewAsync(coachClient, request.Id, default);
        check(previewModel is not null && previewModel.Exercises.Count > 0 && previewModel.Reviews.Count == 1, "phase5 approved preview includes items and approval record");
        request = await db.PlanRequests.SingleAsync(x => x.Id == request.Id);
        check((await flow.AcceptAsync(coachClient, request.Id, request.Version)).Success, "phase5 client accepts previewed request");
        check((await new ClientService(db, TimeProvider.System).GetPlansAsync(coachClient)).WorkoutItems.Count > 0, "phase5 client page reads accepted items");
        var activationNoticeCount = await db.Notifications.CountAsync(x => x.Type == "plan_activated" && x.UserId == coachClient);
        await flow.AcceptAsync(coachClient, request.Id, request.Version);
        check(await db.Notifications.CountAsync(x => x.Type == "plan_activated" && x.UserId == coachClient) == activationNoticeCount, "phase5 repeated acceptance cannot duplicate notification");
        var premiumReady = await db.PlanRequests.SingleAsync(x => x.Id == premiumRequest.Id);
        check((await flow.AcceptAsync(premium, premiumReady.Id, premiumReady.Version)).Success, "phase5 premium bundle activation succeeds");
        check((await acceptance.ChangeAsync(premium, premiumReady.Id, premiumReady.Version, "nutrition", "Change meal preferences", default)).Success,
            "phase5 active bundle accepts scoped change request");
        check((await new CurrentPlanReader(db).GetAsync(premium)).Count == 2, "phase5 pending change preserves active bundle");
        var replacementState = State("nutrition"); await generator.PrepareAsync(premium, replacementState, "Daily nutrition change", default);
        check(replacementState.PlanPreparation?.ReusedPlanVersionId is not null, "phase5 unchanged workout approval selected for reuse");
        check((await generator.ConfirmAsync(premium, Form(replacementState), replacementState, default)).Success, "phase5 replacement generates from renewed profile confirmation");
        var replacement = await db.PlanRequests.OrderByDescending(x => x.CreatedAt).FirstAsync(x => x.ClientId == premium);
        check(await db.PlanRequestComponents.CountAsync(x => x.RequestId == replacement.Id) == 2 &&
            await db.PlanRequestComponents.AnyAsync(x => x.RequestId == replacement.Id && x.Domain == "workout" && x.ApprovalId != null), "phase5 replacement reuses exact workout approval without copying content approval");
        var replacementNutrition = await db.PlanRequestComponents.SingleAsync(x => x.RequestId == replacement.Id && x.Domain == "nutrition");
        check(await reviews.DecideAsync(nutritionNotice.UserId, "nutrition", replacementNutrition.PlanVersionId, "approve", "", Convert.ToBase64String(replacementNutrition.Version)), "phase5 changed domain review completes replacement");
        check((await acceptance.ChangeAsync(premium, replacement.Id, replacement.Version, "nutrition", "Different meal timing", default)).Success, "phase5 preview supports requesting changes instead of acceptance");
        check(await acceptance.PreviewAsync(premium, replacement.Id, default) is null && !(await flow.AcceptAsync(premium, replacement.Id, replacement.Version)).Success,
            "phase5 superseded preview cannot be accepted after change request");
        var profileService = new ClientService(db, TimeProvider.System);
        var updatedProfile = (await profileService.GetProfileAsync(coachClient)).Form;
        updatedProfile.FoodHabits = "A nutrition-only preference change";
        var accountService = new ClientAccountService(db, new ClientAiWorkflowSchema(new TestEnvironment()), new Microsoft.AspNetCore.Identity.PasswordHasher<LiftUser>(), new TestEnvironment(), TimeProvider.System, NullLogger<ClientAccountService>.Instance);
        var beforeInfo = await db.ClientProfiles.AsNoTracking().SingleAsync(x => x.UserId == coachClient);
        var requestsBefore = await db.PlanRequests.AsNoTracking().Where(x => x.ClientId == coachClient).OrderBy(x => x.Id).Select(x => x.Status).ToListAsync();
        await accountService.SavePersonalInfoAsync(coachClient, new() { FullName = "  Updated Name ", Phone = " +962 79 000 0000 " }, default);
        var infoUser = await db.Users.AsNoTracking().SingleAsync(x => x.Id == coachClient);
        var afterInfo = await db.ClientProfiles.AsNoTracking().SingleAsync(x => x.UserId == coachClient);
        check(infoUser.FullName == "Updated Name" && infoUser.Phone == "+962 79 000 0000", "personal information saves trimmed name and phone");
        check(afterInfo.ProfileRevision == beforeInfo.ProfileRevision && afterInfo.Goal == beforeInfo.Goal &&
            requestsBefore.SequenceEqual(await db.PlanRequests.AsNoTracking().Where(x => x.ClientId == coachClient).OrderBy(x => x.Id).Select(x => x.Status).ToListAsync()), "personal information leaves the profile and plan requests unchanged");
        foreach (var bad in new ClientPersonalInfoForm[] { new() { FullName = "" }, new() { FullName = "Name", Phone = "<b>call me</b>" } })
        {
            var refused = false;
            try { await accountService.SavePersonalInfoAsync(coachClient, bad, default); } catch (System.ComponentModel.DataAnnotations.ValidationException) { refused = true; }
            check(refused, "invalid personal information is refused");
        }
        await profileService.SaveProfileAsync(coachClient, updatedProfile);
        check((await new CurrentPlanReader(db).GetAsync(coachClient)).Count == 1, "phase5 unrelated nutrition change preserves managed workout");
        updatedProfile.HeightCm++;
        await profileService.SaveProfileAsync(coachClient, updatedProfile);
        check((await new CurrentPlanReader(db).GetAsync(coachClient)).Count == 0 &&
            (await db.PlanRequests.AsNoTracking().SingleAsync(x => x.Id == request.Id)).Status == "needs_review", "phase5 relevant profile change suspends affected recommendations");
        check((await db.PlanVersions.AsNoTracking().SingleAsync(x => x.Id == draft.Id)).PublishedAt is not null,
            "phase5 profile invalidation preserves historical publication timestamp");
    }

    internal sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "WorkflowChecks";
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = Path.GetFullPath("LIFT");
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class GenerationModel : IOllamaClient
    {
        public int Calls { get; private set; }
        public bool FailNutrition { get; set; }
        public int? FailFromCall { get; set; }
        public bool Block { get; set; }
        public TaskCompletionSource Started { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void ResetBlock()
        {
            Block = true; Started = new(TaskCreationOptions.RunContinuationsAsynchronously); Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        public async Task<string> ChatAsync(string model, IReadOnlyList<OllamaChatMessage> messages, object? format, int maxTokens,
            CancellationToken ct, int contextTokens = 4096)
        {
            Calls++;
            if (Block) { Started.TrySetResult(); await Release.Task.WaitAsync(ct); }
            if (model == "phase3-workout") return SchemaModel.Answer(format);
            if (FailNutrition || Calls >= FailFromCall) return """{"title":"Invalid","notes":"","meals":[]}""";
            return SchemaModel.Answer(format);
        }
    }
}
