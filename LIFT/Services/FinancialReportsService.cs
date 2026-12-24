using System.Globalization;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public static class FinancePeriod
{
    public static string Key(DateTimeOffset date) => date.UtcDateTime.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public static string? Normalize(string? month) => DateTime.TryParseExact(month, "yyyy-MM",
        CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed.ToString("yyyy-MM", CultureInfo.InvariantCulture) : null;
}

public sealed class FinancialReportsService(LiftDbContext db, BillingSchema schema)
{
    public async Task<AdminFinanceVm> GetAdminAsync(string? month, int page, CancellationToken ct, bool includeAll = false)
    {
        await schema.EnsureAsync(db, ct);
        var payments = await (from p in db.Payments.AsNoTracking()
            join s in db.Subscriptions.AsNoTracking() on p.SubscriptionId equals s.Id
            join u in db.Users.AsNoTracking() on s.ClientId equals u.Id
            join plan in db.SubscriptionPlans.AsNoTracking() on s.PlanId equals plan.Id
            join i in db.BillingInvoices.AsNoTracking() on p.Id equals i.PaymentId into invoices
            from invoice in invoices.DefaultIfEmpty()
            where p.Status == "succeeded" && p.CompletedAt != null
            orderby p.CompletedAt descending, p.Id
            select new { p.Id, p.SubscriptionId, PaidAt = p.CompletedAt!.Value,
                ClientName = invoice == null ? u.FullName : invoice.ClientName,
                PlanName = invoice == null ? plan.Name : invoice.PlanName, plan.Code,
                p.Amount, p.Currency, p.Provider, InvoiceId = invoice == null ? (Guid?)null : invoice.Id,
                InvoiceNumber = invoice == null ? null : invoice.Number }).ToListAsync(ct);
        var earnings = await (from e in db.SpecialistEarnings.AsNoTracking()
            join u in db.Users.AsNoTracking() on e.SpecialistId equals u.Id
            select new { e.InvoiceId, e.SpecialistRole, e.SharePercent, e.Amount, u.FullName }).ToListAsync(ct);
        var allocationLookup = earnings.ToLookup(x => x.InvoiceId);
        var rows = payments.Select(p =>
        {
            var shares = p.InvoiceId.HasValue ? allocationLookup[p.InvoiceId.Value].ToList() : [];
            var amount = shares.Sum(x => x.Amount);
            var expectedRoles = p.Code switch { "premium" => new[] { "coach", "nutritionist" },
                "ai_coach" => ["coach"], "ai_nutritionist" => ["nutritionist"], _ => Array.Empty<string>() };
            var allocated = expectedRoles.Length > 0 && shares.Count == expectedRoles.Length &&
                expectedRoles.All(role => shares.Any(x => x.SpecialistRole == role)) && amount <= p.Amount;
            var details = string.Join("; ", shares.Select(x => FormattableString.Invariant(
                $"{x.SpecialistRole}: {x.FullName} - {x.Amount:0.00#} {p.Currency} ({x.SharePercent:0.##}%)")));
            return new AdminFinanceRow(p.Id, p.SubscriptionId, p.PaidAt, p.ClientName, p.PlanName,
                p.Amount, p.Currency, p.Provider, p.InvoiceNumber, amount,
                allocated ? p.Amount - amount : null, details);
        }).ToList();
        month = FinancePeriod.Normalize(month);
        var filtered = rows.Where(x => month == null || FinancePeriod.Key(x.PaidAt) == month).ToList();
        page = Math.Clamp(page, 1, 100000);
        return new(includeAll ? filtered : filtered.Skip((page - 1) * 25).Take(25).ToList(), Totals(filtered), Totals(rows),
            month, page, !includeAll && filtered.Count > page * 25);
    }

    private static List<AdminFinanceTotal> Totals(IEnumerable<AdminFinanceRow> rows) => rows.GroupBy(x => x.Currency)
        .OrderBy(x => x.Key).Select(g => new AdminFinanceTotal(g.Key, g.Count(), g.Sum(x => x.Amount),
            g.Sum(x => x.SpecialistShares), g.Sum(x => x.SiteShare ?? 0),
            g.Where(x => x.SiteShare == null).Sum(x => x.Amount - x.SpecialistShares))).ToList();
}
