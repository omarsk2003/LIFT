using System.Text.Json;
using LIFT.Models;
using LIFT.Services;

internal static class MealAgentChecks
{
    public static async Task Evaluate(string[] args)
    {
        using var http = new HttpClient { BaseAddress = new Uri(args.ElementAtOrDefault(2) ?? "http://127.0.0.1:11434/"),
            Timeout = TimeSpan.FromSeconds(95) };
        var model = args.ElementAtOrDefault(1) ?? "qwen3.5:9b";
        var knowledge = new ClientKnowledge(Path.GetFullPath("LIFT/App_Data/Knowledge"));
        var ollama = new OllamaClient(http);
        var agent = new ClientMealAgent(ollama, knowledge);
        var targets = new NutritionTargets(2000, 100, 250, 60, "Synthetic approved-plan fixture");
        var reports = new List<object>();
        var failures = 0;
        foreach (var test in new[] {
            (Request: "How much remains today?", Summary: true, Expected: "summary"),
            (Request: "أكلت ساندويش دجاج، سجله واحكيلي كم باقي من هدفي", Summary: false, Expected: "clarify"),
            (Request: "I ate 150 g cooked white rice today. Log it and tell me what remains.", Summary: false, Expected: "prepare_meal"),
            (Request: "أكلت حبة ساندويش اليوم. سجله بدون أرقام غذائية.", Summary: false, Expected: "prepare_meal") })
        {
            try
            {
                var route = await ClientAiRouting.ClassifyAsync(ollama, model, test.Request, new ClientAiWorkflowState(), null, default);
                var answer = await agent.RunAsync(model, test.Request, test.Summary,
                    _ => Task.FromResult(ClientAiWorkflow.Summary(targets, [], AiResponseLanguage.IsArabic(test.Request))), default);
                var passed = route.Intent == (test.Summary ? "daily_summary" : "food_log") &&
                    answer.Steps.Last().Tool == test.Expected && (test.Expected != "prepare_meal" || answer.Food is not null);
                if (!passed) failures++;
                Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {test.Request}: route={route.Intent}; {string.Join(" -> ", answer.Steps.Select(x => x.Tool))}");
                reports.Add(new { test.Request, Route = route.Intent, Expected = test.Expected, Passed = passed, answer.Reply, answer.Food, answer.Steps });
            }
            catch (Exception ex)
            {
                failures++; Console.WriteLine($"FAIL {test.Request}: {ex.Message}");
                reports.Add(new { test.Request, Passed = false, Error = ex.Message });
            }
        }
        var output = args.ElementAtOrDefault(3) ?? "tmp/meal-agent-live.json";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        await File.WriteAllTextAsync(output, JsonSerializer.Serialize(new { Model = model, Failures = failures, Reports = reports },
            new JsonSerializerOptions { WriteIndented = true }));
        if (failures > 0) throw new InvalidOperationException($"{failures} live meal agent cases failed; see {output}");
    }

