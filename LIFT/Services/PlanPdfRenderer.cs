using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace LIFT.Services;

public sealed record PlanPdfContent(string Title, string Status, string Body, DateTimeOffset CreatedAt, bool AsTable = false,
    bool NutritionValuesReviewed = false, bool NutritionValuesEstimated = false);

public interface IPlanPdfRenderer
{
    Task<byte[]> RenderAsync(PlanPdfContent content, CancellationToken ct);
}

// Chromium's print engine handles Arabic shaping, RTL, font embedding and pagination.
// No customer text is interpreted as HTML, script, file paths or process arguments.
public sealed class PlanPdfRenderer(IConfiguration configuration, ILogger<PlanPdfRenderer> logger) : IPlanPdfRenderer
{
    private static readonly SemaphoreSlim Slots = new(2, 2);

    public static string BuildHtml(PlanPdfContent content)
    {
        static string Encode(string text) => WebUtility.HtmlEncode(text);
        static string Inline(string text) => Regex.Replace(Encode(text), @"\*\*(.+?)\*\*", "<strong>$1</strong>");
        var nutrition = content.AsTable ? NutritionPdfTable.Format(content.Body, content.NutritionValuesReviewed, content.NutritionValuesEstimated) : null;
        var lines = (nutrition ?? content.Body).Replace("\r\n", "\n").Split('\n');
        if (content.AsTable && nutrition is null)
        {
            // Preserve existing tables; format each remaining section verbatim.
            var tableLines = new List<string>();
            var pending = new List<string>();
            void FlushRows()
            {
                if (pending.Count == 0) return;
                tableLines.Add("| Item / البند | Plan details / تفاصيل الخطة |");
                tableLines.Add("| --- | --- |");
                var number = 0;
                foreach (var line in pending)
                {
                    var clean = line.Trim().Replace('|', '／');
                    var colon = clean.IndexOf(':');
                    var label = colon is > 0 and < 50 ? clean[..colon] : (++number).ToString();
                    var detail = colon is > 0 and < 50 ? clean[(colon + 1)..].Trim() : clean;
                    tableLines.Add($"| {label} | {detail} |");
                }
                tableLines.Add(""); pending.Clear();
            }
            for (var i = 0; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                if (Regex.IsMatch(lines[i].Trim(), @"^#{1,4}\s")) { FlushRows(); tableLines.Add(lines[i]); continue; }
                if (lines[i].Contains('|') && i + 1 < lines.Length && Regex.IsMatch(lines[i + 1].Trim(), @"^\|?\s*:?-{3,}:?\s*(\|\s*:?-{3,}:?\s*)+\|?$"))
                {
                    FlushRows();
                    while (i < lines.Length && lines[i].Contains('|')) tableLines.Add(lines[i++]);
                    tableLines.Add(""); i--; continue;
                }
                pending.Add(lines[i]);
            }
            FlushRows(); lines = tableLines.ToArray();
        }
        var paragraphs = new List<string>();
        for (var index = 0; index < lines.Length; index++)
        {
            var trimmed = lines[index].Trim();
            if (trimmed.Length == 0) { paragraphs.Add("<div class='gap'></div>"); continue; }
            if (trimmed.Contains('|') && index + 1 < lines.Length &&
                Regex.IsMatch(lines[index + 1].Trim(), @"^\|?\s*:?-{3,}:?\s*(\|\s*:?-{3,}:?\s*)+\|?$"))
            {
                static string[] Cells(string line) => line.Trim().Trim('|').Split('|').Select(x => x.Trim()).ToArray();
                var headers = Cells(trimmed);
                var table = new StringBuilder(headers.Length == 7 ? "<table class='nutrition-table' dir='ltr'><thead><tr>" : "<table dir='auto'><thead><tr>");
                foreach (var cell in headers) table.Append($"<th dir='auto'>{Inline(cell)}</th>");
                table.Append("</tr></thead><tbody>");
                index += 2;
                for (; index < lines.Length && lines[index].Contains('|') && !string.IsNullOrWhiteSpace(lines[index]); index++)
                {
                    var cells = Cells(lines[index]);
                    var totalRow = headers.Length == 7 && Regex.IsMatch(cells[0], "total|إجمالي|مجموع", RegexOptions.IgnoreCase);
                    table.Append(totalRow ? "<tr class='daily-total'>" : "<tr>");
                    for (var col = 0; col < headers.Length; col++)
                    {
                        var cell = col < cells.Length ? cells[col] : "";
                        if (headers.Length == 7 && col >= 3 && (cell == "—" || Regex.IsMatch(cell, @"^\d+(?:\.\d+)?$")))
                        {
                            var label = new[] { "Calories", "Protein", "Carbs", "Fat" }[col - 3];
                            var unit = col == 3 ? "kcal" : "g";
                            var value = cell == "—" ? "—" : Inline(cell) + " " + unit;
                            table.Append($"<td dir='ltr'><span class='nutrition-value'>{value}</span><small class='nutrition-label'>{label}</small></td>");
                        }
                        else table.Append($"<td dir='auto'>{Inline(cell)}</td>");
                    }
                    table.Append("</tr>");
                }
                index--;
                paragraphs.Add(table.Append("</tbody></table>").ToString());
                continue;
            }
            var heading = Regex.IsMatch(trimmed, @"^#{1,4}\s");
            trimmed = Regex.Replace(trimmed, @"^#{1,4}\s+", "");
            var safe = Inline(trimmed);
            paragraphs.Add(heading ? $"<h2 dir='auto'>{safe}</h2>" : $"<p dir='auto'>{safe}</p>");
        }
        var body = new StringBuilder();
        var sectionOpen = false;
        foreach (var paragraph in paragraphs)
        {
            if (paragraph.StartsWith("<h2", StringComparison.Ordinal))
            {
                if (sectionOpen) body.Append("</section>");
                body.Append("<section class='plan-section'>"); sectionOpen = true;
            }
            body.Append(paragraph);
        }
        if (sectionOpen) body.Append("</section>");
        var nutritionLayout = nutrition is not null || content.AsTable && lines.Any(line => line.Count(c => c == '|') >= 6);
        // Nutrition documents already include source status and an explanatory
        // note. Avoid a redundant flowing footer creating an otherwise empty page.
        var footer = nutritionLayout ? "" : "<footer>Personal copy / نسخة شخصية · Exporting a document does not approve or change your plan.</footer>";
        var layoutStyle = nutritionLayout ? "<style>@page {size:A4 landscape} header {padding:10px 16px;margin-bottom:12px} .brand {font-size:17pt} .eyebrow {padding-top:4px} h1 {font-size:18pt;margin:7px 0} .meta {margin-top:6px} main>p {font-size:9pt;margin-bottom:5px} .nutrition-table {margin:10px 0} footer {position:fixed;bottom:-5mm;left:0;right:0;margin:0;padding-top:3px;font-size:7pt;line-height:1.2} .nutrition-table {font-size:9pt;line-height:1.6} .nutrition-table th,.nutrition-table td {padding:8px} .nutrition-table th:nth-child(1){width:13%}.nutrition-table th:nth-child(2){width:31%}.nutrition-table th:nth-child(3){width:16%}.nutrition-table th:nth-child(n+4){width:10%}.nutrition-table td:nth-child(n+4){text-align:center;direction:ltr;font-variant-numeric:tabular-nums}.plan-section:has(.nutrition-table){break-inside:auto}</style>" : "";
        return """
            <!doctype html><html><head><meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; font-src 'self'">
            <title>LIFT Plan</title><style>
            @page { size:A4; margin:19mm 17mm; @bottom-center { content:counter(page) " / " counter(pages); font:9pt Arial; color:#547066; } }
            * { box-sizing:border-box; -webkit-print-color-adjust:exact; print-color-adjust:exact; }
            body { font:11pt/1.8 Arial,'Segoe UI',sans-serif; color:#17392f; margin:0; }
            header { border-top:6px solid #1b7054; padding:23px 24px 20px; background:#eff6f2; border-radius:0 0 14px 14px; margin-bottom:27px; }
            .brand { font-size:21pt; font-weight:800; letter-spacing:5px; color:#16573f; }
            .eyebrow { float:right; font-size:8pt; letter-spacing:2px; color:#527367; padding-top:9px; }
            h1 { font-size:24pt; line-height:1.5; margin:17px 0 14px; color:#123e2d; } .meta { font-size:9pt; color:#547066; margin-top:12px; }
            .status { display:inline-block; background:white; border:1px solid #cddfd3; padding:5px 12px; border-radius:6px; font-size:9pt; }
            h2 { font-size:14pt; margin:24px 0 10px; padding-bottom:7px; border-bottom:1px solid #cfdfd5; break-after:avoid; }
            p { margin:0 0 9px; overflow-wrap:anywhere; orphans:3; widows:3; }
            table { border-collapse:collapse; table-layout:fixed; width:100%; font-size:10pt; margin:17px 0; overflow-wrap:anywhere; line-height:1.7; }
            th,td { border:1px solid #d5e3da; padding:11px 12px; text-align:start; vertical-align:top; }
            th { background:#195b43; color:white; font-weight:700; } tbody tr:nth-child(even) { background:#f2f7f4; }
            tbody tr.daily-total { background:#dcece2; font-weight:700; border-top:2px solid #195b43; break-before:avoid; }
            tbody tr:has(+ tr.daily-total) { break-after:avoid; }
            .nutrition-value { display:block; white-space:nowrap; font-weight:600; }
            .nutrition-label { display:block; font-size:7pt; color:#47695b; margin-top:2px; }
            td:first-child { font-weight:600; } table:has(th:nth-child(2):last-child) th:first-child { width:29%; }
            thead { display:table-header-group; } tr { break-inside:avoid; } .plan-section { break-inside:avoid; }
            .gap { height:7px; } footer { border-top:1px solid #c8d9d0; margin-top:25px; padding-top:12px; color:#547066; font-size:9pt; }
            </style>
            """ + layoutStyle + "</head><body><header><span class='eyebrow'>YOUR PERSONAL PLAN</span><div class='brand'>LIFT</div>" + $"<h1 dir='auto'>{Encode(content.Title)}</h1><div class='status' dir='auto'>{Encode(content.Status)}</div>" +
            $"<div class='meta'>Generated {content.CreatedAt:yyyy-MM-dd HH:mm} UTC</div></header><main>" + body.ToString() +
            "</main>" + footer + "</body></html>";
    }

