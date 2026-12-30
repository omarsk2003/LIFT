using LIFT.Models;
using LIFT.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using UglyToad.PdfPig;

static class ClientPaymentPdfChecks
{
    public static async Task RunAsync()
    {
        var now = DateTimeOffset.UtcNow;
        var payments = Enumerable.Range(1, 61).Select(i => new ClientPaymentRow(Guid.NewGuid(), now.AddDays(-i),
            45m, "USD", "paypal", i == 1 ? "failed" : "succeeded", "Premium / الباقة الشاملة", null,
            i == 2 ? null : $"CLIENT-ROW-{i:D2}", null, $"REFERENCE-{i:D2}", i == 1 ? null : now.AddDays(-i))).ToList();
        var history = new ClientBillingVm(payments, 1, false, [], 1, false, 60, 2m, 60,
            new Dictionary<string, decimal> { ["USD"] = 2700m }, now);
        var html = ClientPaymentReport.BuildHtml(history, "عميل تجريبي <script>alert(1)</script>", "test@example.test");
        if (html.Contains("<script>") || !html.Contains("2700.00 USD")) throw new Exception("Client report escaping/totals failed");
        var renderer = new PlanPdfRenderer(new ConfigurationBuilder().Build(), NullLogger<PlanPdfRenderer>.Instance);
        var bytes = await renderer.RenderHtmlAsync(html, default);
        Directory.CreateDirectory("output/pdf");
        await File.WriteAllBytesAsync("output/pdf/client-payment-report-preview.pdf", bytes);
        using var pdf = PdfDocument.Open(bytes);
        var text = string.Join(" ", pdf.GetPages().Select(p => p.Text));
        if (pdf.NumberOfPages < 2 || !text.Contains("CLIENT-ROW-61") || !text.Contains("REFERENCE-02") || !text.Contains("failed"))
            throw new Exception("Client PDF omitted pages, historical references, or failed transactions");
        var empty = history with { Payments = [], SuccessfulPayments = 0, PaidTotals = new Dictionary<string, decimal>() };
        if (!ClientPaymentReport.BuildHtml(empty, "Client", "test@example.test").Contains("No payment transactions yet"))
            throw new Exception("Empty client report failed");
        Console.WriteLine($"Passed client PDF: 61 transactions across {pdf.NumberOfPages} pages, historical payments, status, totals, Arabic, escaped text and empty state.");
    }
}