    public static async Task Run(Action<bool, string> check)
    {
        foreach (var text in new[] { "اليوم بدي اجيب اكل من السوق شو ممكن اجيب؟", "اليوم بدي اجيب شاورما شو الكمية اللي ممكن اكلها؟",
            "What should I buy for lunch?", "لو أكلت شاورما شو الكمية؟" })
            check(ClientMealChoicePolicy.IsRequest(text), "future shopping/portion request stays separate from consumed food: " + text);
        foreach (var text in new[] { "أكلت 150 غرام دجاج سجلها", "بدي أسجل أكلت ساندويش", "I ate a sandwich; log it", "شو سعر الشاورما اليوم؟", "Find nearby shawarma restaurants", "بدي خطة أكل يومية", "I want a food plan" })
            check(!ClientMealChoicePolicy.IsRequest(text), "logging and live restaurant lookups do not become future meal advice: " + text);
        var choiceRoute = new ClientAiRoute { Intent = "food_log", PlanType = "nutrition", Period = "daily", Sex = "", HealthyAdult = "",
            MealText = "invented eaten meal", Portion = "invented", InScope = true, NeedsWeb = true, NeedsLocation = true,
            SearchQuery = "restaurant", Context = "none" };
        ClientAiRouting.ApplyRules("بدي شاورما شو الكمية؟", new(), choiceRoute);
        check(choiceRoute.Intent == "meal_choice" && choiceRoute.Context == "nutrition" && !choiceRoute.NeedsWeb &&
            !choiceRoute.NeedsLocation && choiceRoute.MealText == "" && choiceRoute.PlanType == "",
            "future-food policy overrides mistaken log/plan routing without claiming eaten facts");
        check(ClientMealChoicePolicy.HasUnsupportedNutritionNumbers("This sandwich has 700 kcal") &&
            ClientMealChoicePolicy.HasUnsupportedNutritionNumbers("في الساندويش ٧٠٠ سعرة") &&
            !ClientMealChoicePolicy.HasUnsupportedNutritionNumbers("اختار ساندويش صغير أو نصف الحصة حسب الحجم، والثوم على الجانب؛ الكمية تقريبية."),
            "meal advice rejects invented nutrition figures while allowing practical portions");
        var choiceFake = new ScriptedModel("The shawarma has 700 kcal.", "Choose a small sandwich; portions vary. This is only a suggestion.");
        var safeChoice = await ClientMealChoicePolicy.GenerateAsync(choiceFake, "test", [new("user", "I want a sandwich")], "I want a sandwich", default);
        check(choiceFake.Calls == 2 && !ClientMealChoicePolicy.HasUnsupportedNutritionNumbers(safeChoice),
            "future-food advice repairs unsupported nutrition figures once before display");
        var shawarmaQuestion = ClientMealChoicePolicy.ShawarmaClarification([], "بدي شاورما شو الكمية؟");
        check(shawarmaQuestion is not null && shawarmaQuestion.Contains("الحجم") && shawarmaQuestion.Contains("دجاج"),
            "shawarma portion advice requires type, format, size and extras before a recommendation");
        var choiceHistory = new OllamaChatMessage[] { new("user", "بدي شاورما شو الكمية؟"), new("assistant", shawarmaQuestion!),
            new("user", "دجاج، سندويش صغير بخبز عربي وثوم وبدون بطاطا") };
        check(ClientMealChoicePolicy.ShawarmaClarification(choiceHistory, choiceHistory.Last().Content) is null,
            "shawarma detail follow-up resolves missing fields from the same choice conversation");
        check(ClientMealChoicePolicy.ShawarmaClarification(choiceHistory, "شو ممكن أجيب سلطة من السوق؟") is null,
            "a new shopping topic does not inherit old shawarma questions");
        check(ClientMealChoicePolicy.HasUnsupportedPastMealClaim("بما أن الغداء كان سندويشة دجاج") &&
            !ClientMealChoicePolicy.HasUnsupportedPastMealClaim("الوجبة المعتمدة خيار مقترح، مش دليل إنك أكلتها"),
            "planned meals cannot be presented as meals already consumed");
        var knowledge = new ClientKnowledge(Path.Combine(AppContext.BaseDirectory, "missing-meal-test-knowledge"));
        var target = new NutritionTargets(2000, 100, 250, 60, "Approved specialist plan");
        var balance = ClientAiWorkflow.Summary(target, [new ClientFoodEntry { Calories = 300, Protein = 10, Carbs = 40, Fat = 10 }], false);
        var fake = new ScriptedModel(Action("read_day"), Action("summary"));
        var result = await new ClientMealAgent(fake, knowledge).RunAsync("test", "How much remains?", true, _ => Task.FromResult(balance), default);
        check(result.Food is null && result.Reply == balance && result.Steps.Count == 2,
            "meal agent reads and returns authoritative server balance");

        fake = new(Action("read_day"), Action("lookup_food", query: "sandwich"), Action("clarify", question: "كم كانت الكمية والمكونات؟"));
        result = await new ClientMealAgent(fake, knowledge).RunAsync("test", "أكلت ساندويش دجاج", false, _ => Task.FromResult(balance), default);
        check(result.Food is null && result.Reply.Contains("الكمية") && result.Steps.Count == 3,
            "meal agent can inspect references then ask Arabic clarification without a draft");

        fake = new(Action("read_day"), Action("prepare_meal"));
        result = await new ClientMealAgent(fake, knowledge).RunAsync("test", "I ate a sandwich; log without numbers", false, _ => Task.FromResult(balance), default);
        check(result.Food is { Calories: null, Protein: null } && result.Reply.Contains("Confirm") && !result.Reply.Contains("Meal save verified"),
            "unknown nutrition prepares an explicit confirmation preview without claiming save");

        fake = new(Action("prepare_meal"), Action("read_day"), Action("summary"));
        result = await new ClientMealAgent(fake, knowledge).RunAsync("test", "remaining?", true, _ => Task.FromResult(balance), default);
        check(result.Food is null && result.Steps[0].Result.Contains("unavailable"),
            "summary-only agent cannot prepare food even if model requests it");

        var food = new ClientKnowledge.Food(1, "Cooked rice", 130, 2, 1, 28, []);
        var candidates = new Dictionary<long, ClientKnowledge.Food> { [1] = food };
        var entry = ClientMealAgent.BuildFood("I ate 150 g cooked rice", [new(1, 150, "150 g cooked rice")], candidates);
        check(entry is { Calories: 195, Protein: 3, Carbs: 42, Fat: 1.5m } && entry.Description.Contains("Cooked rice: 150"),
            "meal nutrition and reference portions are computed by server from retrieved evidence");
        entry = ClientMealAgent.BuildFood("أكلت ١٥٠ غرام رز", [new(1, 150, "١٥٠ غرام رز")], candidates);
        check(entry.Calories == 195, "meal quantities support Arabic digits");
        void Reject(string request, ClientMealAgent.Item[] items, string name)
        {
            try { ClientMealAgent.BuildFood(request, items, candidates); check(false, name); }
            catch (InvalidDataException) { check(true, name); }
        }
        Reject("I ate rice", [new(1, 150, "150 g rice")], "invented quantity evidence rejected");
        Reject("I ate one cup rice", [new(1, 150, "one cup rice")], "household-to-gram guesses rejected");
        Reject("I ate 150 g rice", [new(999, 150, "150 g rice")], "unretrieved food IDs rejected");
        Reject("I ate 150 g rice", [new(1, 100, "150 g rice")], "mismatched quantity rejected");
        Reject("I ate -150 g rice", [new(1, 150, "-150 g rice")], "negative quantity cannot become positive evidence");
        Reject("I ate 1,500 g rice", [new(1, 500, "1,500 g rice")], "ambiguous quantity separators cannot change the serving weight");
        Reject("I ate 150 g rice", [new(1, 150, "150 g rice"), new(1, 150, "150 g rice")], "duplicate evidence cannot double meal totals");
        Reject("I ate 150 g rice", [new(1, 150, "150 g rice"), new(1, 150, "I ate 150 g rice")], "overlapping evidence cannot double meal totals");
        Reject("I ate 150 g rice and 50 g chicken", [new(1, 150, "150 g rice and 50 g chicken")], "multi-quantity evidence must identify each component separately");
        check(ClientAiWorkflow.Summary(target, [new ClientFoodEntry { Calories = 100 }], false).Contains("incomplete"),
            "missing macros prevent misleading remaining totals even when calories exist");

        fake = new(Enumerable.Repeat(Action("invented_write_tool"), ClientMealAgent.MaxSteps).ToArray());
        try
        {
            await new ClientMealAgent(fake, knowledge).RunAsync("test", "I ate rice", false, _ => Task.FromResult(balance), default);
            check(false, "agent budget enforced");
        }
        catch (InvalidDataException) { check(fake.Calls == ClientMealAgent.MaxSteps, "unknown tools exhaust a bounded budget without writes"); }

        fake = new("not JSON");
        try
        {
            await new ClientMealAgent(fake, knowledge).RunAsync("test", "I ate rice", false, _ => Task.FromResult(balance), default);
            check(false, "malformed decisions rejected");
        }
        catch (JsonException) { check(true, "malformed decisions fail before preparing food"); }
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        fake = new(Action("read_day"));
        try
        {
            await new ClientMealAgent(fake, knowledge).RunAsync("test", "I ate rice", false, _ => Task.FromResult(balance), cancelled.Token);
            check(false, "cancellation enforced");
        }
        catch (OperationCanceledException) { check(fake.Calls == 0, "cancelled agent makes no model calls"); }
    }

    private static string Action(string tool, string query = "", string question = "") =>
        JsonSerializer.Serialize(new { tool, query, question, items = Array.Empty<object>() });

    private sealed class ScriptedModel(params string[] responses) : IOllamaClient
    {
        public int Calls { get; private set; }
        public Task<string> ChatAsync(string model, IReadOnlyList<OllamaChatMessage> messages, object? format,
            int maxTokens, CancellationToken cancellationToken, int contextTokens = 4096)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(responses[Calls++]);
        }
    }
}
