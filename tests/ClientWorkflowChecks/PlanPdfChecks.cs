using System.Data;
using System.Data.Common;
using LIFT.Controllers;
using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using System.Security.Claims;

internal static class PlanPdfChecks
{
    public const string NutritionExample = """
        Nutrition draft for review; meal values are estimates.
        Daily targets: 2000 kcal · Protein 100.00g · Carbs 250.00g · Fat 66.67g
        1 · وجبة الإفطار: بيض مسلوق مع شوفان وعسل: تحتوي على 3 بيضات كاملة مسلوقة (حوالي 20 جم بروتين، 1.5 جم كربوهيدرات، 11 جم دهون)، كوب من الشوفان المطبوخ، وملعقة كبيرة عسل.
        667 kcal | P 33.33g · C 83.33g · F 22.22g
        1 · وجبة الغداء: دجاج مشوي مع أرز: 150 غرام دجاج مع نصف كوب أرز مطبوخ وسلطة.
        667 kcal | P 33.33g · C 83.33g · F 22.22g
        1 · وجبة العشاء: سمك مشوي مع بطاطس: 100 غرام سمك مع نصف كوب بطاطس وملعقة زيت زيتون.
        667 kcal | P 33.33g · C 83.33g · F 22.22g
        """;
    public static async Task Run(Action<bool, string> check)
    {
        foreach (var request in new[] { "Put my plan in a file", "Export the plan above as PDF", "Create a PDF of this plan", "حط الخطة في ملف", "بدي الخطة ملف PDF", "احفظ النص اعلاه في ملف نصي", "PDF" })
            check(ClientAiPdfExport.IsRequest(request), "PDF export request recognized: " + request);
        foreach (var request in new[] { "What is protein?", "Read this attached PDF", "Create a workout plan", "اشرح محتوى ملفي" })
            check(!ClientAiPdfExport.IsRequest(request), "ordinary question is not intercepted as export: " + request);
        var source = "# خطة اليوم\nالفطور: بيضتان مع خبز وخضار.\nالغداء: أرز مع دجاج وسلطة.\nالعشاء: شوربة عدس مع سلطة وخبز.\n";
        check(ClientAiPdfExport.LooksLikePlan(source), "Arabic conversation plan can be exported");
        check(!ClientAiPdfExport.LooksLikePlan("I cannot create or save files here. Would you like me to create a workout plan instead?"), "previous file refusal is not exported as a plan");
        var html = PlanPdfRenderer.BuildHtml(new("<script>alert(1)</script>", "Conversation copy", source + "<img src='https://example.com/private'>", DateTimeOffset.UtcNow));
        check(!html.Contains("<script>") && !html.Contains("<img src="), "PDF content is encoded and cannot load injected resources");
        check(html.Contains("dir='auto'") && html.Contains("charset=\"utf-8\"") && html.Contains("خطة"), "PDF template preserves Arabic text with automatic direction");
        var tableHtml = PlanPdfRenderer.BuildHtml(new("Plan", "Copy", "| الوجبة | الطعام |\n| --- | --- |\n| فطور | <script>bad</script> |", DateTimeOffset.UtcNow));
        check(tableHtml.Contains("<table") && tableHtml.Contains("<thead>") && !tableHtml.Contains("<script>"), "plan tables render as escaped paginated HTML tables");
        check(ClientAiPdfExport.WantsTable("Put my plan in a PDF table") && ClientAiPdfExport.WantsTable("بدي الخطة بجدول في ملف"), "English and Arabic requests select table layout");
        var requestedTable = PlanPdfRenderer.BuildHtml(new("Plan", "Copy", "Breakfast: 2 eggs\nLunch: 100g rice", DateTimeOffset.UtcNow, true));
        check(requestedTable.Contains("<table") && requestedTable.Contains("2 eggs") && requestedTable.Contains("100g rice"), "requested table preserves literal plan quantities");
        var nutritionTable = NutritionPdfTable.Format(NutritionExample, true)!;
        check(nutritionTable.Contains("| Meal / الوجبة | Food / الطعام | Quantity / الكمية | Calories") && nutritionTable.Contains("Protein") && nutritionTable.Contains("Carbs") && nutritionTable.Contains("Fat"), "nutrition export has all seven requested columns");
        check(nutritionTable.Split("| 667 | 33.33 | 83.33 | 22.22 |").Length == 4, "each meal receives its own stated calorie and macro totals");
        check(nutritionTable.Contains("3 بيضات") && nutritionTable.Contains("150 غرام") && nutritionTable.Contains("نصف كوب"), "nutrition quantity column preserves stated portions");
        var unknown = NutritionPdfTable.Format("Breakfast: eggs and toast\nLunch: rice and chicken")!;
        check(unknown.Contains("| — | — | — | — |"), "missing portions and nutrition remain unknown instead of guessed");
        var noTotals = NutritionPdfTable.Format("Breakfast: eggs (20g protein and 10g fat)\nLunch: rice")!;
        check(!noTotals.Contains("| 20 |") && !noTotals.Contains("| 10 |"), "ingredient estimates are never promoted to meal totals");
        var nutritionHtml = PlanPdfRenderer.BuildHtml(new("Nutrition", "Copy", NutritionExample, DateTimeOffset.UtcNow, true, true));
        check(nutritionHtml.Contains("class='nutrition-table'") && nutritionHtml.Contains("size:A4 landscape"), "seven-column nutrition layout uses readable landscape pages");
        var existingTable = NutritionPdfTable.Format("| Meal | Food | Calories | Protein | Carbs | Fat |\n| --- | --- | --- | --- | --- | --- |\n| Breakfast | 2 eggs | 174 | 12 | 1 | 14 |", true)!;
        check(existingTable.Contains("| 174 | 12 | 1 | 14 |") && existingTable.Contains("2 eggs"), "existing meal tables are expanded without losing their supplied nutrition values");
        var sevenColumns = NutritionPdfTable.Format("| Meal | Food | Quantity | Calories | Protein | Carbs | Fat |\n| --- | --- | --- | --- | --- | --- | --- |\n| Breakfast | Eggs | 2 whole eggs | 174 | 12 | 1 | 14 |", true)!;
        check(sevenColumns.Contains("2 whole eggs | 174 | 12 | 1 | 14 |"), "explicit quantity and nutrition cells survive seven-column normalization");
        check(nutritionTable.Contains("total / إجمالي اليوم 1") && nutritionTable.Contains("| 2001 | 99.99 | 249.99 | 66.66 |"), "daily total is the exact sum of displayed meal values, not the plan target");
        var unreviewed = NutritionPdfTable.Format(NutritionExample)!;
        check(!unreviewed.Contains("667") && !unreviewed.Contains("2000") && unreviewed.Contains("| — | — | — | — |"), "unreviewed AI nutrition and target numbers are removed");
        var inconsistent = NutritionPdfTable.Format("Breakfast: 2 eggs\n900 kcal | P 12g · C 1g · F 14g", true)!;
        check(!inconsistent.Contains("900") && !inconsistent.Contains("| 12 |"), "calorie and macro conflicts remove the entire nutrition quartet");
        var partial = NutritionPdfTable.Format("Breakfast: 2 eggs\n174 kcal | P 12g · C 1g · F 14g\nLunch: rice", true)!;
        check(partial.Contains("| 174 | 12 | 1 | 14 |") && partial.Contains("Incomplete or unverified / غير مكتمل أو غير موثق | — | — | — | — | — |"), "incomplete days never show a partial sum as a full daily total");
        var negative = NutritionPdfTable.Format("Breakfast: eggs\nCalories: -100\nProtein: 12\nCarbs: 1\nFat: 14", true)!;
        check(!negative.Contains("-100") && !negative.Contains("| 12 |"), "negative nutrition is removed rather than converted to a positive value");
        var weekly = NutritionPdfTable.Format("# Day 1\nBreakfast: eggs\n174 kcal | P 12g · C 1g · F 14g\n# Day 2\nBreakfast: toast\n174 kcal | P 12g · C 1g · F 14g", true)!;
        check(weekly.Contains("Day 1 total") && weekly.Contains("Day 2 total") && !weekly.Contains("| 348 |"), "weekly plans show separate daily totals instead of a combined weekly sum");
        var rounding = NutritionPdfTable.Format("Breakfast: oats\n120 kcal | P 10.005g · C 10.005g · F 4.444g\nLunch: oats\n120 kcal | P 10.005g · C 10.005g · F 4.444g", true)!;
        check(rounding.Contains("| 240 | 20.02 | 20.02 | 8.88 |"), "totals add displayed rounded decimals exactly");
        var arabicNumbers = NutritionPdfTable.Format("الفطور: بيضتان\n١٧٤ kcal | P ١٢g · C ١g · F ١٤g", true)!;
        check(arabicNumbers.Contains("| 174 | 12 | 1 | 14 |"), "Arabic digits are normalized before validation and totaling");
        var ambiguous = NutritionPdfTable.Format("Breakfast: eggs\nCalories: 1,200\nProtein: 100\nCarbs: 100\nFat: 44.44", true)!;
        check(!ambiguous.Contains("1,200") && !ambiguous.Contains("| 1.2 |"), "ambiguous thousands separators cannot silently change calorie values");
        check(PlanPdfRenderer.BuildHtml(new("Nutrition", "Reviewed", NutritionExample, DateTimeOffset.UtcNow, true, true)).Contains("class='daily-total'"), "daily total row has a distinct visual style");
        check(nutritionHtml.Contains("667 kcal</span><small class='nutrition-label'>Calories</small>") &&
            nutritionHtml.Contains("33.33 g</span><small class='nutrition-label'>Protein</small>") &&
            nutritionHtml.Contains("83.33 g</span><small class='nutrition-label'>Carbs</small>") &&
            nutritionHtml.Contains("22.22 g</span><small class='nutrition-label'>Fat</small>"), "every meal shows explicit calorie and macro labels with units");
        check(!nutritionHtml.Contains("<footer>"), "nutrition source notes do not get an extra footer-only page");
        var omittedHtml = PlanPdfRenderer.BuildHtml(new("Nutrition", "Copy", NutritionExample, DateTimeOffset.UtcNow, true));
        check(omittedHtml.Contains("—</span><small class='nutrition-label'>Calories</small>") && !omittedHtml.Contains("667 kcal"), "unverified meal figures stay omitted while retaining clear nutrient labels");
        var draftNow = DateTimeOffset.UtcNow;
        var draftDay = DateOnly.FromDateTime(draftNow.UtcDateTime);
        var liveDraft = new ClientAiWorkflowState { Intent = "plan", PlanType = "nutrition", Period = "daily", DraftId = Guid.NewGuid(),
            Preview = "exact server preview", ProfileRevision = 7, UpdatedAt = draftNow, Day = draftDay,
            Targets = new(1650, 100, 200, 50, "test targets"), Meals = [
                new() { Day = 1, Name = "Meal 1", Description = "Test recipe A, quantity 1 serving.", Protein = 25, Carbs = 65, Fat = 10 },
                new() { Day = 1, Name = "Meal 2", Description = "Test recipe B, quantity 1 serving.", Protein = 45, Carbs = 75, Fat = 20 },
                new() { Day = 1, Name = "Meal 3", Description = "Test recipe C, quantity 1 serving.", Protein = 30, Carbs = 60, Fat = 20 }
            ] };
        var draftContent = ClientAiDraftPdf.Create(liveDraft, liveDraft.Preview, 7, draftDay, draftNow)!;
        check(draftContent.NutritionValuesEstimated && !draftContent.NutritionValuesReviewed && draftContent.Status.Contains("pending specialist review"), "validated AI draft exports estimates without claiming specialist approval");
        var draftHtml = PlanPdfRenderer.BuildHtml(draftContent with { AsTable = true });
        check(draftHtml.Contains("1650 kcal") && draftHtml.Contains("100 g") && draftHtml.Contains("200 g") && draftHtml.Contains("50 g"), "structured AI meal data produces populated PDF totals");
        check(ClientAiPdfExport.LooksLikePlan(liveDraft.Meals[0].Description + "\nNutrition draft for review\nMeal 1: recipe details with ingredient quantities.\n450 kcal | P 25g · C 65g · F 10g"), "numbered AI meal names are recognized as exportable plans");
        check(!ClientAiPdfExport.LooksLikePlan("Please have your nutritionist review this plan request against your allergies and health instructions through Messages."), "a prior health clarification cannot replace the newly generated plan in export");
        check(ClientAiDraftPdf.Create(liveDraft, "different conversation text", 7, draftDay, draftNow) is null, "arbitrary chat text cannot obtain validated draft numeric status");
        check(ClientAiDraftPdf.Create(liveDraft, liveDraft.Preview, 8, draftDay, draftNow) is null, "profile changes invalidate draft numeric export");
        check(ClientAiDraftPdf.Create(liveDraft, liveDraft.Preview, 7, draftDay.AddDays(1), draftNow) is null, "changed day invalidates draft numeric export");
        check(ClientAiDraftPdf.Create(liveDraft, liveDraft.Preview, 7, draftDay, draftNow.AddHours(2)) is null, "expired drafts cannot export trusted estimates");
        liveDraft.Meals[0].Protein = 1000;
        check(ClientAiDraftPdf.Create(liveDraft, liveDraft.Preview, 7, draftDay, draftNow) is null, "invalid structured AI meal values cannot appear as validated estimates");

        var owner = Guid.NewGuid();
        var message = Guid.NewGuid();
        var command = new AuthorizationResult();
        await using var db = new LiftDbContext(new DbContextOptionsBuilder<LiftDbContext>()
            .UseSqlServer("Server=unused;Database=unused;Integrated Security=true;TrustServerCertificate=true")
            .AddInterceptors(new NoConnection(), command).Options);
        var root = Path.Combine(Path.GetFullPath("tmp/pdfs"), "storage-test-" + Guid.NewGuid().ToString("N"));
        var environment = new TestEnvironment { ContentRootPath = root };
        var service = new ClientAiPdfExport(db, new UnusedRenderer(), environment, NullLogger<ClientAiPdfExport>.Instance, null!);
        try
        {
            check(await service.DownloadAsync(owner, message, CancellationToken.None) is null, "unowned PDF download returns no file");
            check(command.Sql!.Contains("ClientId") && command.Sql.Contains("ConversationId") && command.Values.Contains(owner), "PDF authorization joins the message to the requesting customer");
            var folder = Path.Combine(root, "App_Data", "ai-plan-pdfs", owner.ToString("N"));
            Directory.CreateDirectory(folder);
            var expected = "%PDF-1.7\nprivate plan"u8.ToArray();
            await File.WriteAllBytesAsync(Path.Combine(folder, message.ToString("N") + ".pdf"), expected);
            check(await service.DownloadAsync(owner, message, CancellationToken.None) is null, "a file on disk alone does not grant access");
            command.Owns = true;
            var actual = await service.DownloadAsync(owner, message, CancellationToken.None);
            check(actual!.SequenceEqual(expected), "authorized customer receives the stored PDF snapshot");
            var controller = new ClientController(null!, null!, null!, null!, null!, null!, service);
            var context = new DefaultHttpContext();
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, owner.ToString())], "test"));
            controller.ControllerContext = new ControllerContext { HttpContext = context };
            var download = (FileContentResult)await controller.AiPlanPdf(message, CancellationToken.None);
            check(download.ContentType == "application/pdf" && download.FileDownloadName == "LIFT-plan.pdf" && context.Response.Headers.CacheControl == "no-store", "download endpoint delivers a private PDF attachment");
            command.Owns = false;
            check(await controller.AiPlanPdf(message, CancellationToken.None) is NotFoundResult, "download endpoint hides missing and unauthorized exports");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    public static async Task Smoke(string[] args)
    {
        var output = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.GetFullPath("tmp/pdfs/plan-sample.pdf");
        var content = new PlanPdfContent("خطتك الغذائية والرياضية / Your plan", "نسخة من المحادثة / Conversation copy",
            "# خطة التغذية اليومية\n| الوجبة | الطعام |\n| --- | --- |\n| الفطور | بيضتان مع الخبز الكامل والخضار |\n| الغداء | دجاج مشوي مع الأرز والسلطة |\n| العشاء | شوربة عدس مع سلطة وخبز |\n\n" +
            string.Join("\n\n", Enumerable.Range(1, 8).Select(day => $"# Day {day} / اليوم {day}\nWorkout: 3 sets × 12 reps. Rest for 60 seconds.\nتمارين خفيفة مع الالتزام بتعليمات المختص، وتجنب أي حركة تسبب الألم.")), DateTimeOffset.UtcNow, args.Contains("--table"));
        if (args.Contains("--nutrition-table")) content = new("خطة التغذية / Nutrition plan", "Conversation copy / نسخة من المحادثة", NutritionExample, DateTimeOffset.UtcNow, true, true);
        var renderer = new PlanPdfRenderer(new ConfigurationBuilder().Build(), NullLogger<PlanPdfRenderer>.Instance);
        var bytes = await renderer.RenderAsync(content, CancellationToken.None);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        await File.WriteAllBytesAsync(output, bytes);
        Console.WriteLine($"PDF created: {output} ({bytes.Length} bytes)");
    }

    private sealed class UnusedRenderer : IPlanPdfRenderer
    {
        public Task<byte[]> RenderAsync(PlanPdfContent content, CancellationToken ct) => throw new Exception("Download must not invoke a renderer.");
    }
    private sealed class NoConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default) => ValueTask.FromResult(InterceptionResult.Suppress());
    }
    private sealed class AuthorizationResult : DbCommandInterceptor
    {
        public bool Owns { get; set; }
        public string? Sql { get; private set; }
        public List<object?> Values { get; private set; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Sql = command.CommandText;
            Values = command.Parameters.Cast<DbParameter>().Select(x => x.Value).ToList();
            var table = new DataTable(); table.Columns.Add("Owns", typeof(bool)); table.Rows.Add(Owns);
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader()));
        }
    }
    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "LIFT";
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = "";
        public string WebRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
