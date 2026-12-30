using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Mvc.ModelBinding;

internal static class PlanRequestInputChecks
{
    public static void Run()
    {
        var count = 0;
        void Check(bool ok, string name) { if (!ok) throw new Exception(name); count++; }
        ClientAiRoute Route(string intent = "general") => new() { Intent = intent, InScope = true,
            PlanType = "", Period = "", Sex = "", HealthyAdult = "", MealText = "", Portion = "",
            Context = "none", SearchQuery = "", NeedsWeb = false, NeedsLocation = false };
        foreach (var text in new[] { "اعملي خطه حسب المعلومات الي حطيتها بالبروفايل", "اعمل لي خطة حسب ملفي",
            "بدي خطة حسب بياناتي", "سوي لي خطة تمارين", "Create a plan using my saved profile" })
        {
            Check(!ClientAiPdfExport.IsRequest(text), "profile request is not a PDF: " + text);
            Check(ClientAiRouting.ApplyRules(text, new(), Route("export_pdf")).Intent == "plan", "profile request routes to plan: " + text);
        }
        foreach (var text in new[] { "حط الخطة بملف PDF", "ارسل الخطة في ملف", "Export my plan as PDF", "اعملي خطة حسب ملفي وحملها PDF" })
            Check(ClientAiPdfExport.IsRequest(text), "explicit export remains supported: " + text);
        Check(ClientAiRouting.ApplyRules("اعملي خطة تغذية لحالتي", new(), Route("refer")).Intent == "refer", "medical referral is preserved");
        Check(!ClientAiRouting.ApplyRules("اشرح javascript واعمل خطة حسب بروفايلي", new(), Route()).InScope, "unrelated programming remains outside scope");
        foreach (var (text, context) in new[] { ("What is in my workout plan?", "workout"), ("شو في بخطة التمارين؟", "workout"), ("متى بتخلص خطتي؟", "all"), ("Show me my nutrition plan", "nutrition"), ("كم وجبة في خطتي", "nutrition"), ("When does my plan end?", "all") })
            Check(ClientAiRouting.ApplyRules(text, new(), Route("plan")) is { Intent: "general" } asked && asked.Context == context, "a question about the current plan never starts a new one: " + text);
        foreach (var text in new[] { "شو رأيك تعمللي خطة جديدة", "اعمل لي خطة تمارين", "Can you create a plan for this week?", "بدي خطة أسبوعية" })
            Check(ClientAiRouting.ApplyRules(text, new(), Route("plan")).Intent == "plan", "asking for a new plan still works: " + text);
        foreach (var (text, expected) in new[] { ("متى بتخلص خطتي؟", true), ("كم يوم ضايل على الخطة", true), ("When does my plan end?", true), ("متى ينتهي اشتراكي", false), ("When does my subscription plan end?", false), ("شو في بخطة التمارين؟", false) })
            Check(ClientAiRouting.AsksPlanEnd(text) == expected, "plan end question: " + text);
        Check(ClientAiConversationContext.ShareBudget(20000, 4500, 6500, 3500).SequenceEqual([4500, 6500, 3500]) && ClientAiConversationContext.ShareBudget(8000, 4500, 6500, 3500).Sum() is > 7990 and <= 8000 &&
            ClientAiConversationContext.ShareBudget(-50, 4500, 0, 3500).Sum() == 0, "large records share the room that is left");
        var meals = System.Text.Json.JsonSerializer.Serialize(new { Meals = Enumerable.Range(1, 40).Select(i => new { Name = "غداء: صدر دجاج مشوي مع بطاطا مشوية " + i }) });
        var kept = ClientAiConversationContext.BoundedRecords(meals, 2000);
        Check(kept.Contains("دجاج") && ClientAiConversationContext.EstimateTokens(kept) <= 2000 && System.Text.Json.JsonDocument.Parse(kept).RootElement.GetProperty("Records").GetProperty("Meals").GetArrayLength() > 12, "Arabic records stay readable and are not tripled by escaping");
        foreach (var none in new[] { "", "None", "none.", "لا يوجد", "N/A" })
            Check(!PlanGenerationInputPolicy.HasHealthText(none), "negative health answer is not a condition: " + none);
        foreach (var health in new[] { "diabetes", "لا يوجد ألم لكن لدي تعليمات من الطبيب", "avoid high impact" })
            Check(PlanGenerationInputPolicy.HasHealthText(health), "actual health context still requires review");
        var form = new ClientAiPlanForm { PlanType = "workout" };
        var request = form.ToRequestMessage();
        var route = ClientAiRouting.ApplyRules(request, new(), Route());
        Check(route.Intent == "plan" && route.PlanType == "workout" && route.Period == "weekly", "empty optional notes still produce a complete weekly workout request");
        Check(!request.Contains("healthy") && !request.Contains("male"), "health and sex are not invented");
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        Microsoft.Extensions.DependencyInjection.LoggingServiceCollectionExtensions.AddLogging(services);
        Microsoft.Extensions.DependencyInjection.MvcServiceCollectionExtensions.AddControllers(services);
        using (var provider = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services))
        {
            var metadata = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Microsoft.AspNetCore.Mvc.ModelBinding.IModelMetadataProvider>(provider)
                .GetMetadataForProperty(typeof(ClientAiPlanForm), nameof(ClientAiPlanForm.Context));
            Check(!metadata.ConvertEmptyStringToNull, "empty optional notes remain empty during MVC binding");
            var context = new Microsoft.AspNetCore.Mvc.ActionContext(new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = provider },
                new Microsoft.AspNetCore.Routing.RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
            Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Microsoft.AspNetCore.Mvc.ModelBinding.Validation.IObjectModelValidator>(provider)
                .Validate(context, null, "", form);
            Check(context.ModelState.IsValid, "MVC accepts a plan form with no optional notes or nutrition answers");
        }
        form = new() { PlanType = "nutrition", Period = "daily", Sex = "female", ConfirmHealthyAdult = true, Context = "حسب ملفي" };
        route = ClientAiRouting.ApplyRules(form.ToRequestMessage(), new(), Route());
        Check(route.Intent == "plan" && route.PlanType == "nutrition" && route.Period == "daily", "structured nutrition choices survive profile wording");
        Check(form.ToRequestMessage().Contains("female") && form.ToRequestMessage().Contains("I confirm"), "explicit calculation inputs reach the workflow");
        form.Context = new string('x', 2000);
        Check(form.ToRequestMessage().Length <= 2000, "form request fits the chat input limit");
        Console.WriteLine($"PASS {count} plan request input checks");
    }
}
