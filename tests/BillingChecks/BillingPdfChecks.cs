using LIFT.Models;
using LIFT.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using MimeKit;
using UglyToad.PdfPig;

static class BillingPdfChecks
{
    static void Check(bool condition, string description) { if (!condition) throw new Exception(description); }

    public static void CheckDurations()
    {
        var now = new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero);
        SubscriptionHistoryRow Row(string status, DateTimeOffset start, DateTimeOffset? end, string code = "premium") =>
            new(Guid.NewGuid(), "Plan", code, status, start, end, 69.99m, "USD");
        Check(MembershipHistory.Duration(Row("active", now.AddMonths(-2).AddDays(-3), now.AddMonths(1)), now) == new MembershipDuration(2, 3), "Active duration excludes future entitlement");
        Check(MembershipHistory.PaidDays([Row("pending", now.AddMonths(-2), now)], now) == 0, "Pending plans add no membership time");
        Check(MembershipHistory.PaidDays([Row("active", now.AddDays(-60), now, "free")], now) == 0, "Free plans excluded from paid time");
        Check(MembershipHistory.PaidDays([Row("cancelled", now.AddDays(-40), now.AddDays(-20)), Row("active", now.AddDays(-30), now.AddMonths(1))], now) == 40, "Overlapping upgrades are not counted twice");
        Check(MembershipHistory.PaidDays([Row("expired", now.AddDays(-60), now.AddDays(-45)), Row("cancelled", now.AddDays(-20), now.AddDays(-5))], now) == 30, "Gaps excluded from membership time");
        Check(MembershipHistory.Between(new(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), new(2026, 2, 28, 0, 0, 0, TimeSpan.Zero)) == new MembershipDuration(1, 0), "Month-end calendar duration");
        Console.WriteLine("Passed membership duration checks: months/days, future time, pending/free plans, overlaps and gaps.");
    }

    public static async Task RenderAsync()
    {
        var invoice = new BillingInvoice { Id = Guid.NewGuid(), Number = "LIFT-20261221-0123456789abcdef0123456789abcdef",
            ClientName = "أحمد محمد عبدالله / Ahmad Mohammad", ClientEmail = "ahmad@example.test",
            PlanName = "Premium - كوتش وأخصائي تغذية", Amount = 69.99m, Currency = "USD", Provider = "paypal",
            TransactionReference = "TEST-CAPTURE-0123456789", IssuedAt = new(2026, 12, 21, 16, 0, 0, TimeSpan.Zero), IsSandbox = true };
        var unsafeInvoice = new BillingInvoice { ClientName = "<script>alert(1)</script>", PlanName = "<img src='https://example.test'>" };
        var html = InvoicePdfService.BuildHtml(unsafeInvoice);
        Check(!html.Contains("<script>") && !html.Contains("<img src="), "Invoice HTML encodes customer input");
        var renderer = new PlanPdfRenderer(new ConfigurationBuilder().Build(), NullLogger<PlanPdfRenderer>.Instance);
        var bytes = await renderer.RenderHtmlAsync(InvoicePdfService.BuildHtml(invoice), default);
        Directory.CreateDirectory("output/pdf");
        await File.WriteAllBytesAsync("output/pdf/invoice-preview.pdf", bytes);
        using var pdf = PdfDocument.Open(bytes);
        Check(pdf.NumberOfPages == 1, "Invoice fits one A4 page");
        var text = string.Join(" ", pdf.GetPages().Select(x => x.Text));
        Check(text.Contains("69.99") && text.Contains("SANDBOX") && text.Contains("TEST-CAPTURE-0123456789"), "Invoice PDF contains payment details");
        var message = GmailEmailSender.BuildMessage("sender@example.test", "buyer@example.test", "Invoice", "Attached",
            [new EmailAttachment(invoice.Number + ".pdf", bytes, "application/pdf")]);
        using var stream = new MemoryStream(); message.WriteTo(stream); stream.Position = 0;
        using var reopened = MimeMessage.Load(stream);
        var attachment = reopened.Attachments.OfType<MimePart>().Single();
        using var decoded = new MemoryStream(); (attachment.Content ?? throw new Exception("Missing attachment data")).DecodeTo(decoded);
        Check(attachment.ContentType.MimeType == "application/pdf" && decoded.ToArray().SequenceEqual(bytes), "MIME attachment round trip");
        Console.WriteLine("Passed PDF and MIME checks; preview saved to output/pdf/invoice-preview.pdf.");
    }
}
