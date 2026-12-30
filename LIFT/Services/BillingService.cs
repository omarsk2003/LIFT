using System.Globalization;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public static class BillingPolicy
{
    public const decimal SpecialistSharePercent = 35m;
    public static decimal Share(decimal paidAmount, string currency) =>
        decimal.Round(paidAmount * SpecialistSharePercent / 100m, currency == "JOD" ? 3 : 2,
            MidpointRounding.AwayFromZero);

    public static string Receipt(BillingInvoice invoice) => FormattableString.Invariant($"""
        LIFT — Payment receipt / invoice
        Invoice: {invoice.Number}
        Issued (UTC): {invoice.IssuedAt.UtcDateTime:yyyy-MM-dd HH:mm}
        Customer: {invoice.ClientName}
        Email: {invoice.ClientEmail}
        Plan: {invoice.PlanName}
        Payment method: {invoice.Provider}
        Transaction: {invoice.TransactionReference}
        Total paid: {invoice.Amount:0.00#} {invoice.Currency}
        Status: Payment confirmed
        {(invoice.IsSandbox ? "SANDBOX — Test funds only. No real money was charged." : "")}

        A copy is saved in your LIFT account under Billing & invoices.
        Subscription cancellation does not refund a completed payment.
        """);
}

public sealed class BillingService(LiftDbContext db, BillingSchema schema)
{
    public Task EnsureAsync(CancellationToken ct) => schema.EnsureAsync(db, ct);

    // Called in the payment transaction, so receipt, earnings and queued email commit together.
    public async Task RecordPaymentAsync(LiftPayment payment, Subscription subscription,
        string captureReference, CancellationToken ct, bool recordEarnings = true)
    {
        if (payment.Status != "succeeded") throw new InvalidOperationException("Only confirmed payments can be invoiced.");
        if (await db.BillingInvoices.AnyAsync(x => x.PaymentId == payment.Id, ct)) return;
        var client = await db.Users.AsNoTracking().SingleAsync(x => x.Id == subscription.ClientId, ct);
        var plan = await db.SubscriptionPlans.AsNoTracking().SingleAsync(x => x.Id == subscription.PlanId, ct);
        var now = payment.CompletedAt ?? DateTimeOffset.UtcNow;
        var invoice = new BillingInvoice { Id = Guid.NewGuid(), PaymentId = payment.Id,
            ClientId = client.Id, Number = $"LIFT-{now:yyyyMMdd}-{payment.Id:N}", ClientName = client.FullName,
            ClientEmail = client.Email, PlanName = plan.Name, Provider = payment.Provider,
            TransactionReference = captureReference, Amount = payment.Amount, Currency = payment.Currency,
            IsSandbox = true, IssuedAt = now };
        db.BillingInvoices.Add(invoice);
        // Persist principal first; SQL foreign keys protect both the email and earnings records.
        await db.SaveChangesAsync(ct);
        var choices = await db.SubscriptionSpecialistSelections.AsNoTracking()
            .Where(x => x.SubscriptionId == subscription.Id).ToListAsync(ct);
        foreach (var choice in choices)
        {
            if (!recordEarnings) break; // Historical receipts must not allocate new commissions retroactively.
            db.SpecialistEarnings.Add(new SpecialistEarning { Id = Guid.NewGuid(), InvoiceId = invoice.Id,
                SpecialistId = choice.SpecialistId, SpecialistRole = choice.SpecialistRole,
                SharePercent = BillingPolicy.SpecialistSharePercent,
                Amount = BillingPolicy.Share(payment.Amount, payment.Currency), Currency = payment.Currency,
                EarnedAt = now });
        }
        QueueEmail(client.Id, client.Email, $"LIFT Sandbox receipt — {invoice.Number}", BillingPolicy.Receipt(invoice), invoice.Id);
        db.Notifications.Add(new LiftNotification { Id = Guid.NewGuid(), UserId = client.Id,
            Type = "billing", Title = "Payment receipt saved", Body = "Your receipt is available in Billing & invoices.",
            TargetUrl = "/Client/Invoice/" + invoice.Id, CreatedAt = now });
    }

    public async Task QueueCancellationAsync(Guid clientId, string planName, CancellationToken ct)
    {
        var client = await db.Users.AsNoTracking().SingleAsync(x => x.Id == clientId, ct);
        QueueEmail(clientId, client.Email, "LIFT — Subscription cancelled",
            $"Hello {client.FullName},\n\nYour {planName} subscription was cancelled at {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm} UTC.\nYou are now on the Free plan. Previous invoices remain available in Billing & invoices.\nThis cancellation does not refund previous payments.");
    }

    private void QueueEmail(Guid clientId, string recipient, string subject, string body, Guid? invoiceId = null)
    {
        var now = DateTimeOffset.UtcNow;
        db.BillingEmails.Add(new BillingEmail { Id = Guid.NewGuid(), ClientId = clientId, InvoiceId = invoiceId,
            Recipient = recipient, Subject = subject, Body = body, CreatedAt = now, NextAttemptAt = now });
    }

