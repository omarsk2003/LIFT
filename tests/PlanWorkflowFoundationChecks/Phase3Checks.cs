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
            clock, NullLogger<PlanGenerationService>.Instance);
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
        fake.FailOnCall = fake.Calls + 3;
        check(!(await generator.ConfirmAsync(failedWeek, Form(failedWeeklyState), failedWeeklyState, default)).Success,
            "failure in a later daily batch fails the complete weekly request");
        fake.FailOnCall = null;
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
                new PlanWorkflowService(other, new PlanWorkflowGate(other, otherAccess), clock), clock, NullLogger<PlanGenerationService>.Instance);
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
        await profileService.SaveProfileAsync(coachClient, updatedProfile);
        check((await new CurrentPlanReader(db).GetAsync(coachClient)).Count == 1, "phase5 unrelated nutrition change preserves managed workout");
        updatedProfile.HeightCm++;
        await profileService.SaveProfileAsync(coachClient, updatedProfile);
        check((await new CurrentPlanReader(db).GetAsync(coachClient)).Count == 0 &&
            (await db.PlanRequests.AsNoTracking().SingleAsync(x => x.Id == request.Id)).Status == "needs_review", "phase5 relevant profile change suspends affected recommendations");
        check((await db.PlanVersions.AsNoTracking().SingleAsync(x => x.Id == draft.Id)).PublishedAt is not null,
            "phase5 profile invalidation preserves historical publication timestamp");
    }

    private sealed class TestEnvironment : IWebHostEnvironment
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
        public int? FailOnCall { get; set; }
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
            if (model == "phase3-workout") return """{"title":"Daily walk","notes":"Review required","exercises":[{"day":1,"name":"Walk","sets":1,"reps":"easy","durationMinutes":10,"instructions":"Comfortable pace"}]}""";
            if (FailNutrition || FailOnCall == Calls) return """{"title":"Invalid","notes":"","meals":[]}""";
            using var payload = JsonDocument.Parse(messages.Last().Content);
            var targets = payload.RootElement.GetProperty("Targets").Deserialize<NutritionTargets>()!;
            var days = payload.RootElement.GetProperty("Days").GetInt32();
            return JsonSerializer.Serialize(new { title = "Daily meals", notes = "Estimates for professional review", meals =
                Enumerable.Range(1, days).SelectMany(day => Enumerable.Range(1, 3).Select(meal => new {
                    day, name = "Meal " + meal, description = "Synthetic meal with stated portions", protein = targets.Protein / 3,
                    carbs = targets.Carbs / 3, fat = targets.Fat / 3 })) });
        }
    }
}
