using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.EntityFrameworkCore;

/// <summary>A plan runs from its activation day, and the client is reminded weekly once it ends.</summary>
internal static class PlanTermChecks
{
    public static async Task RunAsync(LiftDbContext db, Guid client, Action<bool, string> check)
    {
        var start = new DateOnly(2026, 12, 29); var weekly = new PlanTerm(client, Guid.NewGuid(), "weekly", start); var daily = weekly with { Period = "daily" };
        check(weekly.LastDay == new DateOnly(2027, 1, 4) && !weekly.Ended(new(2027, 1, 4)) && weekly.Ended(new(2027, 1, 5)) && weekly.DaysLeft(start) == 7 && weekly.DaysLeft(new(2027, 1, 4)) == 1 && weekly.DaysLeft(new(2027, 2, 1)) == 0, "a weekly plan runs seven days from its activation day");
        check(daily.LastDay == start && daily.Ended(start.AddDays(1)), "a daily plan runs for its activation day");
        DateTimeOffset At(int month, int day) => new(month == 12 ? 2026 : 2027, month, day, 9, 0, 0, TimeSpan.Zero);
        check(!PlanRenewalReminder.IsDue(weekly, null, At(1, 4)) && PlanRenewalReminder.IsDue(weekly, null, At(1, 5)), "the reminder waits until the plan has ended");
        check(!PlanRenewalReminder.IsDue(weekly, At(1, 5), At(1, 11)) && PlanRenewalReminder.IsDue(weekly, At(1, 5), At(1, 12)) && PlanRenewalReminder.IsDue(weekly, At(12, 28), At(1, 5)), "the reminder repeats weekly and ignores reminders about an earlier plan");

        var clock = TimeProvider.System;
        Task<int> Reminders() => db.Notifications.CountAsync(x => x.UserId == client && x.Type == PlanRenewalReminder.NotificationType);
        var activation = await db.PlanActivations.SingleAsync(x => x.ClientId == client && x.ActiveTo == null); var activated = activation.ActiveFrom;
        var term = await PlanTerm.CurrentAsync(db, client);
        check(term is { Period: "weekly" } && term.Start == ClientLocalDate.From(activated) && await PlanRenewalReminder.AddDueAsync(db, clock, default) == 0, "a running plan has dates and no reminder");
        activation.AcceptedAt = activation.ActiveFrom = clock.GetUtcNow().AddDays(-8); await db.SaveChangesAsync();
        var plans = await new ClientService(db, clock).GetPlansAsync(client);
        check(plans.Term?.Ended(ClientLocalDate.Today) == true && plans.NutritionVersion is not null, "an ended plan is marked and stays readable");
        check(await PlanRenewalReminder.AddDueAsync(db, clock, default) == 1, "an ended plan produces one reminder"); await db.SaveChangesAsync();
        check(await Reminders() == 1 && await PlanRenewalReminder.AddDueAsync(db, clock, default) == 0, "the same reminder is not repeated every minute");
        var note = await db.Notifications.SingleAsync(x => x.UserId == client && x.Type == PlanRenewalReminder.NotificationType);
        note.CreatedAt = clock.GetUtcNow().AddDays(-7); activation.AcceptedAt = activation.ActiveFrom = clock.GetUtcNow().AddDays(-20); await db.SaveChangesAsync();
        check(await PlanRenewalReminder.AddDueAsync(db, clock, default) == 1, "the reminder returns a week later while nothing replaced the plan"); db.ChangeTracker.Clear();
        var request = await db.PlanRequests.Where(x => x.ClientId == client && x.Status == PlanRequestStatus.Superseded).FirstAsync();
        await db.PlanRequests.Where(x => x.Id == request.Id).ExecuteUpdateAsync(x => x.SetProperty(p => p.Status, PlanRequestStatus.PendingReview));
        check(await PlanRenewalReminder.AddDueAsync(db, clock, default) == 0, "a client whose next plan is under review is not reminded");
        await db.PlanRequests.Where(x => x.Id == request.Id).ExecuteUpdateAsync(x => x.SetProperty(p => p.Status, PlanRequestStatus.Superseded));
        await db.PlanActivations.Where(x => x.Id == activation.Id).ExecuteUpdateAsync(x => x.SetProperty(p => p.ActiveFrom, activated).SetProperty(p => p.AcceptedAt, activated));
        await db.Notifications.Where(x => x.UserId == client && x.Type == PlanRenewalReminder.NotificationType).ExecuteDeleteAsync();
        db.ChangeTracker.Clear();
    }
}
