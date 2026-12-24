using LIFT.Models;

namespace LIFT.Services;

public static class MembershipHistory
{
    public static DateTimeOffset AccessEnd(SubscriptionHistoryRow subscription, DateTimeOffset now)
    {
        if (subscription.Status is not ("active" or "cancelled" or "expired")) return subscription.StartsAt;
        var end = subscription.EndsAt ?? (subscription.Status == "active" ? now : subscription.StartsAt);
        return end > now ? now : end;
    }

    public static MembershipDuration Duration(SubscriptionHistoryRow subscription, DateTimeOffset now)
        => Between(subscription.StartsAt, AccessEnd(subscription, now));

    public static MembershipDuration Between(DateTimeOffset start, DateTimeOffset end)
    {
        start = start.ToUniversalTime(); end = end.ToUniversalTime();
        if (end <= start) return new(0, 0);
        var months = (end.Year - start.Year) * 12 + end.Month - start.Month;
        if (start.AddMonths(months) > end) months--;
        return new(months, (end - start.AddMonths(months)).Days);
    }

    // Merge overlapping activations so upgrades cannot count the same membership day twice.
    public static int PaidDays(IEnumerable<SubscriptionHistoryRow> subscriptions, DateTimeOffset now)
    {
        var intervals = subscriptions.Where(x => x.PlanCode != "free")
            .Select(x => (Start: x.StartsAt, End: AccessEnd(x, now)))
            .Where(x => x.End > x.Start).OrderBy(x => x.Start).ToList();
        if (intervals.Count == 0) return 0;
        var start = intervals[0].Start; var end = intervals[0].End; var elapsed = TimeSpan.Zero;
        foreach (var interval in intervals.Skip(1))
        {
            if (interval.Start <= end) { if (interval.End > end) end = interval.End; }
            else { elapsed += end - start; start = interval.Start; end = interval.End; }
        }
        return (int)(elapsed + (end - start)).TotalDays;
    }
}
