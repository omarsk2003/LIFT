using System.Net;
using System.Globalization;
using LIFT.Data;
using LIFT.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public interface IInvoicePdfService
{
    Task<byte[]> GetOrCreateAsync(BillingInvoice invoice, CancellationToken ct);
}

public sealed class InvoicePdfService(LiftDbContext db, BillingSchema schema, PlanPdfRenderer renderer) : IInvoicePdfService
{
    public async Task<byte[]> GetOrCreateAsync(BillingInvoice invoice, CancellationToken ct)
    {
        await schema.EnsureAsync(db, ct);
        var saved = await db.BillingInvoicePdfs.AsNoTracking().SingleOrDefaultAsync(x => x.InvoiceId == invoice.Id, ct);
        if (saved is not null) return saved.Content;
        var bytes = await renderer.RenderHtmlAsync(BuildHtml(invoice), ct);
        var document = new BillingInvoicePdf { InvoiceId = invoice.Id, Content = bytes, CreatedAt = DateTimeOffset.UtcNow };
        db.BillingInvoicePdfs.Add(document);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.Entry(document).State = EntityState.Detached;
            return await db.BillingInvoicePdfs.AsNoTracking().Where(x => x.InvoiceId == invoice.Id).Select(x => x.Content).SingleAsync(ct);
        }
        return bytes;
    }

    public static string BuildHtml(BillingInvoice invoice)
    {
        static string H(string value) => WebUtility.HtmlEncode(value);
        var amount = invoice.Amount.ToString("0.00#", CultureInfo.InvariantCulture);
        var notice = invoice.IsSandbox
            ? "<div class='sandbox'><b>SANDBOX / دفع تجريبي</b><br>Test funds only. No real money was charged. / لم يتم خصم أموال حقيقية.</div>" : "";
        return """
            <!doctype html><html lang="en"><head><meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; font-src 'self'">
            <title>LIFT Invoice</title><style>
            @page{size:A4;margin:18mm;@bottom-center{content:"LIFT  |  " counter(page) " / " counter(pages);font:8pt Arial;color:#697a72}}
            *{box-sizing:border-box;-webkit-print-color-adjust:exact;print-color-adjust:exact}
            body{font:10pt/1.6 Arial,'Segoe UI',sans-serif;color:#183d31;margin:0}
            header{display:flex;justify-content:space-between;align-items:center;border-top:6px solid #155a43;background:#eef5f0;padding:23px 25px;border-radius:0 0 14px 14px}
            .brand{font-size:30pt;font-weight:800;letter-spacing:5px}.brand small{display:block;font-size:8pt;letter-spacing:1px;font-weight:400}
            h1{font-size:24pt;margin:0;text-align:right;line-height:1.4}h1 small{display:block;font-size:11pt;font-weight:400}
            .sandbox{margin:20px 0;padding:12px 16px;background:#fff7e6;border:1px solid #ead6a6;border-radius:8px;color:#765614;font-size:9pt}
            .meta{display:grid;grid-template-columns:1fr 1fr;gap:26px;margin:25px 0}.meta section{min-width:0}h2{font-size:10pt;text-transform:uppercase;letter-spacing:1px;color:#597267;margin:0 0 8px}
            .value{overflow-wrap:anywhere;unicode-bidi:plaintext;margin:3px 0}.label{font-size:8pt;color:#597267;margin-top:12px}
            .number{font-size:8pt;overflow-wrap:anywhere}.status{display:inline-block;color:#155a43;background:#e6f3e9;border-radius:20px;font-size:9pt;padding:4px 12px;margin-top:8px}
            table{width:100%;border-collapse:collapse;margin:27px 0 0;table-layout:fixed}th{background:#155a43;color:#fff;text-align:left;padding:11px 14px;font-size:9pt}th:last-child,td:last-child{text-align:right;width:32%}td{padding:17px 14px;border-bottom:1px solid #d7e4db;vertical-align:top;overflow-wrap:anywhere}.description{font-size:11pt;font-weight:700}.muted{color:#62776c;font-size:9pt;font-weight:400}
            .total{margin:20px 0 25px auto;background:#eef5f0;padding:16px 20px;width:58%;border-radius:10px;text-align:right}.total span{display:block;font-size:9pt;color:#597267}.total strong{font-size:25pt}
            .reference{padding:16px 0;border-top:1px solid #d7e4db}.reference p{margin:4px 0;overflow-wrap:anywhere}.note{font-size:9pt;color:#62776c;margin-top:20px}footer{margin-top:25px;border-top:1px solid #d7e4db;padding-top:12px;font-size:8pt;color:#62776c}header,.meta,.total,.reference{break-inside:avoid}
            </style></head><body><header><div class="brand">LIFT<small>YOUR HEALTH. YOUR PROGRESS.</small></div><h1>INVOICE<small dir="rtl">فاتورة دفع</small></h1></header>
            """ + notice + $"""
            <div class="meta"><section><h2>Billed to / العميل</h2><p class="value" dir="auto"><b>{H(invoice.ClientName)}</b></p><p class="value">{H(invoice.ClientEmail)}</p><span class="status">Payment confirmed / تم تأكيد الدفع</span></section>
            <section><h2>Invoice details / بيانات الفاتورة</h2><div class="label">Invoice number</div><div class="number">{H(invoice.Number)}</div><div class="label">Issued (UTC)</div><div>{invoice.IssuedAt.UtcDateTime:yyyy-MM-dd HH:mm}</div><div class="label">Payment method</div><div>{H(invoice.Provider)}</div></section></div>
            <table><thead><tr><th>Description / الوصف</th><th>Amount / المبلغ</th></tr></thead><tbody><tr><td><div class="description" dir="auto">{H(invoice.PlanName)}</div><div class="muted">Monthly membership / اشتراك شهري</div></td><td><b>{amount} {H(invoice.Currency)}</b></td></tr></tbody></table>
            <div class="total"><span>Total paid / المبلغ المدفوع</span><strong>{amount} {H(invoice.Currency)}</strong></div>
            <div class="reference"><h2>Transaction reference / مرجع العملية</h2><p>{H(invoice.TransactionReference)}</p></div>
            <p class="note">The total reflects any checkout discount. Cancelling a membership does not refund a completed payment.</p><p class="note" dir="rtl">المبلغ يشمل أي خصم تم تطبيقه عند الدفع. إلغاء الاشتراك لا يعني استرداد دفعة مكتملة.</p>
            <footer>This receipt is saved in your LIFT account under Billing &amp; invoices. / نسخة محفوظة ضمن حسابك في الموقع.</footer></body></html>
            """;
    }
}
