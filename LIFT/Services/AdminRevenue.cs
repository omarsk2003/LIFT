using LIFT.Models;

namespace LIFT.Services;

public sealed record RevenuePayment(decimal Amount, string Currency, string Status, DateTimeOffset? CompletedAt, Guid? SubscriptionId = null);
public sealed record RevenueSubscription(Guid Id, decimal Amount, string Currency, string Status, DateTimeOffset StartsAt, string PlanCode);

public static class AdminRevenue
{
    // Reporting rate (midpoint of CBJ's 0.708/0.710 USD quotes), not a settlement rate.
    public const decimal UsdToJod = 0.709m;

    public static IReadOnlyList<AdminMonthlyRevenueVm> ForDisplay(IReadOnlyList<AdminMonthlyRevenueVm> source)
    {
        var result = new List<AdminMonthlyRevenueVm>();
        foreach (var period in source.GroupBy(x => (x.Year, x.Month)))
        {
            var usd = period.SingleOrDefault(x => x.Currency == "USD");
            var jod = period.SingleOrDefault(x => x.Currency == "JOD");
            var days = DateTime.DaysInMonth(period.Key.Year, period.Key.Month);
            // Convert the same underlying entries. Never round individual transactions or
            // days here: presentation rounds once, while annual totals retain full precision.
            var dollars = Enumerable.Range(0, days).Select(day =>
                (usd?.Daily[day] ?? 0m) + (jod?.Daily[day] ?? 0m) / UsdToJod).ToArray();
            var dinars = dollars.Select(amount => amount * UsdToJod).ToArray();
            result.Add(new(period.Key.Year, period.Key.Month, dollars.Sum(), "USD", dollars));
            result.Add(new(period.Key.Year, period.Key.Month, dinars.Sum(), "JOD", dinars));
            result.AddRange(period.Where(x => x.Currency is not ("USD" or "JOD")));
        }
        return result;
    }

    // Dashboard assumption only: never alter gateway payment or subscription states.
    public static IReadOnlyList<AdminMonthlyRevenueVm> FromSubscriptions(IEnumerable<RevenueSubscription> subscriptions, IEnumerable<RevenuePayment> payments, DateTimeOffset now)
    {
        var confirmed = payments.Where(p => p.Status == "succeeded" && p.CompletedAt.HasValue && p.CompletedAt <= now).ToList();
        var recorded = confirmed.Where(p => p.SubscriptionId.HasValue).Select(p => p.SubscriptionId!.Value).ToHashSet();
        var assumed = subscriptions.Where(s => s.PlanCode != "free" && s.Amount > 0 && s.StartsAt <= now &&
            (s.Status is "active" or "pending" or "expired") && !recorded.Contains(s.Id))
            .Select(s => new RevenuePayment(s.Amount, s.Currency, "succeeded", s.StartsAt, s.Id));
        return Calculate(confirmed.Concat(assumed), now);
    }

    public static IReadOnlyList<AdminMonthlyRevenueVm> Calculate(IEnumerable<RevenuePayment> payments, DateTimeOffset now)
    {
        now = now.ToUniversalTime();
        var paid = payments.Where(p => p.Status == "succeeded" && p.CompletedAt.HasValue && p.CompletedAt <= now)
            .Select(p => new { p.Amount, Currency = p.Currency.ToUpperInvariant(), Date = p.CompletedAt!.Value.UtcDateTime }).ToList();
        var firstYear = paid.Count == 0 ? now.Year : Math.Min(now.Year, paid.Min(p => p.Date.Year));
        var currencies = paid.Select(p => p.Currency).Append("USD").Append("JOD").Distinct().OrderBy(c => c).ToArray();
        var totals = paid.GroupBy(p => (p.Currency, p.Date.Year, p.Date.Month, p.Date.Day))
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));
        var result = new List<AdminMonthlyRevenueVm>();
        foreach (var currency in currencies)
        for (var year = firstYear; year <= now.Year; year++)
        for (var month = 1; month <= 12; month++)
        {
            var daily = Enumerable.Range(1, DateTime.DaysInMonth(year, month))
                .Select(day => totals.GetValueOrDefault((currency, year, month, day))).ToList();
            result.Add(new(year, month, daily.Sum(), currency, daily));
        }
        return result;
    }
}
