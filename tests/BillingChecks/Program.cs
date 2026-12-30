using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
Check(BillingPolicy.Share(45m, "USD") == 15.75m, "Single-plan earnings");
Check(BillingPolicy.Share(69.99m, "USD") == 24.50m, "Premium earnings per specialist");
Check(BillingPolicy.Share(40.50m, "USD") == 14.18m, "Earnings use discounted payment and midpoint rounding");
Check(BillingPolicy.Share(7.091m, "JOD") == 2.482m, "JOD precision");
Console.WriteLine("Passed earnings calculation checks.");
BillingPdfChecks.CheckDurations();
if (args.Contains("--pdf")) await BillingPdfChecks.RenderAsync();
if (args.Contains("--monthly-pdf")) await MonthlyPdfChecks.RunAsync();
if (args.Contains("--client-pdf")) await ClientPaymentPdfChecks.RunAsync();
if (!args.Contains("--database")) return;

var contentRoot = Path.GetFullPath("LIFT");
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = contentRoot, EnvironmentName = "Development" });
builder.Configuration.AddUserSecrets(typeof(LiftDbContext).Assembly, optional: true);
await using var db = new LiftDbContext(new DbContextOptionsBuilder<LiftDbContext>()
    .UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")).Options);
var schema = new BillingSchema(builder.Environment);
await schema.EnsureAsync(db, default);
await using var tx = await db.Database.BeginTransactionAsync();
var now = DateTimeOffset.UtcNow;
var client = new LiftUser { Id = Guid.NewGuid(), FullName = "Synthetic billing check", Email = "billing-check@example.test", Role = "client", Status = "active", CreatedAt = now };
var specialist = new LiftUser { Id = Guid.NewGuid(), FullName = "Synthetic billing specialist", Email = Guid.NewGuid().ToString("N") + "@example.test", Role = "coach", Status = "active", CreatedAt = now };
db.Users.AddRange(client, specialist); await db.SaveChangesAsync();
db.ClientProfiles.Add(new ClientProfile { UserId = client.Id, UpdatedAt = now });
db.SpecialistProfiles.Add(new SpecialistProfile { UserId = specialist.Id, Specialty = "Synthetic", Capacity = 1, AcceptingNewClients = true, ApprovedAt = now });
await db.SaveChangesAsync();
var plan = await db.SubscriptionPlans.SingleAsync(x => x.Code == "ai_coach");
Check(plan.MonthlyPrice == 45m, "Updated single plan price");
Check(await db.SubscriptionPlans.Where(x => x.Code == "premium").Select(x => x.MonthlyPrice).SingleAsync() == 69.99m, "Updated Premium price");
var subscription = new Subscription { Id = Guid.NewGuid(), ClientId = client.Id, PlanId = plan.Id, Status = "active", StartsAt = now, EndsAt = now.AddMonths(1), PriceAtStart = 40.50m };
db.Subscriptions.Add(subscription); await db.SaveChangesAsync();
var payment = new LiftPayment { Id = Guid.NewGuid(), SubscriptionId = subscription.Id, Amount = 40.50m, Currency = "USD", Status = "succeeded", Provider = "paypal", ProviderPaymentId = "SYNTHETIC-ORDER", CreatedAt = now, CompletedAt = now };
db.Payments.Add(payment);
db.SubscriptionSpecialistSelections.Add(new SubscriptionSpecialistSelection { SubscriptionId = subscription.Id, SpecialistId = specialist.Id, SpecialistRole = "coach", SelectedAt = now });
await db.SaveChangesAsync();
var billing = new BillingService(db, schema);
await billing.RecordPaymentAsync(payment, subscription, "SYNTHETIC-CAPTURE", default);
await db.SaveChangesAsync();
await billing.RecordPaymentAsync(payment, subscription, "SYNTHETIC-CAPTURE", default);
await db.SaveChangesAsync();
Check(await db.BillingInvoices.CountAsync(x => x.PaymentId == payment.Id) == 1, "Exactly one invoice per payment");
var invoice = await db.BillingInvoices.SingleAsync(x => x.PaymentId == payment.Id);
Check(invoice.Amount == 40.50m && invoice.ClientName == client.FullName && invoice.IsSandbox, "Invoice snapshot");
Check(await db.SpecialistEarnings.Where(x => x.InvoiceId == invoice.Id).Select(x => x.Amount).SingleAsync() == 14.18m, "Saved earnings");
Check(await billing.GetInvoiceAsync(Guid.NewGuid(), invoice.Id, default) is null, "Invoice ownership enforcement");
var history = await billing.GetHistoryAsync(client.Id, 1, default);
Check(history.Payments.Count == 1 && history.Payments[0].InvoiceId == invoice.Id, "History query");
var earnings = await billing.GetEarningsAsync(specialist.Id, 1, default);
Check(earnings.Entries.Count == 1 && earnings.Totals["USD"] == 14.18m, "Specialist history and totals");
Check((await billing.GetEarningsAsync(Guid.NewGuid(), 1, default)).Entries.Count == 0, "Earnings ownership");
invoice.Amount = 1m;
try { await db.SaveChangesAsync(); throw new Exception("Invoice mutation accepted"); }
catch (InvalidOperationException) { db.Entry(invoice).Reload(); }
var email = await db.BillingEmails.SingleAsync(x => x.InvoiceId == invoice.Id);
Check(email.SentAt is null && email.Body.Contains("SANDBOX") && email.Body.Contains("40.50 USD"), "Queued receipt content");

// Exercise the durable sender with a fake SMTP sender and the same rolled-back database transaction.
db.ChangeTracker.Clear();
var sender = new FakeEmailSender();
var services = new ServiceCollection();
services.AddSingleton(db); services.AddSingleton(schema); services.AddSingleton<IEmailSender>(sender);
services.AddSingleton<IInvoicePdfService>(new InvoicePdfService(db, schema,
    new PlanPdfRenderer(builder.Configuration, NullLogger<PlanPdfRenderer>.Instance)));
using var provider = services.BuildServiceProvider();
var worker = new BillingEmailWorker(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<BillingEmailWorker>.Instance);
sender.Fail = true;
await worker.DeliverAsync(default);
db.ChangeTracker.Clear();
email = await db.BillingEmails.SingleAsync(x => x.InvoiceId == invoice.Id);
Check(email.SentAt is null && email.Attempts == 1 && email.NextAttemptAt > now && email.LastError is not null, "Failed email remains queued");
email.NextAttemptAt = now.AddMinutes(-1); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
sender.Fail = false;
await worker.DeliverAsync(default);
db.ChangeTracker.Clear();
Check(await db.BillingEmails.Where(x => x.InvoiceId == invoice.Id).Select(x => x.SentAt).SingleAsync() != null, "Retry succeeds");
var delivered = sender.Successes;
await worker.DeliverAsync(default);
Check(sender.Successes == delivered, "Sent email is not resent");
Check(sender.PdfAttachments > 0, "Invoice emails include a PDF attachment");
Check(await db.BillingEmails.Where(x => x.InvoiceId == invoice.Id).Select(x => x.PdfAttached).SingleAsync(), "Delivery record confirms PDF attachment");
var savedPdf = await db.BillingInvoicePdfs.SingleAsync(x => x.InvoiceId == invoice.Id);
Check(savedPdf.Content.AsSpan().StartsWith("%PDF-"u8), "Invoice PDF saved in database");
var cachedPdf = await provider.GetRequiredService<IInvoicePdfService>().GetOrCreateAsync(invoice, default);
Check(cachedPdf.SequenceEqual(savedPdf.Content), "Email attachment and downloaded PDF use the same saved bytes");
var historicalPayment = new LiftPayment { Id = Guid.NewGuid(), SubscriptionId = subscription.Id,
    Amount = 45m, Currency = "USD", Status = "succeeded", Provider = "paypal",
    CreatedAt = now.AddDays(-1), CompletedAt = now.AddDays(-1) };
db.Payments.Add(historicalPayment); await db.SaveChangesAsync();
await billing.RecordPaymentAsync(historicalPayment, subscription, "HISTORICAL-TEST-CAPTURE", default, recordEarnings: false);
await db.SaveChangesAsync();
var historicalInvoiceId = await db.BillingInvoices.Where(x => x.PaymentId == historicalPayment.Id).Select(x => x.Id).SingleAsync();
Check(!await db.SpecialistEarnings.AnyAsync(x => x.InvoiceId == historicalInvoiceId), "Historical receipt does not allocate retroactive earnings");
var subscriptionForHistory = await db.Subscriptions.SingleAsync(x => x.Id == subscription.Id);
subscriptionForHistory.StartsAt = now.AddDays(-65);
for (var paymentIndex = 0; paymentIndex < 26; paymentIndex++)
    db.Payments.Add(new LiftPayment { Id = Guid.NewGuid(), SubscriptionId = subscription.Id,
        Amount = 45m, Currency = "USD", Status = "failed", CreatedAt = now.AddMinutes(paymentIndex + 1), Provider = "paypal" });
await db.SaveChangesAsync();
var firstPage = await billing.GetHistoryAsync(client.Id, 1, default);
var secondPage = await billing.GetHistoryAsync(client.Id, 2, default);
Check(firstPage.Payments.Count == 25 && firstPage.HasMore && secondPage.Payments.Count == 3 && !secondPage.HasMore, "Full payment history pagination");
var completeHistory = await billing.GetHistoryAsync(client.Id, 1, default, includeAll: true);
Check(completeHistory.Payments.Count == 28 && !completeHistory.HasMore, "Client PDF data includes every page and historical transactions");
Check((await billing.GetHistoryAsync(Guid.NewGuid(), 1, default, includeAll: true)).Payments.Count == 0, "Client export enforces ownership");
Check(firstPage.SuccessfulPayments == 2 && firstPage.PaidTotals["USD"] == 85.50m, "Failed payments excluded from totals");
Check(firstPage.PaidDays == 65 && firstPage.Subscriptions.Count == 1, "Saved subscription dates feed membership duration");
Check((await billing.GetHistoryAsync(Guid.NewGuid(), 1, default)).Subscriptions.Count == 0, "Subscription history ownership");
var nutritionist = new LiftUser { Id = Guid.NewGuid(), FullName = "Synthetic finance nutritionist",
    Email = Guid.NewGuid().ToString("N") + "@example.test", Role = "nutritionist", Status = "active", CreatedAt = now };
db.Users.Add(nutritionist); await db.SaveChangesAsync();
db.SpecialistProfiles.Add(new SpecialistProfile { UserId = nutritionist.Id, Specialty = "Synthetic", Capacity = 1,
    AcceptingNewClients = true, ApprovedAt = now });
var premiumPlan = await db.SubscriptionPlans.SingleAsync(x => x.Code == "premium");
var premiumSubscription = new Subscription { Id = Guid.NewGuid(), ClientId = client.Id, PlanId = premiumPlan.Id,
    Status = "expired", StartsAt = now.AddMonths(-1), EndsAt = now, PriceAtStart = 69.99m };
db.Subscriptions.Add(premiumSubscription); await db.SaveChangesAsync();
var premiumPayment = new LiftPayment { Id = Guid.NewGuid(), SubscriptionId = premiumSubscription.Id,
    Amount = 69.99m, Currency = "USD", Provider = "paypal", Status = "succeeded",
    CreatedAt = now.AddMonths(-1), CompletedAt = now.AddMonths(-1) };
db.Payments.Add(premiumPayment);
db.SubscriptionSpecialistSelections.AddRange(
    new SubscriptionSpecialistSelection { SubscriptionId = premiumSubscription.Id, SpecialistId = specialist.Id, SpecialistRole = "coach", SelectedAt = now },
    new SubscriptionSpecialistSelection { SubscriptionId = premiumSubscription.Id, SpecialistId = nutritionist.Id, SpecialistRole = "nutritionist", SelectedAt = now });
await db.SaveChangesAsync();
await billing.RecordPaymentAsync(premiumPayment, premiumSubscription, "PREMIUM-TEST-CAPTURE", default);
await db.SaveChangesAsync();
var priorMonth = FinancePeriod.Key(now.AddMonths(-1));
var coachReport = await billing.GetEarningsAsync(specialist.Id, 1, default);
Check(coachReport.ByClient.Single().Amount == 38.68m && coachReport.ByClient.Single().Payments == 2, "Per-client earnings include single plan and premium");
Check(coachReport.Monthly.Count == 2 && coachReport.Entries.All(x => x.ClientId == client.Id), "Monthly grouping and client attribution");
var monthlyReport = await billing.GetEarningsAsync(specialist.Id, 1, default, priorMonth, client.Id);
Check(monthlyReport.Entries.Count == 1 && monthlyReport.Totals["USD"] == 24.50m, "Month and client filters");
Check((await billing.GetEarningsAsync(specialist.Id, 1, default, priorMonth, Guid.NewGuid())).Entries.Count == 0, "Unrelated client yields no data");
Check((await billing.GetEarningsAsync(nutritionist.Id, 1, default)).Totals["USD"] == 24.50m, "Nutritionist sees only their own share");
var finance = new FinancialReportsService(db, schema);
var adminReport = await finance.GetAdminAsync(null, 1, default);
Check(adminReport.Entries.Single(x => x.PaymentId == payment.Id).SiteShare == 26.32m, "Single plan site share uses paid amount minus recorded rounded earnings");
Check(adminReport.Entries.Single(x => x.PaymentId == premiumPayment.Id).SiteShare == 20.99m, "Premium site share reconciles both specialist shares");
Check(adminReport.Entries.Single(x => x.PaymentId == historicalPayment.Id).SiteShare is null, "Historical missing allocations are not called site revenue");
Check(adminReport.AllTimeTotals.All(x => x.Collected == x.SpecialistShares + x.SiteShare + x.Unallocated), "All admin totals reconcile");
Check((await finance.GetAdminAsync(priorMonth, 1, default)).Entries.Any(x => x.PaymentId == premiumPayment.Id), "Admin monthly filter");
Check(!adminReport.Entries.Any(x => x.PaidAt > now.AddMinutes(1)), "Failed payments excluded from admin reports");
Console.WriteLine("Passed financial reports: client/month filters, specialist isolation, Premium splits and admin reconciliation.");
for (var exportIndex = 0; exportIndex < 26; exportIndex++)
{
    var exportPayment = new LiftPayment { Id = Guid.NewGuid(), SubscriptionId = subscription.Id,
        Amount = 45m, Currency = "USD", Provider = "paypal", Status = "succeeded", CreatedAt = now, CompletedAt = now };
    db.Payments.Add(exportPayment); await db.SaveChangesAsync();
    await billing.RecordPaymentAsync(exportPayment, subscription, "EXPORT-TEST-" + exportIndex, default);
    await db.SaveChangesAsync();
}
var currentMonth = FinancePeriod.Key(now);
var exportEarnings = await billing.GetEarningsAsync(specialist.Id, 1, default, currentMonth, includeAll: true);
Check(exportEarnings.Entries.Count == 27 && !exportEarnings.HasMore, "Monthly earnings export includes all rows beyond page one");
Check((await billing.GetEarningsAsync(specialist.Id, 1, default, currentMonth)).Entries.Count == 25, "Website remains paginated");
var exportFinance = await finance.GetAdminAsync(currentMonth, 1, default, includeAll: true);
Check(exportFinance.Entries.Count(x => x.ClientName == client.FullName) == 28 && !exportFinance.HasMore, "Admin export includes all confirmed month payments");
Check(exportFinance.Totals.All(x => x.Collected == x.SpecialistShares + x.SiteShare + x.Unallocated), "Export totals reconcile");
Console.WriteLine("Passed monthly export data: complete month, no page truncation and reconciled totals.");
await tx.RollbackAsync();
Console.WriteLine("Invoice email sender configured: " + new GmailEmailSender(builder.Configuration).IsConfigured);
Console.WriteLine("Passed database checks: prices, invoice snapshot/ownership/immutability/idempotency, earnings, email failure/retry/no resend. Synthetic records rolled back; no emails or payments sent.");

sealed class FakeEmailSender : IEmailSender
{
    public bool IsConfigured => true;
    public bool Fail { get; set; }
    public int Successes { get; private set; }
    public int PdfAttachments { get; private set; }
    public Task SendAsync(string recipient, string subject, string text, IReadOnlyList<EmailAttachment> attachments,
        CancellationToken cancellationToken = default)
    {
        if (attachments.Count != 1 || attachments[0].ContentType != "application/pdf" ||
            !attachments[0].FileName.EndsWith(".pdf") || !attachments[0].Content.AsSpan().StartsWith("%PDF-"u8))
            throw new InvalidDataException("Missing or invalid PDF attachment");
        PdfAttachments++;
        return SendAsync(recipient, subject, text, cancellationToken);
    }
    public Task SendAsync(string recipient, string subject, string text, CancellationToken cancellationToken = default)
    {
        if (!recipient.EndsWith("@example.test")) throw new Exception("Unexpected recipient");
        if (Fail) throw new IOException("Synthetic SMTP failure");
        Successes++;
        return Task.CompletedTask;
    }
}
