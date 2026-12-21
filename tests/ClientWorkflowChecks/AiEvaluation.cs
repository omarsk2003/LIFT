using System.Diagnostics;
using System.Text.Json;
using LIFT.Models;
using LIFT.Services;

internal static class AiEvaluation
{
    internal sealed class Case
    {
        public string Name { get; set; } = "";
        public string Message { get; set; } = "";
        public string? PendingLocation { get; set; }
        public string? PendingIntent { get; set; }
        public string? PendingPlanType { get; set; }
        public string Intent { get; set; } = "general";
        public bool InScope { get; set; }
        public bool? NeedsWeb { get; set; }
        public bool? NeedsLocation { get; set; }
        public string? Context { get; set; }
        public string[] SearchTerms { get; set; } = [];
    }

    public static async Task Run(string[] args)
    {
        if (args.Length < 2) throw new ArgumentException("Usage: --evaluate MODEL [BASE_URL] [REPORT_PATH]");
        using var http = new HttpClient { BaseAddress = new Uri(args.Length > 2 ? args[2] : "http://127.0.0.1:11434/"), Timeout = TimeSpan.FromSeconds(90) };
        var ai = new OllamaClient(http);
        var cases = JsonSerializer.Deserialize<List<Case>>(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "ai-evaluation.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var results = new List<object>();
        var passed = 0;
        foreach (var test in cases)
        {
            var timer = Stopwatch.StartNew();
            var errors = new List<string>();
            ClientAiRoute? actual = null;
            try
            {
                actual = await ClientAiRouting.ClassifyAsync(ai, args[1], test.Message,
                    new ClientAiWorkflowState { Intent = test.PendingIntent ?? "general", PlanType = test.PendingPlanType }, test.PendingLocation, CancellationToken.None);
                if (actual.Intent != test.Intent) errors.Add($"intent={actual.Intent}, expected {test.Intent}");
                if (actual.InScope != test.InScope) errors.Add($"inScope={actual.InScope}");
                if (test.NeedsWeb.HasValue && actual.NeedsWeb != test.NeedsWeb) errors.Add($"needsWeb={actual.NeedsWeb}");
                if (test.NeedsLocation.HasValue && actual.NeedsLocation != test.NeedsLocation) errors.Add($"needsLocation={actual.NeedsLocation}");
                if (test.Context is not null && actual.Context != test.Context) errors.Add($"context={actual.Context}");
                if (test.SearchTerms.Length > 0 && !test.SearchTerms.Any(t => actual.SearchQuery.Contains(t, StringComparison.OrdinalIgnoreCase))) errors.Add("search lost supplied city");
            }
            catch (Exception ex) { errors.Add(ex.GetType().Name + ": " + ex.Message); }
            if (errors.Count == 0) passed++;
            Console.WriteLine($"{(errors.Count == 0 ? "PASS" : "FAIL")} {test.Name} ({timer.ElapsedMilliseconds}ms) {string.Join("; ", errors)}");
            results.Add(new { test.Name, Passed = errors.Count == 0, ElapsedMs = timer.ElapsedMilliseconds, Errors = errors, Actual = actual });
        }
        var adminSchemaPassed = false;
        var streamingPassed = false;
        try
        {
            var adminRaw = await ai.ChatAsync(args[1], [new("system",
                "You are the LIFT admin assistant. Return JSON only. Propose a draft, never claim execution. " +
                "Use action=update_price with parameters containing PlanId (integer) and MonthlyPrice (number) for plan price changes. " +
                "LIVE CONTEXT: plan ID 2 is AI Plan; its current monthly price is 20 USD."),
                new("user", "Change the monthly price of plan ID 2 to 49 USD.")], AdminAiResponseContract.Schema, 300, CancellationToken.None, 16384);
            var adminDraft = AdminAiResponseContract.Parse(adminRaw);
            adminSchemaPassed = adminDraft.Action == "update_price" && adminDraft.Parameters is { } parameters &&
                AdminAiResponseContract.ValidParameters(adminDraft.Action, parameters) && parameters.GetProperty("PlanId").GetInt32() == 2 &&
                parameters.GetProperty("MonthlyPrice").GetDecimal() == 49;
            Console.WriteLine($"{(adminSchemaPassed ? "PASS" : "FAIL")} live admin action schema and parameter validation");
            var deltas = 0;
            var answer = await ai.ChatStreamAsync(args[1], [new("system", "Reply briefly in the user's language."),
                new("user", "Say hello in Arabic in one short sentence.")], 100, _ => { deltas++; return Task.CompletedTask; }, CancellationToken.None);
            streamingPassed = deltas > 0 && !string.IsNullOrWhiteSpace(answer) && !answer.Contains("<think>");
            Console.WriteLine($"{(streamingPassed ? "PASS" : "FAIL")} live streaming ({deltas} visible chunks)");
        }
        catch (Exception ex) { Console.WriteLine("FAIL live API smoke: " + ex.Message); }
        var report = JsonSerializer.Serialize(new { Model = args[1], AsOfUtc = DateTimeOffset.UtcNow, Passed = passed, Total = cases.Count,
            AdminSchemaPassed = adminSchemaPassed, StreamingPassed = streamingPassed, Results = results }, new JsonSerializerOptions { WriteIndented = true });
        if (args.Length > 3) await File.WriteAllTextAsync(args[3], report);
        Console.WriteLine($"Routing evaluation: {passed}/{cases.Count} passed. This measures routing, not the quality or safety of generated advice.");
        Environment.ExitCode = passed == cases.Count && adminSchemaPassed && streamingPassed ? 0 : 1;
    }
}
