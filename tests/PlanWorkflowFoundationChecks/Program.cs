using System.Text.Json;
using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

var count = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
    count++; Console.WriteLine("PASS " + name);
}

Check(PlanWorkflowPolicy.Domains("free").Length == 0, "free has no new entitlement");
var weeklyInput = new PlanGenerationInputs { Period = "weekly", TrainingDays = [1, 3, 5] };
GeneratedExercise Exercise(int day) => new() { Day = day, Name = "Walk " + day, Sets = 1, Reps = "10", DurationMinutes = 10, Instructions = "Comfortable pace" };
var weeklyDraft = new GeneratedPlanDraft { Domain = "workout", Title = "Weekly routine", Exercises = [Exercise(1), Exercise(3), Exercise(5)] };
Check(PlanGenerationService.Valid(weeklyDraft, weeklyInput), "weekly draft covers the selected training days");
weeklyDraft.Exercises.Add(Exercise(2));
Check(!PlanGenerationService.Valid(weeklyDraft, weeklyInput), "weekly draft cannot prescribe training on a selected rest day");
weeklyDraft.Exercises = [Exercise(1), Exercise(3)];
Check(!PlanGenerationService.Valid(weeklyDraft, weeklyInput), "weekly draft cannot omit a selected training day");
weeklyDraft.Exercises.Add(null!);
Check(!PlanGenerationService.Valid(weeklyDraft, weeklyInput), "weekly validation rejects null exercises without throwing");
weeklyDraft.Exercises = [Exercise(1), Exercise(3), Exercise(5)];
weeklyDraft.Exercises[1].Reps = "E1E0E0E0E0E0E0E0E0E0E0E0E0E0E0E0E0E0E0E0E0E0E0E0E0";
Check(!PlanGenerationService.Valid(weeklyDraft, weeklyInput), "garbled repetitions are rejected");
weeklyDraft.Exercises[1].Reps = "";
Check(!PlanGenerationService.Valid(weeklyDraft, weeklyInput), "missing repetitions are rejected");
weeklyDraft.Exercises[1].Reps = "30 sec";
Check(PlanGenerationService.Valid(weeklyDraft, weeklyInput), "timed holds are stated in seconds");
var reviewMeal = PlanReviewMeal.From(new("Day 2 · فطور", "بيض وخبز\n730 kcal | P 36.5g · C 91.3g · F 24.3g"));
Check(reviewMeal is { Day: "2", Name: "فطور", Details: "بيض وخبز", Macros: "730 kcal | P 36.5g · C 91.3g · F 24.3g" } &&
    PlanReviewMeal.From(new("Lunch", "Rice\nSalad")) is { Day: null, Name: "Lunch", Details: "Rice\nSalad", Macros: null }, "review table splits generated meals and preserves manual meals");
weeklyDraft.Exercises[1].Reps = "10"; weeklyDraft.Exercises[1].Name = weeklyDraft.Exercises[0].Name;
Check(!PlanGenerationService.Valid(weeklyDraft, weeklyInput), "repeated exercises are rejected");
await WeeklyWorkoutChecks.RunAsync(Check);
PlanDisplayChecks.Run(Check);
using (var services = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(
    Microsoft.Extensions.DependencyInjection.MvcServiceCollectionExtensions.AddControllers(
        Microsoft.Extensions.DependencyInjection.LoggingServiceCollectionExtensions.AddLogging(new Microsoft.Extensions.DependencyInjection.ServiceCollection())).Services))
{
    var context = new Microsoft.AspNetCore.Mvc.ActionContext(new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = services },
        new Microsoft.AspNetCore.Routing.RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
    var validator = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Microsoft.AspNetCore.Mvc.ModelBinding.Validation.IObjectModelValidator>(services);
    validator.Validate(context, null, "", new CoachAiReviewForm { PlanId = Guid.NewGuid(), Decision = "approve" });
    Check(context.ModelState.IsValid, "phase6 MVC permits approval without optional reason or legacy version");
    context.ModelState.Clear();
    validator.Validate(context, null, "", new NutritionAiReviewForm { PlanId = Guid.NewGuid(), Decision = "approve" });
    Check(context.ModelState.IsValid, "phase6 nutrition MVC permits an empty optional reason");
}
Check(PlanWorkflowPolicy.Domains("ai_coach").SequenceEqual(["workout"]), "coach package unchanged");
Check(PlanWorkflowPolicy.Domains("ai_nutritionist").SequenceEqual(["nutrition"]), "nutrition package unchanged");
Check(PlanWorkflowPolicy.Domains("premium").Length == 2, "premium requires both domains");
Check(PlanWorkflowPolicy.Domains("invented").Length == 0, "unknown packages fail closed");
foreach (var status in new[] { "rejected", "cancelled", "superseded", "generation_failed" })
    Check(!PlanWorkflowPolicy.CanTransition(status, "active", "client"), status + " cannot be activated");
