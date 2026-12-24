using System.Globalization;
using System.Net;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class FinancePdfService(BillingService billing, FinancialReportsService finance,
    LiftDbContext db, PlanPdfRenderer renderer)
{
    public async Task<byte[]> SpecialistAsync(Guid specialistId, string month, Guid? clientId, CancellationToken ct)
    {
        month = RequireMonth(month);
        var report = await billing.GetEarningsAsync(specialistId, 1, ct, month, clientId, includeAll: true);
        var name = await db.Users.AsNoTracking().Where(x => x.Id == specialistId).Select(x => x.FullName).SingleAsync(ct);
        return await renderer.RenderHtmlAsync(SpecialistHtml(name, month, report), ct);
    }

    public async Task<byte[]> AdminAsync(string month, CancellationToken ct)
    {
        month = RequireMonth(month);
        var report = await finance.GetAdminAsync(month, 1, ct, includeAll: true);
        return await renderer.RenderHtmlAsync(AdminHtml(month, report), ct);
    }

    private static string RequireMonth(string month) => FinancePeriod.Normalize(month)
        ?? throw new ArgumentException("Choose a valid month (YYYY-MM).", nameof(month));
    private static string H(string value) => WebUtility.HtmlEncode(value);
    private static string Money(decimal amount, string currency) => amount.ToString("0.00#", CultureInfo.InvariantCulture) + " " + H(currency);

    public static string SpecialistHtml(string name, string month, SpecialistEarningsVm report)
    {
        var summary = Table("Monthly earnings / الأرباح الشهرية", ["Currency", "Your earnings"],
            report.Totals.Select(x => new[] { H(x.Key), Money(x.Value, x.Key) }));
        var clients = Table("By client / حسب العميل", ["Client / العميل", "Payments", "Your earnings / أرباحك"],
            report.ByClient.Select(x => new[] { H(x.Label), x.Payments.ToString(CultureInfo.InvariantCulture), Money(x.Amount, x.Currency) }));
        var details = Table("All payment details / تفاصيل جميع الدفعات",
            ["Date (UTC)", "Client / Plan", "Invoice", "Client paid", "Your share", "Your earnings"],
            report.Entries.Select(x => new[] { x.EarnedAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                H(x.ClientName) + "<br><small>" + H(x.PlanName) + "</small>", H(x.InvoiceNumber),
                Money(x.PaymentAmount, x.Currency), x.SharePercent.ToString("0.##", CultureInfo.InvariantCulture) + "%", Money(x.Amount, x.Currency) }));
        var selection = report.ClientId.HasValue ? "Client filter: " + H(report.Clients.FirstOrDefault(x => x.Id == report.ClientId)?.Name ?? "No matching client") : "All clients / جميع العملاء";
        return Document("Monthly earnings statement / كشف الأرباح الشهري", month,
            H(name) + "<br>" + selection, summary + clients + details,
            "Commissions use confirmed payments after discounts. This statement does not represent a bank transfer or payout.");
    }

    public static string AdminHtml(string month, AdminFinanceVm report)
    {
        var summary = Table("Monthly totals / إجمالي الشهر", ["Currency", "Payments", "Collected", "Specialists", "Site share", "Unallocated"],
            report.Totals.Select(x => new[] { H(x.Currency), x.Payments.ToString(CultureInfo.InvariantCulture), Money(x.Collected, x.Currency),
                Money(x.SpecialistShares, x.Currency), Money(x.SiteShare, x.Currency), Money(x.Unallocated, x.Currency) }));
        var details = Table("All confirmed subscription payments / جميع دفعات الاشتراك المؤكدة",
            ["Paid (UTC)", "Client / Plan", "Invoice / Payment reference", "Collected", "Specialist shares", "Site share"],
            report.Entries.Select(x => new[] { x.PaidAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                H(x.ClientName) + "<br><small>" + H(x.PlanName) + "</small>", H(x.InvoiceNumber ?? x.PaymentId.ToString()) +
                "<br><small>Subscription: " + x.SubscriptionId + "<br>" + H(x.Provider) + "</small>",
                Money(x.Amount, x.Currency), Money(x.SpecialistShares, x.Currency) + "<br><small>" + H(x.AllocationDetails) + "</small>",
                x.SiteShare.HasValue ? Money(x.SiteShare.Value, x.Currency) : "Unallocated / غير موزّعة" }));
        return Document("Monthly payments report / تقرير المدفوعات الشهري", month, "LIFT administration / إدارة الموقع", summary + details,
            "Site share is the remainder after recorded commissions, before gateway fees, taxes and operating costs. Historical payments without allocations remain unallocated.");
    }

    private static string Table(string title, string[] headers, IEnumerable<string[]> rows)
    {
        var data = rows.ToList();
        if (data.Count == 0) return "<h2>" + H(title) + "</h2><p>No records for this month / لا توجد سجلات لهذا الشهر.</p>";
        return "<h2>" + H(title) + "</h2><table><thead><tr>" + string.Concat(headers.Select(x => "<th>" + H(x) + "</th>")) +
            "</tr></thead><tbody>" + string.Concat(data.Select(row => "<tr>" + string.Concat(row.Select(cell => "<td dir='auto'>" + cell + "</td>")) + "</tr>")) + "</tbody></table>";
    }

    private static string Document(string title, string month, string account, string body, string note) => """
        <!doctype html><html><head><meta charset="utf-8"><meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; font-src 'self'">
        <title>LIFT Financial Statement</title><style>
        @page{size:A4 landscape;margin:15mm;@bottom-center{content:"LIFT  |  " counter(page) " / " counter(pages);font:8pt Arial;color:#62776c}}
        *{box-sizing:border-box;-webkit-print-color-adjust:exact;print-color-adjust:exact}body{font:9pt/1.5 Arial,'Segoe UI',sans-serif;color:#183d31;margin:0}
        header{border-top:5px solid #155a43;background:#eef5f0;padding:15px 20px;border-radius:0 0 10px 10px}header b{font-size:24pt;letter-spacing:4px}h1{font-size:18pt;margin:6px 0}h2{font-size:12pt;margin:19px 0 8px;break-after:avoid}p{margin:7px 0;overflow-wrap:anywhere}.meta{font-size:9pt}.sandbox{padding:9px 13px;margin:12px 0;background:#fff7e6;border:1px solid #ead6a6;border-radius:7px;color:#765614}
        table{width:100%;border-collapse:collapse;table-layout:fixed;font-size:8pt;margin:6px 0 17px}th{text-align:left;background:#155a43;color:white;font-weight:700}th,td{padding:9px 10px;border:1px solid #d7e4db;vertical-align:top;overflow-wrap:anywhere}tr:nth-child(even){background:#f3f7f4}thead{display:table-header-group}tr{break-inside:avoid}small{font-size:7pt;color:#597267}.note{font-size:8pt;color:#597267;margin-top:15px;border-top:1px solid #d7e4db;padding-top:10px}
        </style></head><body><header><b>LIFT</b>
        """ + "<h1>" + H(title) + "</h1><div class='meta'>Month (UTC): <strong>" + H(month) + "</strong><br>" + account +
        "</div></header><p class='sandbox'>SANDBOX / بيانات تجريبية - Test funds only. No real payouts are represented.</p>" +
        body + "<p class='note'>" + H(note) + "</p></body></html>";
}
