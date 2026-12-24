using LIFT.Data;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class BillingEmailWorker(IServiceScopeFactory scopes, ILogger<BillingEmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await DeliverAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning("Billing email pass failed ({ErrorType}).", ex.GetType().Name); }
            try { if (!await timer.WaitForNextTickAsync(stoppingToken)) break; }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    public async Task DeliverAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        if (!sender.IsConfigured) return;
        var db = scope.ServiceProvider.GetRequiredService<LiftDbContext>();
        await scope.ServiceProvider.GetRequiredService<BillingSchema>().EnsureAsync(db, ct);
        var now = DateTimeOffset.UtcNow;
        var ids = await db.BillingEmails.AsNoTracking().Where(x => x.SentAt == null && x.NextAttemptAt <= now)
            .OrderBy(x => x.CreatedAt).Select(x => x.Id).Take(10).ToListAsync(ct);
        foreach (var id in ids)
        {
            // An atomic lease prevents concurrent workers sending the same email.
            var claimed = await db.BillingEmails.Where(x => x.Id == id && x.SentAt == null && x.NextAttemptAt <= now)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.NextAttemptAt, now.AddMinutes(5))
                    .SetProperty(x => x.Attempts, x => x.Attempts + 1), ct);
            if (claimed == 0) continue;
            var email = await db.BillingEmails.SingleAsync(x => x.Id == id, ct);
            try
            {
                if (email.InvoiceId is Guid invoiceId)
                {
                    var invoice = await db.BillingInvoices.AsNoTracking().SingleAsync(x => x.Id == invoiceId && x.ClientId == email.ClientId, ct);
                    var pdf = await scope.ServiceProvider.GetRequiredService<IInvoicePdfService>().GetOrCreateAsync(invoice, ct);
                    await sender.SendAsync(email.Recipient, email.Subject, email.Body,
                        [new EmailAttachment(invoice.Number + ".pdf", pdf, "application/pdf")], ct);
                    email.PdfAttached = true;
                }
                else await sender.SendAsync(email.Recipient, email.Subject, email.Body, ct);
                email.SentAt = DateTimeOffset.UtcNow;
                email.LastError = null;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                email.LastError = ex.GetType().Name;
                email.NextAttemptAt = DateTimeOffset.UtcNow.AddMinutes(Math.Min(60, Math.Pow(2, Math.Min(email.Attempts, 6))));
                logger.LogWarning("Billing email {EmailId} will be retried ({ErrorType}).", id, ex.GetType().Name);
            }
            await db.SaveChangesAsync(ct);
        }
    }
}
