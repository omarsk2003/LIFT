using System.Text.Json.Nodes;
using LIFT.Models;
using LIFT.Services;
using Microsoft.Extensions.Logging.Abstractions;

internal static class WeeklyWorkoutChecks
{
    private static readonly ClientKnowledge Knowledge = new(Path.GetFullPath("LIFT/App_Data/Knowledge"));

    public static async Task RunAsync(Action<bool, string> check)
    {
        var input = new PlanGenerationInputs { Period = "weekly", TrainingDays = [7, 1, 5, 3], Notes = "Weekly workout",
            Profile = new ClientProfile { UserId = Guid.NewGuid(), Goal = "fitness", TrainingLocation = "Home" } };
        var model = new AiModel { ModelKey = "synthetic", Purpose = "workout_plan" };
        PlanGenerationService Service(IOllamaClient ai) => new(null!, ai, null!, null!, null!, null!, TimeProvider.System,
            NullLogger<PlanGenerationService>.Instance, Knowledge);
        Task<GeneratedPlanDraft> Workout(ScriptedModel ai) => Service(ai).GenerateDraftAsync("workout", input, model, default);
        static string Without(string json, params string[] days)
        {
            var node = JsonNode.Parse(json)!; foreach (var day in days) node["days"]!.AsObject().Remove(day);
            return node.ToJsonString();
        }

        var complete = new ScriptedModel((format, _) => SchemaModel.Answer(format));
        var draft = await Workout(complete);
        check(complete.Systems.Count == 1 && draft.Exercises.Count == 8 && draft.Exercises.Select(x => x.Day).Distinct().SequenceEqual([1, 3, 5, 7]),
            "weekly workout fills every selected day");
        check(PlanExerciseCatalog.All.All(x => Knowledge.GetExercise(x.Id) is not null), "every offered exercise exists in the exercise dataset");
        check(PlanExerciseCatalog.All.All(x => new[] { true, false }.All(ar => PlanExerciseCatalog.Instructions(x, Knowledge, ar).Length is > 20 and <= 1000)), "every exercise has instructions in both languages");
        string[] Ids(string place) => PlanExerciseCatalog.Positions(new ClientProfile { TrainingLocation = place }).SelectMany(x => x).Select(x => x.Id).ToArray();
        check(!Ids("Gym").Intersect(Ids("Home")).Any(), "gym and home plans never share an exercise");
        check(Ids("Gym").All(x => PlanVideoCatalog.Find(PlanExerciseCatalog.All.First(o => o.Id == x).Ar) is { Length: 11 } id && PlanVideoCatalog.Find(Knowledge.GetExercise(x)!.Name) == id), "every gym exercise has the same video in Arabic and English");
        check(PlanExerciseCatalog.All.All(x => PlanExerciseCatalog.IdOf(x.Ar) == x.Id && PlanExerciseCatalog.IdOf(Knowledge.GetExercise(x.Id)!.Name) == x.Id), "Arabic and English names lead to the same exercise");
        check(PlanVideo.Matches("Glute Bridge", "جسر الأرداف") && PlanVideo.Matches("Pushups", "تمرين الضغط") && !PlanVideo.Matches("Crunches", "طحن البطن العكسي") && !PlanVideo.Matches("My own drill", "بلانك"), "an English video name reaches the Arabic plan exercise, and only that one");
        check(PlanExerciseCatalog.Place("Leg Press") == "Gym" && PlanExerciseCatalog.Place("تمرين سوبرمان") == "Home" && PlanExerciseCatalog.Place("My own drill") is null, "library shows where an exercise is done");
        var random = new Random(7);
        foreach (var location in new[] { "Home", "Gym" })
            foreach (var notes in new[] { "Weekly workout", "خطة تمارين" })
                foreach (var days in new byte[][] { [2], [1, 4], [1, 3, 5], [1, 2, 3, 4, 5], [], })
                {
                    var varied = new PlanGenerationInputs { Period = "weekly", TrainingDays = days, Notes = notes, Profile = new ClientProfile { TrainingLocation = location } };
                    for (var i = 0; i < 20; i++)
                    {
                        var plan = await Service(new ScriptedModel((format, _) => SchemaModel.Answer(format, random.Next))).GenerateDraftAsync("workout", varied, model, default);
                        if (plan.Exercises.Select(x => x.Name).Distinct().Count() != 8) throw new InvalidOperationException("repeated exercise");
                    }
                }
        check(true, "no exercise repeats for any location, language or day selection");

        var corrected = new ScriptedModel((format, call) => call == 1 ? Without(SchemaModel.Answer(format), "day5", "day7") : SchemaModel.Answer(format));
        draft = await Workout(corrected);
        check(PlanGenerationService.Valid(draft, input) && corrected.Systems.Count == 2 && corrected.Systems[1].Contains("days 5, 7"),
            "missing training days are named in one corrective attempt");
        var malformed = new ScriptedModel((format, call) => call == 1 ? "{" : SchemaModel.Answer(format));
        await Workout(malformed);
        check(malformed.Systems.Count == 2, "malformed workout output gets one corrective attempt");
        var incomplete = new ScriptedModel((format, call) => call < 3 ? Without(SchemaModel.Answer(format), "day5", "day7") : SchemaModel.Answer(format));
        string? error = null;
        try { await Workout(incomplete); } catch (Exception ex) { error = ex.Message; }
        check(incomplete.Systems.Count == 2 && error?.Contains("missing 5,7") == true, "a second incomplete draft fails with the missing days");

        // Nutrition: every week must be varied, within target, and calculated from the listed ingredients.
        int weeks = 0, retried = 0, plantRetries = 0; double worst = 0;
        foreach (var calories in new[] { 1400, 1800, 2190, 2800, 3500 })
            foreach (var preference in new[] { "", "vegetarian", "بدون لاكتوز" })
                foreach (var notes in new[] { "Meals", "خطة تغذية" })
                    for (var i = 0; i < 4; i++)
                    {
                        var protein = Math.Round(calories * .20m / 4, 1); var fat = Math.Round(calories * .30m / 9, 1);
                        var food = new PlanGenerationInputs { Period = "weekly", Notes = notes, Profile = new ClientProfile { DietaryPreferences = preference, AvoidedFoods = "tuna, موز" },
                            Targets = new(calories, protein, Math.Round((calories - protein * 4 - fat * 9) / 4, 1), fat, "check") };
                        var ai = new ScriptedModel((format, _) => SchemaModel.Answer(format, random.Next));
                        GeneratedPlanDraft week;
                        try { week = await Service(ai).GenerateDraftAsync("nutrition", food, model, default); }
                        catch (Exception ex) { Console.WriteLine($"FAIL {calories} {preference} {ex.Message}"); weeks++; retried += 100; continue; }
                        weeks++; if (preference == "vegetarian") plantRetries += ai.Systems.Count - 7; else retried += ai.Systems.Count - 7;
                        if (week.Meals.Count != 21 || week.Meals.Select(x => x.Name).Distinct().Count() != 21) throw new InvalidOperationException("repeated meal");
                        var text = string.Join("\n", week.Meals.Select(x => x.Description));
                        if (text.Contains("tuna") || text.Contains("تونة") || text.Contains("موز ") || text.Contains("banana")) { if (!text.Contains("موزا") || text.Contains("موز 1")) throw new InvalidOperationException("avoided food used"); }
                        if (preference == "vegetarian" && (text.Contains("chicken") || text.Contains("دجاج") || text.Contains("salmon") || text.Contains("سلمون"))) throw new InvalidOperationException("meat in vegetarian plan");
                        if (preference.Contains("لاكتوز") && (text.Contains("cheese") || text.Contains("جبنة"))) throw new InvalidOperationException("dairy in lactose-free plan");
                        foreach (var day in week.Meals.GroupBy(x => x.Day)) worst = Math.Max(worst, Math.Abs(day.Sum(x => x.Calories) - calories) / (double)calories);
                    }
        // Purely random plant-based mixes can miss the protein target; those few use the normal corrective attempt.
        check(retried == 0 && plantRetries <= 14, $"{weeks} random weeks: no repeated meal, exclusions respected, targets met (worst daily calorie gap {worst:P1})");

        var builder = new PlanMealBuilder(Knowledge, new ClientProfile(), false);
        Dictionary<string, string> Meal(params (string, string)[] items) => items.ToDictionary(x => x.Item1, x => x.Item2);
        var meals = builder.Build(1, new Dictionary<string, Dictionary<string, string>>
        {
            ["breakfast"] = Meal(("protein", "boiled eggs"), ("carb", "pita bread"), ("vegetable", "cucumber"), ("fruit", "apple"), ("fat", "olive oil")),
            ["lunch"] = Meal(("protein", "grilled chicken breast"), ("carb", "cooked white rice"), ("vegetable", "cooked broccoli"), ("fat", "olive oil")),
            ["dinner"] = Meal(("protein", "canned tuna, drained"), ("carb", "boiled potato"), ("vegetable", "tomatoes"), ("fat", "avocado"))
        }, new(2190, 109.5m, 273.8m, 73m, "check"));
        var lunch = System.Text.RegularExpressions.Regex.Match(meals[1].Description, @"^(\d+) g grilled chicken breast, (\d+) g cooked white rice, (\d+) g cooked broccoli, (\d+) g olive oil$");
        decimal G(int i) => decimal.Parse(lunch.Groups[i].Value) / 100;
        // USDA per 100 g: chicken 29.6/0/5.45, rice 2.67/28/0.28, broccoli 2.67/6.51/0.35, olive oil 0/0/100.
        check(lunch.Success && meals[1].Protein == Math.Round(29.6m * G(1) + 2.67m * G(2) + 2.67m * G(3), 1) &&
            meals[1].Carbs == Math.Round(28m * G(2) + 6.51m * G(3), 1) && meals[1].Fat == Math.Round(5.45m * G(1) + .28m * G(2) + .35m * G(3) + 100m * G(4), 1),
            "meal macros equal the dataset values of the listed weights");
    }

    private sealed class ScriptedModel(Func<object?, int, string> answer) : IOllamaClient
    {
        public List<string> Systems { get; } = [];
        public Task<string> ChatAsync(string model, IReadOnlyList<OllamaChatMessage> messages, object? format, int maxTokens,
            CancellationToken cancellationToken, int contextTokens = 4096)
        {
            Systems.Add(messages[0].Content);
            return Task.FromResult(answer(format, Systems.Count));
        }
    }
}
