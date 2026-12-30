using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;

internal static class ClientRequestedFixChecks
{
    public static async Task RunAsync(LiftDbContext db, Func<LiftDbContext> open, Guid client, Guid other, Action<bool, string> check, bool realTimed)
    {
        var environment = new TestEnvironment();
        var guideSchema = new ClientPageGuideSchema(environment);
        var guides = new ClientPageGuideService(db, guideSchema, TimeProvider.System);
        check(await guides.TryShowFirstVisitAsync(client, "index", default), "first important page visit opens its guide");
        check(!await guides.TryShowFirstVisitAsync(client, "index", default), "same page guide does not auto-open again");
        check(await guides.TryShowFirstVisitAsync(client, "progress", default), "first visit is tracked separately for each important page");
        check(await guides.TryShowFirstVisitAsync(other, "index", default), "clients have independent first-visit history");
        check(!await guides.TryShowFirstVisitAsync(client, "notifications", default), "secondary pages do not auto-open a guide");
        check(!await guides.TryShowFirstVisitAsync(client, "unknown", default), "unknown guide keys are rejected");
        await using (var fresh = open())
            check(!await new ClientPageGuideService(fresh, guideSchema, TimeProvider.System).TryShowFirstVisitAsync(client, "index", default),
                "guide visit survives a fresh service and database connection");
        var simultaneous = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            await using var context = open();
            return await new ClientPageGuideService(context, guideSchema, TimeProvider.System)
                .TryShowFirstVisitAsync(client, "billing", default);
        }));
        check(simultaneous.Count(x => x) == 1, "simultaneous visits claim automatic guide once");
        var schema = new BillingSchema(environment);
        var billing = new BillingService(db, schema);
        await billing.EnsureAsync(default);
        var checkout = new PaymentCheckoutService(db, null!, null!, NullLogger<PaymentCheckoutService>.Instance, billing);
        var paid = await db.Subscriptions.SingleAsync(x => x.ClientId == client && x.Status == "active");
        check(!await checkout.CancelSubscriptionAsync(client, paid.Id, "  ", default), "blank cancellation reason cannot cancel a subscription");
        check(!await checkout.CancelSubscriptionAsync(client, paid.Id, new string('x', 1001), default), "oversized cancellation reason is rejected");
        check(!await checkout.CancelSubscriptionAsync(other, paid.Id, "Not my account", default), "another client cannot cancel a subscription");
        check(await checkout.CancelSubscriptionAsync(client, paid.Id, "  Budget changed / تغيرت الميزانية  ", default), "paid cancellation succeeds with a reason");
        db.ChangeTracker.Clear();
        var active = await (from s in db.Subscriptions join p in db.SubscriptionPlans on s.PlanId equals p.Id
            where s.ClientId == client && s.Status == "active" select p.Code).ToListAsync();
        check(active.SequenceEqual(["free"]), "cancellation leaves exactly one active Free plan");
        check(!await db.SpecialistAssignments.AnyAsync(x => x.ClientId == client && x.Status == "active"), "cancellation ends assigned specialist access");
        check(await db.Database.SqlQuery<string>($"SELECT Reason AS Value FROM dbo.SubscriptionCancellations WHERE SubscriptionId = {paid.Id}").SingleAsync() == "Budget changed / تغيرت الميزانية",
            "trimmed Arabic cancellation reason is persisted");
        check(!await checkout.CancelSubscriptionAsync(client, paid.Id, "Repeat request", default), "repeated cancellation creates no duplicate Free subscription");
        var store = new TimedWorkoutSessionStore(db, new ClientAiWorkflowSchema(environment), TimeProvider.System);
        var timed = new TimedWorkoutService(db, null!, new EphemeralDataProtectionProvider(), TimeProvider.System,
            NullLogger<TimedWorkoutService>.Instance, store);
        check(!await timed.CanUseAsync(client, default), "cancelled account no longer has paid workout generation access");
        if (!realTimed) return;
        // Real inference runs only in the disposable database; active production model settings are untouched.
        var planId = await db.SubscriptionPlans.Where(x => x.Code == "premium").Select(x => x.Id).SingleAsync();
        var free = await db.Subscriptions.SingleAsync(x => x.ClientId == other && x.Status == "active");
        free.Status = "expired"; free.EndsAt = DateTimeOffset.UtcNow;
        db.Subscriptions.Add(new Subscription { Id = Guid.NewGuid(), ClientId = other, PlanId = planId,
            StartsAt = DateTimeOffset.UtcNow, Status = "active" });
        foreach (var row in await db.AiModels.ToListAsync()) row.IsActive = false;
        db.AiModels.Add(new AiModel { ModelKey = "qwen3:8b", Purpose = "workout_plan", Provider = "ollama", IsActive = true, DisplayName = "Real timed check" });
        await db.SaveChangesAsync();
        using var http = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:11434/"), Timeout = TimeSpan.FromMinutes(4) };
        timed = new TimedWorkoutService(db, new OllamaClient(http), new EphemeralDataProtectionProvider(), TimeProvider.System,
            NullLogger<TimedWorkoutService>.Instance, store);
        foreach (var entry in new[] { (Minutes: 5, Equipment: "bodyweight"), (Minutes: 20, Equipment: "dumbbells"), (Minutes: 40, Equipment: "band") })
        {
            var session = await timed.GenerateAsync(other, entry.Minutes, entry.Equipment,
                new ClientProfileForm { Goal = "fitness", FitnessLevel = "beginner", TrainingLocation = "home", HealthLimitationsStatus = "none" }, [], default);
            check(session is not null && session.TotalMinutes <= entry.Minutes, $"real model generates and persists {entry.Minutes}-minute {entry.Equipment} session");
            check((await store.GetAsync(other, default))?.Session.Id == session!.Id, "real generation is available to resume");
            await store.SaveAsync(other, session.Id, [], true, default);
        }
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "ClientFixChecks";
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = Path.GetFullPath("LIFT");
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