    public Task<byte[]> RenderAsync(PlanPdfContent content, CancellationToken ct) => RenderHtmlAsync(BuildHtml(content), ct);

    // Only trusted templates call this method; customer values must be HTML encoded by the template.
    public async Task<byte[]> RenderHtmlAsync(string documentHtml, CancellationToken ct)
    {
        var configured = configuration["Pdf:BrowserPath"];
        var candidates = new[] { configured,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe"),
            "/usr/bin/chromium", "/usr/bin/chromium-browser", "/usr/bin/google-chrome" };
        var browser = candidates.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x) && File.Exists(x));
        if (browser is null) throw new InvalidOperationException("PDF rendering requires Chromium, Edge or Chrome. Configure Pdf:BrowserPath.");
        await Slots.WaitAsync(ct);
        var folder = Path.Combine(Path.GetTempPath(), "lift-pdf-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(folder);
            var html = Path.Combine(folder, "plan.html");
            var output = Path.Combine(folder, "plan.pdf");
            await File.WriteAllTextAsync(html, documentHtml, new UTF8Encoding(false), ct);
            var start = new ProcessStartInfo(browser) { UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardError = true, RedirectStandardOutput = true };
            foreach (var argument in new[] { "--headless=new", "--disable-gpu", "--disable-extensions", "--disable-background-networking",
                "--no-first-run", "--no-default-browser-check", "--no-pdf-header-footer", "--user-data-dir=" + Path.Combine(folder, "profile"),
                "--print-to-pdf=" + output, new Uri(html).AbsoluteUri }) start.ArgumentList.Add(argument);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("PDF renderer could not start.");
            var stderr = process.StandardError.ReadToEndAsync(ct);
            var stdout = process.StandardOutput.ReadToEndAsync(ct);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(45));
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
                if (ct.IsCancellationRequested) throw;
                throw new InvalidOperationException("PDF rendering timed out.");
            }
            await Task.WhenAll(stderr, stdout);
            if (process.ExitCode != 0 || !File.Exists(output)) throw new InvalidOperationException("PDF rendering failed.");
            var bytes = await File.ReadAllBytesAsync(output, ct);
            if (bytes.Length is < 100 or > 20_000_000 || !bytes.AsSpan().StartsWith("%PDF-"u8))
                throw new InvalidDataException("Invalid rendered PDF.");
            return bytes;
        }
        finally
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
            catch (IOException) { logger.LogDebug("PDF temporary directory is still in use by the renderer."); }
            catch (UnauthorizedAccessException) { logger.LogDebug("PDF temporary directory could not be cleaned up."); }
            Slots.Release();
        }
    }
}
