using System.Globalization;
using System.Net;
using System.Text;
using LIFT.Models;

namespace LIFT.Services;

public static class ClientPaymentReport
{
    public static string BuildHtml(ClientBillingVm history, string name, string email)
    {
        static string H(string? value) => WebUtility.HtmlEncode(value ?? "—");
        static string Money(decimal value) => value.ToString("0.00#", CultureInfo.InvariantCulture);
        var html = new StringBuilder("""
            <!doctype html><html lang="en"><head><meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">
            <title>LIFT complete payment history</title><style>
            @page{size:A4 landscape;margin:15mm;@bottom-center{content:"LIFT | " counter(page) " / " counter(pages)}}
            body{font:10pt/1.5 Arial,'Segoe UI',sans-serif;color:#183d31}
            h1{border-top:6px solid #155a43;padding-top:15px}table{width:100%;border-collapse:collapse;table-layout:fixed}
            th{background:#155a43;color:white;text-align:left}th,td{padding:8px;border-bottom:1px solid #d7e4db;overflow-wrap:anywhere;vertical-align:top}
            thead{display:table-header-group}tr{break-inside:avoid}.notice{background:#fff7e6;padding:12px}.totals{margin:15px 0;font-weight:bold}
            </style></head><body><h1>LIFT — Complete payment history / سجل المدفوعات الكامل</h1>
            """);
        html.Append($"<p dir='auto'>{H(name)} · {H(email)}</p><p>Generated (UTC): {history.AsOf.UtcDateTime:yyyy-MM-dd HH:mm} · Transactions: {history.Payments.Count}</p>");
        html.Append("<p class='notice'>Sandbox payments use test funds. Only succeeded payments are included in totals; pending, failed and cancelled transactions are shown for reference. Cancelling a subscription does not refund a completed payment.</p><div class='totals'>Total confirmed payments: ");
        html.Append(history.SuccessfulPayments);
        foreach (var total in history.PaidTotals.OrderBy(x => x.Key))
            html.Append($" · {Money(total.Value)} {H(total.Key)}");
        html.Append("</div><table><thead><tr><th>Date / confirmed (UTC)</th><th>Plan</th><th>Method / reference</th><th>Amount</th><th>Status</th><th>Invoice</th></tr></thead><tbody>");
        foreach (var p in history.Payments)
        {
            html.Append($"<tr><td>{p.CreatedAt.UtcDateTime:yyyy-MM-dd HH:mm}<br>{p.CompletedAt?.UtcDateTime.ToString("yyyy-MM-dd HH:mm")}</td><td dir='auto'>{H(p.PlanName)}</td><td>{H(p.Provider)}<br>{H(p.TransactionReference)}<br>Payment ID: {p.Id}</td><td>{Money(p.Amount)} {H(p.Currency)}</td><td>{H(p.Status)}</td><td>{H(p.InvoiceNumber)}</td></tr>");
        }
        if (history.Payments.Count == 0) html.Append("<tr><td colspan='6'>No payment transactions yet.</td></tr>");
        return html.Append("</tbody></table></body></html>").ToString();
    }
}
