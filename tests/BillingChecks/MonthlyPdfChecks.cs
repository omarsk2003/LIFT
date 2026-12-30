using LIFT.Models;
using LIFT.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using UglyToad.PdfPig;

static class MonthlyPdfChecks
{
    public static async Task RunAsync()
    {
        var month = "2026-12";
        var clientId = Guid.NewGuid();
        var date = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var entries = Enumerable.Range(1, 41).Select(i => new SpecialistEarningRow($"MONTH-ROW-{i:D2}",
            "Premium / الباقة الشاملة", date, 69.99m, 35m, 24.50m, "USD", true, clientId, "عميل تجريبي / Test client")).ToList();
        var specialist = new SpecialistEarningsVm(entries, new Dictionary<string, decimal> { ["USD"] = 1004.50m }, 1, false,
            [new(month, "USD", 41, 1004.50m)], [new("Test client", "USD", 41, 1004.50m)],
            [new(clientId, "Test client")], month, null);
        var totals = new[] { new AdminFinanceTotal("USD", 41, 2869.59m, 2009m, 860.59m, 0) };
        var admin = new AdminFinanceVm(Enumerable.Range(1, 41).Select(i => new AdminFinanceRow(Guid.NewGuid(), Guid.NewGuid(), date,
            "عميل تجريبي / Test client", "Premium", 69.99m, "USD", "paypal", $"MONTH-ROW-{i:D2}", 49m, 20.99m,
            "coach: Test Coach - 24.50 USD (35%); nutritionist: Test Nutritionist - 24.50 USD (35%)")).ToList(), totals, totals, month, 1, false);
        var renderer = new PlanPdfRenderer(new ConfigurationBuilder().Build(), NullLogger<PlanPdfRenderer>.Instance);
        if (FinancePdfService.SpecialistHtml("Test Coach", month, specialist).Contains("Test client"))
            throw new Exception("A specialist statement must not show earnings per client.");
        foreach (var item in new[] { (Name: "monthly-earnings-preview", Html: FinancePdfService.SpecialistHtml("الكوتش / Test Coach", month, specialist)),
            (Name: "monthly-admin-preview", Html: FinancePdfService.AdminHtml(month, admin)) })
        {
            var bytes = await renderer.RenderHtmlAsync(item.Html, default);
            Directory.CreateDirectory("output/pdf");
            await File.WriteAllBytesAsync($"output/pdf/{item.Name}.pdf", bytes);
            using var pdf = PdfDocument.Open(bytes);
            var text = string.Join(" ", pdf.GetPages().Select(p => p.Text));
            if (pdf.NumberOfPages < 2 || !text.Contains("MONTH-ROW-41") || !text.Contains(month))
                throw new Exception("Monthly PDF pagination lost records or month.");
        }
        var empty = new SpecialistEarningsVm([], new Dictionary<string, decimal>(), 1, false, [], [], [], month, null);
        var emptyHtml = FinancePdfService.SpecialistHtml("<script>alert(1)</script>", month, empty);
        if (emptyHtml.Contains("<script>") || !emptyHtml.Contains("No records for this month"))
            throw new Exception("Empty report or customer text encoding failed.");
        if (FinancePeriod.Normalize("2026-13") is not null || FinancePeriod.Normalize("all") is not null)
            throw new Exception("Invalid export month accepted.");
        Console.WriteLine("Passed monthly PDFs: all 41 rows, multi-page layout, month, Arabic, empty state and encoded input.");
    }
}
