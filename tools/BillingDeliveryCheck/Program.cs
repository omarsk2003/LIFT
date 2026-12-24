using LIFT.Data;
using LIFT.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions {
    ContentRootPath = Path.GetFullPath("LIFT"), EnvironmentName = "Development" });
builder.Configuration.AddUserSecrets(typeof(LiftDbContext).Assembly, optional: true);
var sender = new GmailEmailSender(builder.Configuration);
Console.WriteLine($"GmailConfigured={sender.IsConfigured}");
if (!sender.IsConfigured) return;
var recipient = builder.Configuration["Email:Gmail:Address"]!.Trim();
Console.WriteLine("Recipient=Configured Gmail sender account (self-test)");
await using var db = new LiftDbContext(new DbContextOptionsBuilder<LiftDbContext>()
    .UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")).Options);
var schema = new BillingSchema(builder.Environment);
await schema.EnsureAsync(db, default);
var client = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Email == recipient && x.Role == "client");
Console.WriteLine($"MatchingClient={client is not null}");
if (client is null) return;
Console.WriteLine($"SavedInvoices={await db.BillingInvoices.CountAsync(x => x.ClientId == client.Id)}");
Console.WriteLine($"ConfirmedPayments={await (from p in db.Payments join s in db.Subscriptions on p.SubscriptionId equals s.Id where s.ClientId == client.Id && p.Status == "succeeded" select p.Id).CountAsync()}");
if (args.Contains("--prepare"))
{
    await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    var payment = await (from p in db.Payments join s in db.Subscriptions on p.SubscriptionId equals s.Id
        where s.ClientId == client.Id && p.Provider == "paypal" && p.Status == "succeeded" && p.CompletedAt != null
        orderby p.CompletedAt descending select p).FirstOrDefaultAsync()
        ?? throw new InvalidOperationException("No confirmed PayPal payment; no records created.");
    var captureEvent = await db.PaymentEvents.AsNoTracking().Where(x => x.PaymentId == payment.Id &&
        x.Provider == "paypal" && x.ProviderEventId.StartsWith("capture:")).Select(x => x.ProviderEventId).FirstOrDefaultAsync()
        ?? throw new InvalidOperationException("No stored capture verification; no records created.");
    var subscription = await db.Subscriptions.SingleAsync(x => x.Id == payment.SubscriptionId);
    await new BillingService(db, schema).RecordPaymentAsync(payment, subscription,
        captureEvent["capture:".Length..], default, recordEarnings: false);
    await db.SaveChangesAsync();
    await tx.CommitAsync();
    Console.WriteLine("Historical receipt saved; payment/subscription and specialist earnings unchanged.");
}
var invoice = await db.BillingInvoices.AsNoTracking().Where(x => x.ClientId == client.Id)
    .OrderByDescending(x => x.IssuedAt).FirstOrDefaultAsync();
if (invoice is not null)
{
    var email = await db.BillingEmails.SingleOrDefaultAsync(x => x.InvoiceId == invoice.Id);
    if (args.Contains("--pdf") || args.Contains("--send-pdf"))
    {
        var pdfService = new InvoicePdfService(db, schema,
            new PlanPdfRenderer(builder.Configuration, NullLogger<PlanPdfRenderer>.Instance));
        var bytes = await pdfService.GetOrCreateAsync(invoice, default);
        Directory.CreateDirectory("output/pdf");
        await File.WriteAllBytesAsync("output/pdf/my-invoice.pdf", bytes);
        Console.WriteLine($"PdfSavedInDatabase=True; PdfBytes={bytes.Length}");
        if (args.Contains("--send-pdf") && email is not null && !email.PdfAttached)
        {
            if (!string.Equals(invoice.ClientEmail, recipient, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Self-test recipient mismatch; no email sent.");
            await sender.SendAsync(recipient, email.Subject, email.Body,
                [new EmailAttachment(invoice.Number + ".pdf", bytes, "application/pdf")]);
            email.PdfAttached = true; email.SentAt = DateTimeOffset.UtcNow;
            email.Attempts++; email.LastError = null;
            await db.SaveChangesAsync();
            Console.WriteLine("PDF email accepted by Gmail SMTP; delivery record updated.");
        }
    }
    Console.WriteLine($"InvoiceUrl=https://localhost:7253/Client/Invoice/{invoice.Id}");
    Console.WriteLine($"InvoiceSaved=True; Sandbox={invoice.IsSandbox}; Amount={invoice.Amount:0.00} {invoice.Currency}");
    Console.WriteLine($"EmailSent={email?.SentAt is not null}; Attempts={email?.Attempts}; LastError={email?.LastError ?? "none"}");
    Console.WriteLine($"PdfAttached={email?.PdfAttached}");
    if (email?.SentAt is not null) Console.WriteLine($"SentAtUtc={email.SentAt:O}");
    var billing = await new BillingService(db, schema).GetHistoryAsync(client.Id, 1, default);
    Console.WriteLine($"VisibleInBillingHistory={billing.Payments.Any(x => x.InvoiceId == invoice.Id)}");
    Console.WriteLine($"SubscriptionPeriods={billing.Subscriptions.Count}; PaidDays={billing.PaidDays}; ConfirmedPaymentsInHistory={billing.SuccessfulPayments}");
}
