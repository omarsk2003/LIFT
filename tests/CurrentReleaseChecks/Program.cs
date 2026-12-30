using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

// Explicit, synthetic accounts on the local running release. Never edits existing accounts or models.
var prefix = Environment.GetEnvironmentVariable("LIFT_RELEASE_CHECK_PREFIX") ?? "releasecheck.20261221.";
if (!System.Text.RegularExpressions.Regex.IsMatch(prefix, @"^releasecheck\.\d{8}\.(?:[a-z0-9]+\.)?$")) throw new Exception("Invalid synthetic namespace.");
await using var db = new LiftDbContext(new DbContextOptionsBuilder<LiftDbContext>().UseSqlServer(
    "Server=localhost;Database=LIFT;Integrated Security=True;TrustServerCertificate=True").Options);
if (args.Contains("--seed-resume"))
{
    foreach (var code in new[] { "premium_load1", "premium_load2" })
    {
        var client = await db.Users.SingleAsync(x => x.Email == prefix + code + "@workflow.test" && x.Status == "active");
        if (!client.FullName.StartsWith("Synthetic release check ")) throw new Exception("Not a synthetic owner.");
        var revision = await db.ClientProfiles.Where(x => x.UserId == client.Id).Select(x => x.ProfileRevision).SingleAsync();
        var session = TimedWorkoutService.BuildSession(client.Id, ClientLocalDate.Today, 20, "bodyweight", [new(1, 3), new(2, 3), new(3, 3)])!;
        var saved = await new TimedWorkoutSessionStore(db, new(new FixtureEnvironment()), TimeProvider.System)
            .StartAsync(session, "bodyweight", revision, default);
        if (saved?.Session.Id != session.Id) throw new Exception("Existing session was preserved; fixture not replaced.");
        Console.WriteLine($"Seeded a synthetic catalog session for {code} through the real session store, without AI or fabricated completion.");
    }
    return;
}
if (args.Contains("--prepare-weekly") || args.Contains("--prepare-load"))
{
    var weekly = args.Contains("--prepare-weekly");
    var codesToPrepare = weekly ? new[] { "ai_coach", "ai_nutritionist", "premium" } : new[] { "premium_load1", "premium_load2", "premium_load3" };
    var clock = TimeProvider.System;
    var access = new PlanWorkflowAccess(db, clock);
    var flow = new PlanWorkflowService(db, new PlanWorkflowGate(db, access, clock), clock);
    // Fixture setup exercises the actual preparation policy; no inference, plan, review or acceptance is fabricated here.
    var preparation = new PlanGenerationService(db, null!, new PlanWorkflowSchema(null!), access,
        new PlanRequestService(db, access, clock), flow, clock, Microsoft.Extensions.Logging.Abstractions.NullLogger<PlanGenerationService>.Instance, new ClientKnowledge(Path.GetFullPath("LIFT/App_Data/Knowledge")));
    foreach (var code in codesToPrepare)
    {
        var client = await db.Users.SingleAsync(x => x.Email == prefix + code + "@workflow.test" && x.Status == "active");
        if (!client.FullName.StartsWith("Synthetic release check ")) throw new Exception("Not a synthetic fixture.");
        var state = new ClientAiWorkflowState { Intent = "plan", PlanType = code == "ai_coach" ? "workout" : "nutrition",
            Period = weekly ? "weekly" : "daily", Sex = "male", AdultHealthy = true };
        await preparation.PrepareAsync(client.Id, state, "Synthetic healthy-adult release verification", default);
        if (state.DraftId is null) throw new Exception("Synthetic preparation could not satisfy the actual workflow policy.");
        var row = await db.ClientAiSessions.SingleOrDefaultAsync(x => x.ClientId == client.Id);
        if (row is null) db.ClientAiSessions.Add(row = new() { ClientId = client.Id });
        row.StateJson = System.Text.Json.JsonSerializer.Serialize(state);
        await db.SaveChangesAsync();
        Console.WriteLine($"Prepared {code} {state.Period} fixture inputs through PlanGenerationService. No model call or plan created.");
    }
    return;
}
if (args.Contains("--verify-weekly"))
{
    foreach (var code in new[] { "ai_coach", "ai_nutritionist", "premium" })
    {
        var client = await db.Users.SingleAsync(x => x.Email == prefix + code + "@workflow.test");
        var request = await db.PlanRequests.SingleAsync(x => x.ClientId == client.Id && x.Period == "weekly" && x.Status == "active");
        var components = await db.PlanRequestComponents.Where(x => x.RequestId == request.Id).ToListAsync();
        if (components.Count != (code == "premium" ? 2 : 1) || components.Any(x => x.ApprovalId == null)) throw new Exception("Missing reviewed weekly domain.");
        var activation = await db.PlanActivations.SingleAsync(x => x.RequestId == request.Id && x.ActiveTo == null);
        if (activation.AcceptedAt is null || activation.IsLegacy) throw new Exception("Missing client acceptance.");
        foreach (var component in components)
        {
            var plan = await db.PlanVersions.SingleAsync(x => x.Id == component.PlanVersionId);
            if (plan.Status != "approved" || plan.PublishedAt == null) throw new Exception("Accepted weekly version is unavailable.");
            if (component.Domain == "nutrition")
            {
                var meals = await db.NutritionPlanMeals.Where(x => x.PlanVersionId == plan.Id).ToListAsync();
                if (meals.Count != 21 || Enumerable.Range(1, 7).Any(day => meals.Count(x => x.MealName.StartsWith($"Day {day} · ")) != 3))
                    throw new Exception("Weekly nutrition must persist exactly three meals on each of seven days.");
                Console.WriteLine($"PASS {code}: 21 meals covering seven days, reviewed and client-accepted.");
            }
            else
            {
                var actual = await db.WorkoutPlanItems.Where(x => x.PlanVersionId == plan.Id).Select(x => x.DayOfWeek).Distinct().Order().ToArrayAsync();
                var scheduled = await db.ClientTrainingDays.Where(x => x.ClientId == client.Id).Select(x => x.DayOfWeek).Distinct().Order().ToArrayAsync();
                if (!actual.SequenceEqual(scheduled)) throw new Exception("Weekly exercises do not match selected training days.");
                Console.WriteLine($"PASS {code}: weekly exercises match days {string.Join(',', actual)}, reviewed and client-accepted.");
            }
        }
    }
    return;
}
if (args.Contains("--verify-load"))
{
    foreach (var code in new[] { "premium_load1", "premium_load2", "premium_load3" })
    {
        var client = await db.Users.SingleAsync(x => x.Email == prefix + code + "@workflow.test");
        var request = await db.PlanRequests.Where(x => x.ClientId == client.Id && !x.IsLegacy)
            .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).FirstAsync();
        if (request.Status != "pending_review" || request.Period != "daily") throw new Exception("Load request did not reach review.");
        if (await db.PlanRequests.CountAsync(x => x.ClientId == client.Id && x.Status == "pending_review") != 1)
            throw new Exception("Load test created duplicate open requests.");
        var components = await db.PlanRequestComponents.Where(x => x.RequestId == request.Id).ToListAsync();
        if (components.Count != 2 || components.Any(x => x.ClientId != client.Id || x.ApprovalId != null || x.ValidatedAt == null))
            throw new Exception("Load request has missing, cross-client, or prematurely approved domains.");
        var planIds = components.Select(x => x.PlanVersionId).ToArray();
        var plans = await db.PlanVersions.Where(x => x.ClientId == client.Id && planIds.Contains(x.Id)).ToListAsync();
        if (plans.Count != 2 || plans.Any(x => x.Status != "pending_review" || x.PublishedAt != null) || await db.PlanActivations.AnyAsync(x => x.ClientId == client.Id))
            throw new Exception("Load request duplicated or prematurely published content.");
        Console.WriteLine($"PASS {code}: one current request, two validated owner-scoped drafts, no duplicate or premature activation.");
    }
    return;
}
if (args.Contains("--retire"))
{
    var users = await db.Users.Where(x => x.Email.StartsWith(prefix) && x.Email.EndsWith("@workflow.test")).ToListAsync();
    if (users.Any(x => !x.FullName.StartsWith("Synthetic release check "))) throw new Exception("Unexpected account.");
    foreach (var user in users) { user.Status = "suspended"; user.AuthVersion++; }
    await db.SaveChangesAsync();
    Console.WriteLine($"Retired {users.Count} synthetic accounts; immutable workflow evidence preserved.");
    return;
}
if (!args.Contains("--install")) throw new Exception("Use --install or --retire explicitly.");
var password = Environment.GetEnvironmentVariable("LIFT_RELEASE_CHECK_PASSWORD") ?? throw new Exception("Set fixture password.");
await using var tx = await db.Database.BeginTransactionAsync();
if (await db.Users.AnyAsync(x => x.Email.StartsWith(prefix))) throw new Exception("Fixture already exists.");
var now = DateTimeOffset.UtcNow;
async Task<LiftUser> User(string code, string role)
{
    var user = new LiftUser { Id = Guid.NewGuid(), Email = prefix + code + "@workflow.test",
        FullName = "Synthetic release check " + code, Role = role, Status = "active", CreatedAt = now };
    user.PasswordHash = new PasswordHasher<LiftUser>().HashPassword(user, password);
    db.Users.Add(user); await db.SaveChangesAsync(); return user;
}
var reviewers = new Dictionary<string, Guid>();
foreach (var role in new[] { "coach", "nutritionist" })
{
    var user = await User(role, role); reviewers[role] = user.Id;
    db.SpecialistProfiles.Add(new SpecialistProfile { UserId = user.Id, Specialty = role,
        Bio = "Synthetic local release validation", Capacity = 8, AcceptingNewClients = true, ApprovedAt = now });
}
await db.SaveChangesAsync();
var codes = new List<string> { "free", "ai_coach", "ai_nutritionist", "premium" };
if (args.Contains("--extended")) codes.AddRange(["premium_load1", "premium_load2", "premium_load3"]);
foreach (var code in codes)
{
    var planCode = code.StartsWith("premium_load") ? "premium" : code;
    var package = await db.SubscriptionPlans.SingleAsync(x => x.Code == planCode && x.IsActive);
    var user = await User(code, "client");
    db.ClientProfiles.Add(new ClientProfile { UserId = user.Id, Goal = "fitness", FitnessLevel = "beginner",
        ActivityLevel = "moderate", BirthDate = new DateOnly(1995, 1, 1), HeightCm = 175, StartingWeightKg = 75,
        HealthLimitationsStatus = "none", FoodAllergyStatus = "none", TrainingLocation = "home",
        SessionMinutes = 30, ProfileCompletedAt = now, UpdatedAt = now });
    db.ClientTrainingDays.AddRange(new byte[] { 1, 3, 5 }.Select(day => new ClientTrainingDay { ClientId = user.Id, DayOfWeek = day }));
    var sub = new Subscription { Id = Guid.NewGuid(), ClientId = user.Id, PlanId = package.Id,
        Status = "active", StartsAt = now, EndsAt = now.AddDays(2), PriceAtStart = 0 };
    db.Subscriptions.Add(sub); await db.SaveChangesAsync();
    var roles = planCode == "premium" ? new[] { "coach", "nutritionist" } : planCode == "free" ? [] : new[] { planCode == "ai_coach" ? "coach" : "nutritionist" };
    foreach (var role in roles) db.SpecialistAssignments.Add(new SpecialistAssignment { Id = Guid.NewGuid(),
        ClientId = user.Id, SubscriptionId = sub.Id, SpecialistId = reviewers[role], SpecialistRole = role,
        Status = "active", AssignedAt = now });
    await db.SaveChangesAsync();
}
await tx.CommitAsync();
Console.WriteLine($"Installed {codes.Count + 2} synthetic release-check accounts with existing packages and models unchanged.");