Check(!PlanWorkflowPolicy.CanTransition("pending_review", "active", "specialist"), "specialist cannot activate");
Check(!PlanWorkflowPolicy.CanTransition("ready_for_acceptance", "active", "specialist"), "approval cannot replace client acceptance");
Check(PlanWorkflowPolicy.CanTransition("ready_for_acceptance", "active", "client"), "only client accepts ready plan");
Check(!PlanWorkflowPolicy.CanTransition("active", "cancelled", "client"), "cancellation cannot erase active plan");
var p = new ClientProfile { UserId = Guid.NewGuid(), Goal = "fitness", ProfileRevision = 1 };
var training = PlanWorkflowSnapshots.ProfileContext(p, [3, 1], "workout");
Check(training == PlanWorkflowSnapshots.ProfileContext(p, [1, 3], "workout"), "training day ordering is deterministic");
p.ProfileRevision++; p.UpdatedAt = DateTimeOffset.UtcNow;
Check(training == PlanWorkflowSnapshots.ProfileContext(p, [1, 3], "workout"), "unrelated profile metadata does not invalidate domain");
p.FoodAllergies = "nuts";
Check(training == PlanWorkflowSnapshots.ProfileContext(p, [1, 3], "workout"), "nutrition-only change preserves workout context");
var nutrition = PlanWorkflowSnapshots.ProfileContext(p, [], "nutrition"); p.HeightCm = 175;
Check(nutrition != PlanWorkflowSnapshots.ProfileContext(p, [], "nutrition"), "calculation input height invalidates nutrition context");
var component = new PlanRequestComponent { ClientId = p.UserId, PlanVersionId = Guid.NewGuid(), Domain = "workout",
    ApprovalId = Guid.NewGuid(), ContentJson = "{}", ProfileContextJson = "{}", ValidatedAt = DateTimeOffset.UtcNow };
var approval = new PlanReviewDecision { Id = component.ApprovalId.Value, ClientId = p.UserId,
    PlanVersionId = component.PlanVersionId, Domain = "workout", Decision = "approve", ContentJson = "{}", ProfileContextJson = "{}" };
Check(PlanWorkflowPolicy.IsCurrentApproval(component, approval, "{}", "{}"), "exact validated approval accepted");
Check(!PlanWorkflowPolicy.IsCurrentApproval(component, approval, "changed", "{}"), "edited content invalidates approval");
Check(!PlanWorkflowPolicy.IsCurrentApproval(component, approval, "{}", "changed"), "changed domain profile invalidates approval");
approval.Domain = "nutrition";
Check(!PlanWorkflowPolicy.IsCurrentApproval(component, approval, "{}", "{}"), "wrong domain approval denied");
approval.Domain = "workout"; approval.ClientId = Guid.NewGuid();
Check(!PlanWorkflowPolicy.IsCurrentApproval(component, approval, "{}", "{}"), "wrong owner approval denied");

var database = "LIFT_PlanWorkflowChecks_" + Guid.NewGuid().ToString("N");
var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("LIFT_WORKFLOW_TEST_CONNECTION") ??
    "Server=localhost;Integrated Security=True;TrustServerCertificate=True;Encrypt=False") { InitialCatalog = database };
