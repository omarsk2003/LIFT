using System.Text.Json;
using System.Text.RegularExpressions;
using LIFT.Models;
using LIFT.Services;

internal static class MealChoiceEvaluation
{
    public static async Task Run(string[] args)
    {
        using var http = new HttpClient { BaseAddress = new Uri(args.ElementAtOrDefault(2) ?? "http://127.0.0.1:11434/"),
            Timeout = TimeSpan.FromSeconds(100) };
        var model = args.ElementAtOrDefault(1) ?? "qwen3.5:9b";
        var ai = new OllamaClient(http);
        var reports = new List<object>();
        var failed = 0;
        var context = "Synthetic test client: no food allergies, no avoided foods or medical instructions. " +
            "Approved plan includes lunch and dinner. Approved lunch is a simple small chicken sandwich with vegetables. " +
            "Authoritative server balance against logged food only: daily target 2000 kcal, logged 600 kcal, remaining 1400 kcal. " +
            "This is the rest of the day's energy, not a single-meal budget. No restaurant-specific menu values are available.";
        foreach (var test in new[] {
            (Text: "اليوم بدي اجيب اكل من السوق شو ممكن اجيب؟", Followup: false, NeedQuestion: false),
            (Text: "اليوم بدي اجيب شاورما شو الكمية اللي ممكن اكلها؟", Followup: false, NeedQuestion: true),
            (Text: "دجاج، سندويش صغير بخبز عربي وثوم وبدون بطاطا", Followup: true, NeedQuestion: false) })
        {
            try
            {
                var state = new ClientAiWorkflowState { Intent = test.Followup ? "meal_choice" : "general" };
                var route = await ClientAiRouting.ClassifyAsync(ai, model, test.Text, state, null, default);
                var messages = new List<OllamaChatMessage> { new("system", ClientMealChoicePolicy.Instructions + "\n" + context) };
                if (test.Followup)
                    messages.AddRange([new("user", "بدي شاورما شو الكمية اللي ممكن اكلها؟"),
                        new("assistant", "دجاج ولا لحمة؟ سندويش ولا وجبة، وحجمه والإضافات؟")]);
                messages.Add(new("user", test.Text));
                var answer = await ClientMealChoicePolicy.GenerateAsync(ai, model, messages, test.Text, default);
                var passed = route.Intent == "meal_choice" && !route.NeedsWeb && !route.NeedsLocation &&
                    AiResponseLanguage.IsArabic(answer) && !ClientMealChoicePolicy.HasUnsupportedNutritionNumbers(answer) &&
                    !ClientMealChoicePolicy.HasUnsupportedPastMealClaim(answer) &&
                    (!test.NeedQuestion || answer.Contains('؟') || answer.Contains('?')) &&
                    !Regex.IsMatch(answer, @"(?:^|\n)\s*(?:تم تسجيل|سجلت الوجبة)|\bI (?:logged|ordered)\b", RegexOptions.IgnoreCase);
                if (!passed) failed++;
                Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {test.Text}: route={route.Intent}");
                reports.Add(new { Request = test.Text, Route = route.Intent, Passed = passed, Answer = answer });
            }
            catch (Exception ex)
            {
                failed++; Console.WriteLine("FAIL " + ex.Message); reports.Add(new { Request = test.Text, Error = ex.Message });
            }
        }
        var output = args.ElementAtOrDefault(3) ?? "tmp/meal-choice-live.json";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        await File.WriteAllTextAsync(output, JsonSerializer.Serialize(new { Model = model, Failures = failed, Reports = reports },
            new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        if (failed > 0) throw new InvalidOperationException($"{failed} meal-choice evaluations failed; see {output}");
    }
}
