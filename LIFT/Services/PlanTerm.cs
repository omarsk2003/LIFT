using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

/// <summary>How long an accepted plan runs, in Amman days counted from the day it was activated. A finished plan stays readable until a new one replaces it.</summary>
public sealed record PlanTerm(Guid ClientId, Guid RequestId, string Period, DateOnly Start)
{
    public DateOnly LastDay => Start.AddDays(Period == "daily" ? 0 : 6);
    public bool Ended(DateOnly today) => today > LastDay;
    public int DaysLeft(DateOnly today) => Math.Max(0, LastDay.DayNumber - today.DayNumber + 1);

    public static async Task<List<PlanTerm>> ActiveAsync(LiftDbContext db, Guid? clientId, CancellationToken ct)
    {
        if (await db.Database.SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID('dbo.PlanActivations','U') IS NULL THEN 0 ELSE 1 END AS [Value]").SingleAsync(ct) == 0) return [];
        var rows = await (from activation in db.PlanActivations.AsNoTracking()
                          join request in db.PlanRequests.AsNoTracking() on activation.RequestId equals request.Id
                          where activation.ActiveTo == null && !activation.IsLegacy && activation.AcceptedAt != null &&
                              (clientId == null || activation.ClientId == clientId) &&
                              (request.Status == PlanRequestStatus.Active || request.Status == PlanRequestStatus.NeedsReview)
                          select new { activation.ClientId, activation.RequestId, request.Period, activation.ActiveFrom }).ToListAsync(ct);
        return rows.Select(x => new PlanTerm(x.ClientId, x.RequestId, x.Period == "daily" ? "daily" : "weekly", ClientLocalDate.From(x.ActiveFrom))).ToList();
    }

    public static async Task<PlanTerm?> CurrentAsync(LiftDbContext db, Guid clientId, CancellationToken ct = default) =>
        (await ActiveAsync(db, clientId, ct)).SingleOrDefault();
}

/// <summary>Reminds a client to ask for the next plan: once when the plan ends, then weekly while nothing replaces it.</summary>
public static class PlanRenewalReminder
{
    public const string NotificationType = "plan_renewal";
    public const string TargetUrl = "/Client/AiAssistant?newChat=true#new-plan";

    public static bool IsDue(PlanTerm term, DateTimeOffset? lastReminder, DateTimeOffset now)
    {
        var today = ClientLocalDate.From(now);
        if (!term.Ended(today)) return false;
        // A reminder about an earlier plan does not count for this one.
        return lastReminder is not { } last || ClientLocalDate.From(last) <= term.LastDay || ClientLocalDate.From(last).AddDays(7) <= today;
    }

    /// <summary>Adds the reminders that are due. The caller saves them in its transaction.</summary>
    public static async Task<int> AddDueAsync(LiftDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var ended = (await PlanTerm.ActiveAsync(db, null, ct)).Where(x => x.Ended(ClientLocalDate.From(now))).ToArray();
        if (ended.Length == 0) return 0;
        var ids = ended.Select(x => x.ClientId).ToArray();
        var last = await db.Notifications.AsNoTracking().Where(x => ids.Contains(x.UserId) && x.Type == NotificationType)
            .GroupBy(x => x.UserId).Select(x => new { x.Key, At = x.Max(n => n.CreatedAt) }).ToDictionaryAsync(x => x.Key, x => x.At, ct);
        var access = new PlanWorkflowAccess(db, clock);
        var added = 0;
        foreach (var term in ended.Where(x => IsDue(x, last.TryGetValue(x.ClientId, out var at) ? at : null, now)))
        {
            // Nobody is asked for a plan that is already on its way, or that the membership does not include.
            if (await db.PlanRequests.AnyAsync(x => x.ClientId == term.ClientId && !x.IsLegacy && (x.Status == PlanRequestStatus.Generating || x.Status == PlanRequestStatus.PendingReview ||
                    x.Status == PlanRequestStatus.Ready || x.Status == PlanRequestStatus.AwaitingInformation || x.Status == PlanRequestStatus.ChangesRequired), ct) ||
                await access.GetAsync(term.ClientId, ct) is null) continue;
            db.Notifications.Add(new LiftNotification { Id = Guid.NewGuid(), UserId = term.ClientId, Type = NotificationType,
                Title = term.Period == "daily" ? "Lifty: your daily plan has ended" : "Lifty: your weekly plan has ended",
                Body = "Ask me for your next plan. I will use your profile and your latest progress, and your specialist reviews it.",
                TargetUrl = TargetUrl, CreatedAt = now });
            added++;
        }
        return added;
    }
}
