using System.Text;
using System.Text.RegularExpressions;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class ClientAiPdfExport(LiftDbContext db, IPlanPdfRenderer renderer, IWebHostEnvironment environment,
    ILogger<ClientAiPdfExport> logger, ClientAiWorkflow workflow)
{
    public const string ModelTag = "pdf_export";
    public static bool WantsTable(string text) => Regex.IsMatch(text, @"\b(table|tabular|columns)\b|جدول|جداول", RegexOptions.IgnoreCase);

    public static bool IsRequest(string text)
    {
        var file = Regex.IsMatch(text, @"\b(pdf|file|document)\b|(?<![\p{L}\p{N}_])ملف(?:اً|ا)?(?![\p{L}\p{N}_])|بي\s*دي\s*اف", RegexOptions.IgnoreCase);
        if (ClientAiRouting.IsPlanCreationRequest(text) &&
            Regex.IsMatch(text, @"بروفايل|ملفي|الملف|profile", RegexOptions.IgnoreCase) &&
            !Regex.IsMatch(text, @"\bpdf\b|بي\s*دي\s*اف|تصدير|تنزيل|تحميل|\b(export|download|attach)\b", RegexOptions.IgnoreCase)) return false;
        var export = Regex.IsMatch(text, @"\b(put|export|download|save|send|make|create|generate|convert|give|provide|attach)\b|حط|حول|حوّل|احفظ|أحفظ|ارسل|أرسل|ابعث|نز[ّل]|نزل|اعمل|اعملي|جهز|جهّز|بدي|اريد|أريد", RegexOptions.IgnoreCase);
        return file && (export || Regex.IsMatch(text.Trim(), @"^(pdf|ملف\s*pdf)[.!؟? ]*$", RegexOptions.IgnoreCase));
    }

    public static bool LooksLikePlan(string text) => text.Length >= 80 && Regex.IsMatch(text,
        @"\b(plan|workout|breakfast|lunch|dinner|sets|reps)\b|\bmeal\s*\d+\b|خطة|الخطة|جدول|وجبة|الفطور|الغداء|العشاء|تمارين", RegexOptions.IgnoreCase) &&
        !Regex.IsMatch(text, @"لا يمكنني.*(إنشاء|حفظ)|cannot (create|save)|could not|would you like|هل تود|هل تريد|بدك.*جدول|no approved|no plan|requires.*subscription|يتطلب.*اشتراك|please have your nutritionist review this plan request", RegexOptions.IgnoreCase);

    private string FilePath(Guid clientId, Guid messageId) => Path.Combine(environment.ContentRootPath,
        "App_Data", "ai-plan-pdfs", clientId.ToString("N"), messageId.ToString("N") + ".pdf");

    public async Task<ClientAiResult> CreateAsync(Guid clientId, AiConversation? conversation, string request, CancellationToken ct)
    {
        // Never accept another customer's conversation, even from a non-controller caller.
        if (conversation is not null && !await db.AiConversations.AnyAsync(x => x.Id == conversation.Id && x.ClientId == clientId, ct))
            return new(false, "Conversation not found.");
        var arabic = AiResponseLanguage.IsArabic(request);
        var requestedType = Regex.IsMatch(request, @"nutrition|meal|food|غذا|تغذي", RegexOptions.IgnoreCase) ? "nutrition" :
            Regex.IsMatch(request, @"workout|exercise|تمارين|رياض", RegexOptions.IgnoreCase) ? "workout" : null;
        PlanPdfContent? content = null;
        var explicitlyApproved = Regex.IsMatch(request, @"approved|معتمد", RegexOptions.IgnoreCase);
        if (conversation is not null && !explicitlyApproved)
        {
            var recent = await db.AiMessages.AsNoTracking().Where(x => x.ConversationId == conversation.Id && x.Role == "assistant" &&
                x.ModelName != ModelTag && x.ModelName != "scope_guard" && x.ModelName != "location_request")
                .OrderByDescending(x => x.CreatedAt).Take(8).ToListAsync(ct);
            var state = recent.Count > 0 ? await workflow.GetAsync(clientId, ct) : null;
            var source = recent.FirstOrDefault(x => (LooksLikePlan(x.Body) || x.Body == state?.Preview) && (requestedType is null ||
                Regex.IsMatch(x.Body, requestedType == "nutrition" ? @"nutrition|meal|breakfast|food|غذا|تغذي|وجبة|فطور" : @"workout|exercise|sets|reps|تمارين|رياض", RegexOptions.IgnoreCase)));
            if (source is not null)
            {
                if (state is not null)
                {
                    var revision = await db.ClientProfiles.Where(x => x.UserId == clientId).Select(x => x.ProfileRevision).SingleAsync(ct);
                    content = ClientAiDraftPdf.Create(state, source.Body, revision, workflow.Today, DateTimeOffset.UtcNow, arabic);
                }
                content ??= new(arabic ? "نسخة من خطتك في المحادثة" : "Your conversation plan",
                    arabic ? "نسخة من المحادثة - لا تعني اعتماد المختص" : "Conversation copy - specialist approval is separate", source.Body, DateTimeOffset.UtcNow);
            }
        }
        if (content is null)
        {
            var plans = await (await CurrentPlanReader.QueryAsync(db, clientId, ct)).Where(x => x.ClientId == clientId && x.Status == "approved" && x.PublishedAt != null &&
                (requestedType == null || x.PlanType == requestedType)).GroupBy(x => x.PlanType)
                .Select(g => g.OrderByDescending(x => x.VersionNumber).First()).ToListAsync(ct);
            if (plans.Count > 0)
            {
                var body = new StringBuilder();
                foreach (var plan in plans)
                {
                    body.AppendLine($"# {plan.Title ?? plan.PlanType} (v{plan.VersionNumber})");
                    if (plan.Calories.HasValue) body.AppendLine($"{plan.Calories} kcal | Protein {plan.ProteinGrams}g | Carbs {plan.CarbsGrams}g | Fat {plan.FatGrams}g");
                    if (!string.IsNullOrWhiteSpace(plan.Notes)) body.AppendLine(plan.Notes);
                    if (plan.PlanType == "nutrition")
                        foreach (var meal in await db.NutritionPlanMeals.AsNoTracking().Where(x => x.PlanVersionId == plan.Id).OrderBy(x => x.SortOrder).ToListAsync(ct))
                            body.AppendLine($"## {meal.MealName}\n{meal.Description}\n");
                    else
                        foreach (var item in await db.WorkoutPlanItems.AsNoTracking().Where(x => x.PlanVersionId == plan.Id).OrderBy(x => x.DayOfWeek).ThenBy(x => x.SortOrder).ToListAsync(ct))
                            body.AppendLine($"## Day {item.DayOfWeek} - {item.ExerciseName}\nSets: {item.Sets} | Reps: {item.Reps} | Minutes: {item.DurationMinutes}\n{item.Instructions}\n");
                }
                content = new(arabic ? "خطتك المعتمدة" : "Your approved plan", arabic ? "معتمدة من المختص" : "Approved specialist plan", body.ToString(), DateTimeOffset.UtcNow,
                    NutritionValuesReviewed: true);
            }
        }
        if (content is null) return new(false, arabic ? "لا توجد خطة جاهزة للتصدير بعد. أنشئ خطة في المحادثة أو اطلب خطة معتمدة من مختصك أولاً." :
            "There is no plan to export yet. Create a plan in this conversation or ask your specialist for an approved plan first.", conversation?.Id);
        content = content with { AsTable = WantsTable(request) };
        var messageId = Guid.NewGuid();
        var path = FilePath(clientId, messageId);
        var saved = false;
        try
        {
            var bytes = await renderer.RenderAsync(content, ct);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllBytesAsync(path, bytes, ct);
            if (conversation is null)
            {
                conversation = new() { Id = Guid.NewGuid(), ClientId = clientId, Title = "Plan PDF", CreatedAt = DateTimeOffset.UtcNow };
                db.AiConversations.Add(conversation);
            }
            db.AiMessages.AddRange(new AiMessage { Id = Guid.NewGuid(), ConversationId = conversation.Id, Role = "user", Body = request, CreatedAt = DateTimeOffset.UtcNow },
                new AiMessage { Id = messageId, ConversationId = conversation.Id, Role = "assistant", ModelName = ModelTag,
                    Body = arabic ? "جهزت ملف PDF لخطتك. اضغط على تحميل الملف أدناه." : "Your plan PDF is ready. Download the file below.", CreatedAt = DateTimeOffset.UtcNow.AddMilliseconds(1) });
            await db.SaveChangesAsync(ct);
            saved = true;
            return new(true, null, conversation.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception or DbUpdateException)
        {
            logger.LogWarning(ex, "Plan PDF export failed for client {ClientId}", clientId);
            return new(false, arabic ? "تعذر تجهيز ملف PDF الآن. حاول مرة أخرى." : "The PDF could not be prepared right now. Please try again.", conversation?.Id);
        }
        finally
        {
            if (!saved && File.Exists(path))
                try { File.Delete(path); } catch (IOException) { logger.LogWarning("Failed PDF export could not be removed."); }
        }
    }

    public async Task<byte[]?> DownloadAsync(Guid clientId, Guid messageId, CancellationToken ct)
    {
        var owns = await (from message in db.AiMessages.AsNoTracking()
            join conversation in db.AiConversations.AsNoTracking() on message.ConversationId equals conversation.Id
            where message.Id == messageId && message.Role == "assistant" && message.ModelName == ModelTag && conversation.ClientId == clientId
            select message.Id).AnyAsync(ct);
        if (!owns) return null;
        var path = FilePath(clientId, messageId);
        return File.Exists(path) ? await File.ReadAllBytesAsync(path, ct) : null;
    }
}
