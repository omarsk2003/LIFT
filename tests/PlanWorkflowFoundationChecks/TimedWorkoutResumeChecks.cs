using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

internal static class TimedWorkoutResumeChecks
{
    internal static async Task Run(LiftDbContext db, Func<LiftDbContext> open, Guid client, Guid other, Action<bool, string> check)
    {
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 21, 20, 0, 0, TimeSpan.Zero));
        TimedWorkoutSessionStore Store(LiftDbContext context) => new(context, new(new TestEnvironment()), clock);
        var store = Store(db);
        var day = ClientLocalDate.From(clock.GetUtcNow());
        var generator = new TimedWorkoutService(db, new SessionModel(), new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider(),
            clock, Microsoft.Extensions.Logging.Abstractions.NullLogger<TimedWorkoutService>.Instance, store);
        var generated = await generator.GenerateAsync(client, 20, "bodyweight", new ClientProfileForm(), [], default);
        check(generated is not null && (await store.GetAsync(client, default))?.Session.Id == generated.Id,
            "timed generation persists validated model output before returning the session");
        await store.SaveAsync(client, generated!.Id, [], true, default);
        var session = TimedWorkoutService.BuildSession(client, day, 20, "bodyweight", [new(1, 3), new(2, 3), new(3, 3)])!;
        var revision = await db.ClientProfiles.Where(x => x.UserId == client).Select(x => x.ProfileRevision).SingleAsync();
        check((await store.StartAsync(session, "bodyweight", revision, default))?.Session.Id == session.Id, "resume persists generated session before the first exercise");
        await using (var fresh = open()) check((await Store(fresh).GetAsync(client, default))?.Completed.Length == 0,
            "resume reloads session from a fresh service and connection");
        check(!(await store.SaveAsync(other, session.Id, [0], false, default)).Success,
            "resume refuses another client's session");
        check(!(await store.SaveAsync(client, session.Id, [-1, 99], false, default)).Success,
            "resume rejects invalid step indexes");
        check((await store.SaveAsync(client, session.Id, [], false, default)).Success &&
            !await db.ActivityLogs.AnyAsync(x => x.Id == session.Id), "pausing before any exercise creates no invented achievement");
        check((await store.SaveAsync(client, session.Id, [0], false, default)).Success,
            "resume saves partial performance");
        var replacement = TimedWorkoutService.BuildSession(client, day, 10, "bodyweight", [new(4, 3)])!;
        check((await store.StartAsync(replacement, "bodyweight", revision, default))?.Session.Id == session.Id,
            "new generation cannot replace an unfinished session");
        clock.Now = clock.Now.AddDays(1);
        await using (var fresh = open())
        {
            var saved = await Store(fresh).GetAsync(client, default);
            check(saved?.Completed.SequenceEqual([0]) == true && saved.Session.Date == day,
                "resume survives crossing midnight and preserves original session date");
        }
        // Independent contexts submit stale selections at the same time; neither can erase saved progress.
        await Task.WhenAll(Enumerable.Range(0, 2).Select(async i =>
        {
            await using var context = open();
            var result = await Store(context).SaveAsync(client, session.Id, [i], false, default);
            if (!result.Success) throw new Exception("Concurrent save failed");
        }));
        db.ChangeTracker.Clear();
        var merged = await store.GetAsync(client, default);
        check(merged?.Completed.SequenceEqual([0, 1]) == true, "simultaneous stale tabs merge completed exercises without loss");
        check(await db.ActivityLogs.CountAsync(x => x.Id == session.Id) == 1 &&
            (await db.ActivityLogs.SingleAsync(x => x.Id == session.Id)).ActivityDate == day,
            "resumed progress updates one original-date calendar record");
        check((await store.SaveAsync(client, session.Id, [2], false, default)).Closed,
            "finishing every exercise closes the session automatically");
        check(await store.GetAsync(client, default) is null &&
            (await db.ActivityLogs.SingleAsync(x => x.Id == session.Id)).Label!.StartsWith("Completed AI workout (3/3)"),
            "finished session disappears from resume and becomes complete in calendar");
        await store.SaveAsync(client, session.Id, [0], false, default);
        check(await db.ActivityLogs.CountAsync(x => x.Id == session.Id) == 1 &&
            (await db.ActivityLogs.SingleAsync(x => x.Id == session.Id)).Label!.StartsWith("Completed"),
            "late replay cannot downgrade or duplicate a completed session");
        var next = await store.StartAsync(replacement, "bodyweight", revision, default);
        check(next?.Session.Id == replacement.Id &&
            (await store.SaveAsync(client, replacement.Id, [], true, default)).Closed,
            "client may finish an untouched session without recording an achievement");
        var partial = session with { Id = Guid.NewGuid() };
        await store.StartAsync(partial, "bodyweight", revision, default);
        await store.SaveAsync(client, partial.Id, [1], true, default);
        check(await store.GetAsync(client, default) is null &&
            (await db.ActivityLogs.SingleAsync(x => x.Id == partial.Id)).Label!.StartsWith("Partial AI workout (1/3)"),
            "explicit finish keeps a partial achievement and frees the next session");
        var stale = session with { Id = Guid.NewGuid() };
        await store.StartAsync(stale, "bodyweight", revision, default);
        await store.SaveAsync(client, stale.Id, [0], false, default);
        await using (var changed = open())
        {
            await changed.ClientProfiles.Where(x => x.UserId == client).ExecuteUpdateAsync(x => x.SetProperty(p => p.ProfileRevision, p => p.ProfileRevision + 1));
        }
        check(!(await store.SaveAsync(client, stale.Id, [1], false, default)).Success &&
            await store.GetAsync(client, default) is null,
            "profile changes close stale guidance without accepting more progress");
        check((await db.ActivityLogs.SingleAsync(x => x.Id == stale.Id)).Label!.StartsWith("Partial AI workout (1/3)"),
            "profile invalidation preserves previously recorded performance");
        check(await store.StartAsync(session with { Id = Guid.NewGuid() }, "bodyweight", revision, default) is null,
            "profile change during generation prevents persisting stale output");
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private sealed class SessionModel : IOllamaClient
    {
        public Task<string> ChatAsync(string model, IReadOnlyList<OllamaChatMessage> messages, object? format,
            int maxTokens, CancellationToken ct, int contextTokens = 4096) => Task.FromResult("""{"blocks":[{"exerciseId":1,"minutes":3},{"exerciseId":2,"minutes":3},{"exerciseId":3,"minutes":3}]}""");
    }
    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "ResumeChecks";
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = Path.GetFullPath("LIFT");
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