    public async Task<ClientBillingVm> GetHistoryAsync(Guid clientId, int page, CancellationToken ct, int subscriptionPage = 1, bool includeAll = false)
    {
        await EnsureAsync(ct);
        page = Math.Clamp(page, 1, 100000);
        var query = (from p in db.Payments.AsNoTracking()
            join s in db.Subscriptions.AsNoTracking() on p.SubscriptionId equals s.Id
            join plan in db.SubscriptionPlans.AsNoTracking() on s.PlanId equals plan.Id
            join i in db.BillingInvoices.AsNoTracking() on p.Id equals i.PaymentId into invoices
            from invoice in invoices.DefaultIfEmpty()
            where s.ClientId == clientId
            orderby p.CreatedAt descending, p.Id
            select new ClientPaymentRow(p.Id, p.CreatedAt, p.Amount, p.Currency, p.Provider, p.Status,
                invoice == null ? plan.Name : invoice.PlanName, invoice == null ? null : invoice.Id,
                invoice == null ? null : invoice.Number,
                invoice == null ? null : db.BillingEmails.Where(e => e.InvoiceId == invoice.Id).Select(e => e.SentAt).FirstOrDefault(),
                invoice == null ? p.ProviderPaymentId : invoice.TransactionReference, p.CompletedAt));
        var rows = await (includeAll ? query : query.Skip((page - 1) * 25).Take(26)).ToListAsync(ct);
        var subscriptions = await (from s in db.Subscriptions.AsNoTracking()
            join plan in db.SubscriptionPlans.AsNoTracking() on s.PlanId equals plan.Id
            where s.ClientId == clientId
            orderby s.StartsAt descending, s.Id
            select new SubscriptionHistoryRow(s.Id, plan.Name, plan.Code, s.Status, s.StartsAt, s.EndsAt, s.PriceAtStart, s.Currency))
            .ToListAsync(ct);
        var confirmed = from p in db.Payments.AsNoTracking()
            join s in db.Subscriptions.AsNoTracking() on p.SubscriptionId equals s.Id
            where s.ClientId == clientId && p.Status == "succeeded"
            select new { p.Amount, p.Currency };
        var totals = await confirmed.GroupBy(x => x.Currency).Select(g => new { Currency = g.Key, Total = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.Currency, x => x.Total, ct);
        var now = DateTimeOffset.UtcNow;
        var days = MembershipHistory.PaidDays(subscriptions, now);
        subscriptionPage = Math.Clamp(subscriptionPage, 1, 100000);
        return new(includeAll ? rows : rows.Take(25).ToList(), page, !includeAll && rows.Count > 25,
            subscriptions.Skip((subscriptionPage - 1) * 25).Take(25).ToList(), subscriptionPage,
            subscriptions.Count > subscriptionPage * 25, days, decimal.Round(days / 30m, 1),
            await confirmed.CountAsync(ct), totals, now);
    }

    public async Task<BillingInvoice?> GetInvoiceAsync(Guid clientId, Guid id, CancellationToken ct)
    {
        await EnsureAsync(ct);
        return await db.BillingInvoices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.ClientId == clientId, ct);
    }

    public async Task<SpecialistEarningsVm> GetEarningsAsync(Guid specialistId, int page, CancellationToken ct,
        string? month = null, Guid? clientId = null, bool includeAll = false)
    {
        await EnsureAsync(ct);
        page = Math.Clamp(page, 1, 100000);
        var all = await (from e in db.SpecialistEarnings.AsNoTracking()
            join i in db.BillingInvoices.AsNoTracking() on e.InvoiceId equals i.Id
            where e.SpecialistId == specialistId
            orderby e.EarnedAt descending, e.Id
            select new SpecialistEarningRow(i.Number, i.PlanName, e.EarnedAt, i.Amount,
                e.SharePercent, e.Amount, e.Currency, i.IsSandbox, i.ClientId, i.ClientName)).ToListAsync(ct);
        month = FinancePeriod.Normalize(month);
        var clients = all.GroupBy(x => x.ClientId).Select(x => new EarningsClient(x.Key, x.First().ClientName))
            .OrderBy(x => x.Name).ToList();
        var filtered = all.Where(x => (month == null || FinancePeriod.Key(x.EarnedAt) == month) &&
            (!clientId.HasValue || x.ClientId == clientId)).ToList();
        var totals = filtered.GroupBy(x => x.Currency).ToDictionary(x => x.Key, x => x.Sum(e => e.Amount));
        var monthly = filtered.GroupBy(x => new { Month = FinancePeriod.Key(x.EarnedAt), x.Currency })
            .OrderByDescending(x => x.Key.Month).ThenBy(x => x.Key.Currency)
            .Select(x => new EarningsGroup(x.Key.Month, x.Key.Currency, x.Count(), x.Sum(e => e.Amount))).ToList();
        var byClient = filtered.GroupBy(x => new { x.ClientId, x.Currency }).Select(x =>
            new EarningsGroup(x.First().ClientName, x.Key.Currency, x.Count(), x.Sum(e => e.Amount)))
            .OrderBy(x => x.Label).ToList();
        return new(includeAll ? filtered : filtered.Skip((page - 1) * 25).Take(25).ToList(), totals, page, !includeAll && filtered.Count > page * 25,
            monthly, byClient, clients, month, clientId);
    }
}