LiftDbContext Open() => new(new DbContextOptionsBuilder<LiftDbContext>().UseSqlServer(builder.ConnectionString).Options);
using (var model = Open())
{
    var ddl = model.Database.GenerateCreateScript();
    Check(ddl.Contains("WHERE [ActiveTo] IS NULL"), "model enforces one active slot per client");
    Check(model.Model.FindEntityType(typeof(PlanRequest))!.FindProperty("Version")!.IsConcurrencyToken,
        "request model uses rowversion concurrency");
    Check(model.Model.FindEntityType(typeof(PlanRequestComponent))!.FindProperty("Version")!.IsConcurrencyToken,
        "component model uses rowversion concurrency");
}
if (!args.Contains("--database"))
{
    Console.WriteLine($"{count} checks passed. Use --database for isolated SQL migration/integration checks."); return;
}
Console.WriteLine("Isolated database: " + database);
await using var db = Open();
var keepFixture = false;
try
{
    // Always a fresh disposable database. Never target LIFT or a database supplied by the caller.
    var masterSettings = new SqlConnectionStringBuilder(builder.ConnectionString) { InitialCatalog = "master" };
    await using (var master = new SqlConnection(masterSettings.ConnectionString))
    {
        await master.OpenAsync();
        await using var create = master.CreateCommand();
        create.CommandText = $"CREATE DATABASE [{database}]"; await create.ExecuteNonQueryAsync();
    }
    // Existing application uses curated SQL, not EnsureCreated: its old messaging mappings
    // have multiple cascade paths. Normalize only those generated baseline cascades in this fixture.
    // The Phase 2 migration under test is executed verbatim below.
    var baseline = db.Database.GenerateCreateScript().Replace("ON DELETE CASCADE", "ON DELETE NO ACTION");
    foreach (var batch in System.Text.RegularExpressions.Regex.Split(baseline, @"^GO\s*$", System.Text.RegularExpressions.RegexOptions.Multiline))
        if (!string.IsNullOrWhiteSpace(batch)) await db.Database.ExecuteSqlRawAsync(batch);
    var sqlRoot = Path.GetFullPath("LIFT/Data/Sql");
    var rollback = await File.ReadAllTextAsync(Path.Combine(sqlRoot, "2026-12-21-PlanWorkflowFoundation.rollback.sql"));
    var expand = await File.ReadAllTextAsync(Path.Combine(sqlRoot, "2026-12-21-PlanWorkflowFoundation.sql"));
    await db.Database.ExecuteSqlRawAsync(rollback);
    await db.Database.ExecuteSqlRawAsync(rollback);
    await db.Database.ExecuteSqlRawAsync(expand);
    await db.Database.ExecuteSqlRawAsync(expand);
    Check(true, "additive migration runs twice after rolling back empty foundation");
    var now = DateTimeOffset.UtcNow;
    var clock = TimeProvider.System;
    PlanRequestService Requests(LiftDbContext context) => new(context, new PlanWorkflowAccess(context, clock), clock);
    PlanWorkflowService Workflow(LiftDbContext context) => new(context,
        new PlanWorkflowGate(context, new PlanWorkflowAccess(context, clock)), clock);

    async Task<Guid> User(string role)
    {
        var id = Guid.NewGuid();
        db.Users.Add(new LiftUser { Id = id, Email = id + "@workflow.test", FullName = "Synthetic workflow fixture",
            Role = role, Status = "active", CreatedAt = now, PasswordHash = "disabled-test-account" });
        await db.SaveChangesAsync();
        if (role == "client") db.ClientProfiles.Add(new ClientProfile { UserId = id, Goal = "fitness", FitnessLevel = "beginner",
            ActivityLevel = "moderate", HealthLimitationsStatus = "none", FoodAllergyStatus = "none", ProfileCompletedAt = now,
            BirthDate = new DateOnly(1995, 1, 1), HeightCm = 170, StartingWeightKg = 70, UpdatedAt = now });
        else db.SpecialistProfiles.Add(new SpecialistProfile { UserId = id, Specialty = role });
        await db.SaveChangesAsync(); return id;
    }
    var coach = await User("coach"); var specialist = await User("nutritionist");
    async Task<Guid> Client(string code)
    {
        var id = await User("client");
        var package = await db.SubscriptionPlans.SingleOrDefaultAsync(x => x.Code == code);
        if (package is null)
        {
            package = new SubscriptionPlan { Code = code, Name = code, IsActive = true };
            db.SubscriptionPlans.Add(package); await db.SaveChangesAsync();
        }
        var subscription = new Subscription { Id = Guid.NewGuid(), ClientId = id, PlanId = package.Id,
            Status = "active", StartsAt = now.AddDays(-1), EndsAt = now.AddDays(30) };
        db.Subscriptions.Add(subscription); await db.SaveChangesAsync();
        foreach (var domain in PlanWorkflowPolicy.Domains(code)) db.SpecialistAssignments.Add(new SpecialistAssignment {
            Id = Guid.NewGuid(), ClientId = id, SubscriptionId = subscription.Id,
            SpecialistId = domain == "workout" ? coach : specialist, SpecialistRole = PlanWorkflowPolicy.Role(domain), AssignedAt = now });
        await db.SaveChangesAsync(); return id;
    }
    async Task<PlanVersion> Plan(Guid client, string domain, int version = 1)
    {
        var plan = new PlanVersion { Id = Guid.NewGuid(), ClientId = client, PlanType = domain, VersionNumber = version,
            Title = "Synthetic plan", Status = "approved", Source = "specialist", ReviewedBy = domain == "workout" ? coach : specialist,
            ApprovedAt = now, CreatedAt = now, ProfileRevision = 0 };
        db.PlanVersions.Add(plan); await db.SaveChangesAsync();
        if (domain == "workout") db.WorkoutPlanItems.Add(new WorkoutPlanItem { Id = Guid.NewGuid(), PlanVersionId = plan.Id,
            DayOfWeek = 1, ExerciseName = "Walk", DurationMinutes = 15 });
        else db.NutritionPlanMeals.Add(new NutritionPlanMeal { Id = Guid.NewGuid(), PlanVersionId = plan.Id,
            MealName = "Synthetic meal", Description = "Test meal" });
        await db.SaveChangesAsync(); return plan;
    }
    async Task<PlanRequest> Request(Guid client, string key, Guid? previous = null)
    {
        var result = await Requests(db).ConfirmAndCreateAsync(client, key, previous);
        Check(result.Success, "confirmed request created: " + key);
        return await db.PlanRequests.SingleAsync(x => x.Id == result.RequestId);
    }
    async Task Link(PlanRequest request, PlanVersion plan, bool approve = true)
    {
        var confirmation = await db.PlanProfileConfirmations.SingleAsync(x => x.Id == request.ProfileConfirmationId);
        var json = await PlanWorkflowSnapshots.ContentAsync(db, plan, default);
        var context = plan.PlanType == "workout" ? confirmation.WorkoutContextJson : confirmation.NutritionContextJson;
        PlanReviewDecision? review = null;
        if (approve)
        {
            review = new PlanReviewDecision { Id = Guid.NewGuid(), ClientId = plan.ClientId, PlanVersionId = plan.Id,
                SpecialistId = plan.ReviewedBy!.Value, Domain = plan.PlanType, Decision = "approve", DecidedAt = now,
                ContentJson = json, ProfileContextJson = context };
            db.PlanReviewDecisions.Add(review);
        }
        db.PlanRequestComponents.Add(new PlanRequestComponent { RequestId = request.Id, ClientId = request.ClientId,
            Domain = plan.PlanType, PlanVersionId = plan.Id, ContentJson = json, ProfileContextJson = context,
            ValidatedAt = now, ApprovalId = review?.Id });
        await db.SaveChangesAsync();
        var requiredCount = (request.RequiresWorkout ? 1 : 0) + (request.RequiresNutrition ? 1 : 0);
        if (request.Status == PlanRequestStatus.Generating &&
            await db.PlanRequestComponents.CountAsync(x => x.RequestId == request.Id) == requiredCount)
            Check((await Workflow(db).CompleteGenerationAsync(request.Id, request.Version, true)).Success, "validated generation enters review");
    }

    var free = await Client("free");
    Check(!(await Requests(db).ConfirmAndCreateAsync(free, "free")).Success, "free cannot create workflow request");
    var client = await Client("ai_coach");
    var first = await Request(client, "first");
    Check((await Requests(db).ConfirmAndCreateAsync(client, "first")).RequestId == first.Id, "creation retry is idempotent");
    Check(!(await Requests(db).ConfirmAndCreateAsync(client, "first", period: "daily")).Success, "operation key cannot silently change duration");
    Check(await db.PlanProfileConfirmations.CountAsync(x => x.ClientId == client) == 1, "retry creates no duplicate profile confirmation");
    Check(!(await Requests(db).ConfirmAndCreateAsync(client, "duplicate")).Success, "second open request requires explicit replacement");
    var workout = await Plan(client, "workout"); await Link(first, workout);
    Check((await Workflow(db).MarkReadyAsync(first.Id, first.Version)).Success, "approved coach request becomes ready");
    Check((await new CurrentPlanReader(db).GetAsync(client)).Count == 0, "ready plan is never treated as active");
    Check(!(await Workflow(db).AcceptAsync(free, first.Id, first.Version)).Success, "another client cannot accept plan");
    Check(!(await Workflow(db).AcceptAsync(client, first.Id, [1])).Success, "stale rowversion cannot accept plan");
    Check((await Workflow(db).AcceptAsync(client, first.Id, first.Version)).Success, "client accepts approved request");
    Check((await Workflow(db).AcceptAsync(client, first.Id, [])).Success, "repeated acceptance returns existing activation");
    Check(await db.PlanActivations.CountAsync(x => x.ClientId == client) == 1, "acceptance is not duplicated");
    Check(await db.PlanWorkflowEvents.CountAsync(x => x.RequestId == first.Id && x.OperationKey == "accept") == 1, "acceptance event is not duplicated");
    Check((await new CurrentPlanReader(db).GetAsync(client)).Single().Id == workout.Id, "reader resolves exact accepted version");
    var second = await Request(client, "replacement", first.Id);
    var workout2 = await Plan(client, "workout", 2); await Link(second, workout2);
    Check((await new CurrentPlanReader(db).GetAsync(client)).Single().Id == workout.Id, "pending replacement preserves current plan");
    Check((await Workflow(db).MarkReadyAsync(second.Id, second.Version)).Success, "replacement ready");
    workout2.Title = "Edited after approval"; await db.SaveChangesAsync();
    Check(!(await Workflow(db).AcceptAsync(client, second.Id, second.Version)).Success, "post-approval edit blocks acceptance");
    workout2.Title = "Synthetic plan"; await db.SaveChangesAsync();
    var subscriptionRow = await db.Subscriptions.SingleAsync(x => x.ClientId == client);
    subscriptionRow.EndsAt = now.AddDays(-1); await db.SaveChangesAsync();
    Check(!(await Workflow(db).AcceptAsync(client, second.Id, second.Version)).Success, "expired subscription blocks acceptance");
    subscriptionRow.EndsAt = now.AddDays(30); await db.SaveChangesAsync();
    var profileRow = await db.ClientProfiles.SingleAsync(x => x.UserId == client);
    profileRow.HeightCm++; await db.SaveChangesAsync();
    Check(!(await Workflow(db).AcceptAsync(client, second.Id, second.Version)).Success, "relevant profile change blocks acceptance");
    profileRow.HeightCm--; await db.SaveChangesAsync();

    // Race two independent units of work, never two methods sharing one DbContext.
    var expected = second.Version.ToArray(); db.ChangeTracker.Clear();
    async Task<PlanWorkflowResult> RaceAccept()
    {
        await using var context = Open(); return await Workflow(context).AcceptAsync(client, second.Id, expected);
    }
    var race = await Task.WhenAll(RaceAccept(), RaceAccept());
    Check(race.Any(x => x.Success), "at least one concurrent acceptance succeeds");
    Check(await db.PlanActivations.CountAsync(x => x.ClientId == client && x.ActiveTo == null) == 1, "SQL race leaves exactly one active slot");
    Check(await db.PlanActivations.CountAsync(x => x.RequestId == second.Id) == 1, "SQL race inserts one acceptance");
    Check((await db.PlanRequests.SingleAsync(x => x.Id == first.Id)).Status == "superseded", "replacement archives previous request");
    Check((await db.PlanVersions.SingleAsync(x => x.Id == workout.Id)).PublishedAt is not null, "replacement preserves publication history");

    var premium = await Client("premium"); var premiumRequest = await Request(premium, "premium");
    var premiumWorkout = await Plan(premium, "workout"); await Link(premiumRequest, premiumWorkout);
    Check(!(await Workflow(db).MarkReadyAsync(premiumRequest.Id, premiumRequest.Version)).Success, "premium workout alone cannot be ready");
    var premiumFood = await Plan(premium, "nutrition"); await Link(premiumRequest, premiumFood, false);
    Check(!(await Workflow(db).MarkReadyAsync(premiumRequest.Id, premiumRequest.Version)).Success, "premium domain without approval cannot be ready");
    var foodComponent = await db.PlanRequestComponents.SingleAsync(x => x.RequestId == premiumRequest.Id && x.Domain == "nutrition");
    var foodDecision = new PlanReviewDecision { Id = Guid.NewGuid(), PlanVersionId = premiumFood.Id, ClientId = premium,
        Domain = "nutrition", SpecialistId = specialist, Decision = "approve", ContentJson = foodComponent.ContentJson,
        ProfileContextJson = foodComponent.ProfileContextJson, DecidedAt = now };
    db.PlanReviewDecisions.Add(foodDecision); foodComponent.ApprovalId = foodDecision.Id; await db.SaveChangesAsync();
    Check((await Workflow(db).MarkReadyAsync(premiumRequest.Id, premiumRequest.Version)).Success, "premium ready after both exact approvals");
    Check((await Workflow(db).AcceptAsync(premium, premiumRequest.Id, premiumRequest.Version)).Success, "premium bundle accepted atomically");
    Check((await new CurrentPlanReader(db).GetAsync(premium)).Count == 2, "premium reader returns both accepted domains");
    var premiumReplacement = await Request(premium, "premium-food-change", premiumRequest.Id);
    var existingTraining = await db.PlanRequestComponents.SingleAsync(x => x.RequestId == premiumRequest.Id && x.Domain == "workout");
    db.PlanRequestComponents.Add(new PlanRequestComponent { RequestId = premiumReplacement.Id, ClientId = premium, Domain = "workout",
        PlanVersionId = premiumWorkout.Id, ContentJson = existingTraining.ContentJson, ProfileContextJson = existingTraining.ProfileContextJson,
        ApprovalId = existingTraining.ApprovalId, ValidatedAt = existingTraining.ValidatedAt });
    await db.SaveChangesAsync(); var premiumFood2 = await Plan(premium, "nutrition", 2); await Link(premiumReplacement, premiumFood2);
    Check((await Workflow(db).MarkReadyAsync(premiumReplacement.Id, premiumReplacement.Version)).Success, "unchanged other domain reuses exact approval");
    Check((await Workflow(db).CancelAsync(premium, premiumReplacement.Id, premiumReplacement.Version)).Success, "ready request can be cancelled");
    Check(!(await Workflow(db).AcceptAsync(premium, premiumReplacement.Id, premiumReplacement.Version)).Success, "cancelled request cannot activate");
    Check((await new CurrentPlanReader(db).GetAsync(premium)).Count == 2, "cancelling replacement preserves old bundle");

    var nutritionClient = await Client("ai_nutritionist"); var nutritionRequest = await Request(nutritionClient, "nutrition");
    async Task<PlanVersion> ConcreteNutrition(int version, int daily, int lunch)
    {
        var plan = await Plan(nutritionClient, "nutrition", version);
        plan.Calories = daily; plan.ProteinGrams = 100; plan.CarbsGrams = (daily - 100 * 4 - 60 * 9) / 4m; plan.FatGrams = 60;
        var meal = await db.NutritionPlanMeals.SingleAsync(x => x.PlanVersionId == plan.Id);
        meal.MealName = "Day 1 · Lunch"; meal.Description = $"Test lunch\n{lunch} kcal";
        await db.SaveChangesAsync();
        return plan;
    }
    var food = await ConcreteNutrition(1, 2000, 600); await Link(nutritionRequest, food);
    Check((await Workflow(db).MarkReadyAsync(nutritionRequest.Id, nutritionRequest.Version)).Success, "nutrition-only request needs no coach review");
    await Phase3Checks.CheckNutritionConsumersAsync(db, nutritionClient, null, null, null, Check);
    Check((await Workflow(db).AcceptAsync(nutritionClient, nutritionRequest.Id, nutritionRequest.Version)).Success, "nutrition-only activation succeeds");
    Check((await new CurrentPlanReader(db).GetAsync(nutritionClient)).Single().Id == food.Id, "nutrition-only reader resolves accepted version");
    await Phase3Checks.CheckNutritionConsumersAsync(db, nutritionClient, food.Id, 2000, 600, Check);
    Check(!(await Workflow(db).CancelAsync(nutritionClient, nutritionRequest.Id, nutritionRequest.Version)).Success, "activated plan cannot be cancelled");
    var nextFood = await Request(nutritionClient, "nutrition-consumer-replacement", nutritionRequest.Id);
    var nextFoodVersion = await ConcreteNutrition(2, 2400, 800); await Link(nextFood, nextFoodVersion);
    Check((await Workflow(db).MarkReadyAsync(nextFood.Id, nextFood.Version)).Success, "nutrition replacement is approved awaiting acceptance");
    await Phase3Checks.CheckNutritionConsumersAsync(db, nutritionClient, food.Id, 2000, 600, Check);
    var mealConversation = await Phase3Checks.CheckCalendarConsumersAsync(db, nutritionClient, 2000, Check);
    Check((await Workflow(db).AcceptAsync(nutritionClient, nextFood.Id, nextFood.Version)).Success, "nutrition replacement accepted");
    await Phase3Checks.CheckNutritionConsumersAsync(db, nutritionClient, nextFoodVersion.Id, 2400, 800, Check);
    await Phase3Checks.CheckCalendarBalanceAsync(db, nutritionClient, mealConversation, 2400, Check);
    var failedClient = await Client("ai_coach"); var failedRequest = await Request(failedClient, "failed");
    Check(!(await Workflow(db).CompleteGenerationAsync(failedRequest.Id, failedRequest.Version, true)).Success, "missing validated components cannot complete generation");
    Check((await Workflow(db).CompleteGenerationAsync(failedRequest.Id, failedRequest.Version, false)).Success, "failed generation is recorded without activation");
    Check(!await db.PlanActivations.AnyAsync(x => x.ClientId == failedClient), "failed generation creates no activation");
    Check(!(await Workflow(db).MarkReadyAsync(failedRequest.Id, failedRequest.Version)).Success, "failed generation cannot become ready");
    await Phase3Checks.RunAsync(db, Client, Check, Open);
    await MealAgentIntegrationChecks.Run(db, nutritionClient, Check);
    await AutomaticLoggingChecks.Run(db, nutritionClient, Check);
    await AutomaticLoggingChecks.RunAccess(db, Client, coach, specialist, Check);
    await SpecialistVideoChecks.RunAsync(db, Client, coach, specialist, Check);
    await PlanCompletionChecks.RunAsync(db, Client, coach, specialist, Check);
    await PlanTermChecks.RunAsync(db, nutritionClient, Check);
    await ClientMessageChecks.RunAsync(db, await Client("premium"), coach, specialist, Check);
    var legacyClient = await Client("ai_coach"); var legacyPlan = await Plan(legacyClient, "workout");
    legacyPlan.PublishedAt = now.AddDays(-3); await db.SaveChangesAsync();
    var originalPlanJson = JsonSerializer.Serialize(legacyPlan);
    var legacyResult = await new PlanWorkflowLegacyImport(db, clock).ImportAsync();
    Check(legacyResult.ImportedClients == 1 && legacyResult.LinkedPlans == 1, "legacy backfill links existing published plan");
    Check((await new PlanWorkflowLegacyImport(db, clock).ImportAsync()).ImportedClients == 0, "legacy backfill rerun is idempotent");
    var legacyActivation = await db.PlanActivations.SingleAsync(x => x.ClientId == legacyClient);
    Check(legacyActivation.IsLegacy && legacyActivation.AcceptedAt is null, "legacy never fabricates client acceptance");
    Check(!await db.PlanProfileConfirmations.AnyAsync(x => x.ClientId == legacyClient), "legacy never fabricates confirmed profile");
    Check(originalPlanJson == JsonSerializer.Serialize(await db.PlanVersions.AsNoTracking().SingleAsync(x => x.Id == legacyPlan.Id)), "backfill preserves exact old plan row");
    Check((await new CurrentPlanReader(db).GetAsync(legacyClient)).Single().Id == legacyPlan.Id, "legacy current plan remains accessible");

    async Task RejectSql(string sql, string name, string? expectedError = null)
    {
        try { await db.Database.ExecuteSqlRawAsync(sql); throw new Exception("Constraint was not enforced: " + name); }
        catch (SqlException error) { Check(expectedError is null || error.Message.Contains(expectedError), name); }
    }
    await RejectSql($"UPDATE dbo.PlanRequestComponents SET ClientId='{free}' WHERE RequestId='{premiumRequest.Id}' AND Domain='workout'", "SQL rejects cross-client plan attachment");
    await RejectSql($"UPDATE dbo.PlanRequestComponents SET Domain='wrong' WHERE RequestId='{premiumRequest.Id}' AND Domain='workout'", "SQL rejects invalid domain");
    await RejectSql($"UPDATE dbo.PlanProfileConfirmations SET SnapshotJson=SnapshotJson WHERE ClientId='{client}'", "SQL preserves immutable profile confirmation history");
    await RejectSql($"UPDATE dbo.PlanReviewDecisions SET Reason='changed' WHERE ClientId='{client}'", "SQL preserves immutable specialist decisions");
    await RejectSql($"DELETE dbo.PlanWorkflowEvents WHERE RequestId='{first.Id}'", "SQL preserves immutable transition history");
    await RejectSql($"INSERT dbo.PlanActivations(Id,ClientId,RequestId,AcceptedAt,IsLegacy,ActiveFrom) VALUES(NEWID(),'{client}','{first.Id}',NULL,0,SYSDATETIMEOFFSET())", "SQL rejects fabricated activation without acceptance");
    var slotConflict = await Request(client, "slot-conflict", second.Id);
    await RejectSql($"DECLARE @t datetimeoffset=SYSDATETIMEOFFSET(); INSERT dbo.PlanActivations(Id,ClientId,RequestId,AcceptedAt,IsLegacy,ActiveFrom) VALUES(NEWID(),'{client}','{slotConflict.Id}',@t,0,@t)", "SQL rejects a second active slot", "IX_PlanActivations_ClientId");
    await RejectSql(rollback, "rollback refuses non-legacy history");
    Check(await db.PlanRequests.AnyAsync(x => x.Id == first.Id), "refused rollback preserves workflow history");
    await Phase3Checks.CheckCalendarEditingAsync(db, await Client("free"), await Client("free"), Check);
    await TimedWorkoutResumeChecks.Run(db, Open, await Client("ai_coach"), await Client("free"), Check);
    await ClientRequestedFixChecks.RunAsync(db, Open, await Client("premium"), await Client("free"), Check,
        args.Contains("--real-timed"));
    var concurrentClients = new List<Guid>();
    for (var i = 0; i < 6; i++) concurrentClients.Add(await Client("premium"));
    var concurrentCreations = await Task.WhenAll(concurrentClients.Select(async owner =>
    {
        await using var context = Open();
        return await new PlanRequestService(context, new PlanWorkflowAccess(context, TimeProvider.System), TimeProvider.System)
            .ConfirmAndCreateAsync(owner, "concurrent-independent-clients", period: "daily");
    }));
    Check(concurrentCreations.All(x => x.Success), "six independent clients can confirm requests concurrently without deadlock failures");
    Check(await db.PlanRequests.CountAsync(x => concurrentClients.Contains(x.ClientId) && x.OperationKey == "concurrent-independent-clients") == 6,
        "concurrent request creation persists exactly one owned request per client");
    if (args.Contains("--keep-fixture"))
    {
        var password = Environment.GetEnvironmentVariable("LIFT_PHASE6_PASSWORD") ?? throw new InvalidOperationException("Set a disposable staging password.");
        foreach (var code in new[] { "free", "ai_coach", "ai_nutritionist", "premium" })
        {
            var fixtureId = await Client(code);
            var user = await db.Users.SingleAsync(x => x.Id == fixtureId);
            user.Email = $"phase6.{code}@workflow.test"; user.FullName = "Phase 6 " + code;
            user.PasswordHash = new Microsoft.AspNetCore.Identity.PasswordHasher<LiftUser>().HashPassword(user, password);
            var profile = await db.ClientProfiles.SingleAsync(x => x.UserId == fixtureId);
            profile.TrainingLocation = "home"; profile.SessionMinutes = 30;
        }
        foreach (var pair in new[] { (coach, "coach"), (specialist, "nutritionist") })
        {
            var user = await db.Users.SingleAsync(x => x.Id == pair.Item1);
            user.Email = $"phase6.{pair.Item2}@workflow.test"; user.FullName = "Phase 6 " + pair.Item2;
            user.PasswordHash = new Microsoft.AspNetCore.Identity.PasswordHasher<LiftUser>().HashPassword(user, password);
        }
        foreach (var model in await db.AiModels.ToListAsync()) model.IsActive = false;
        foreach (var purpose in new[] { "chat", "workout_plan", "nutrition_plan", "analysis" })
            db.AiModels.Add(new AiModel { DisplayName = "Phase 6 local Ollama", Purpose = purpose, Provider = "ollama", ModelKey = "gemma4:12b", IsActive = true });
        await db.SaveChangesAsync();
        keepFixture = true;
        Console.WriteLine("STAGING_DATABASE=" + database);
    }
    Console.WriteLine($"{count} checks passed including isolated SQL integration.");
}
finally
{
    SqlConnection.ClearAllPools();
    if (!keepFixture) { await db.Database.EnsureDeletedAsync(); Console.WriteLine("Removed isolated database: " + database); }
}
