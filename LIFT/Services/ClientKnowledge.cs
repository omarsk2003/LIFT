using System.Text.Json;
using System.Text.RegularExpressions;

namespace LIFT.Services;

public sealed class ClientKnowledge
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly Food[] foods;
    private readonly Exercise[] exercises;
    private readonly RegionalFood[] regionalFoods;
    private readonly CafeteriaDish[] cafeteriaDishes;
    private readonly CafeteriaIngredient[] cafeteriaIngredients;

    public ClientKnowledge(IWebHostEnvironment environment, ILogger<ClientKnowledge> logger)
        : this(Path.Combine(environment.ContentRootPath, "App_Data", "Knowledge"))
    {
        logger.LogInformation("Local client knowledge loaded: {Foods} foods and {Exercises} exercises", foods.Length, exercises.Length);
    }

    public ClientKnowledge(string directory)
    {
        foods = Read<Food>(Path.Combine(directory, "foods.json"));
        exercises = Read<Exercise>(Path.Combine(directory, "exercises.json"))
            .Concat(Read<Exercise>(Path.Combine(directory, "wger-exercises.json"))).ToArray();
        regionalFoods = Read<RegionalFood>(Path.Combine(directory, "regional-foods.json"));
        cafeteriaDishes = Read<CafeteriaDish>(Path.Combine(directory, "nutrition5k-dishes.json"));
        cafeteriaIngredients = Read<CafeteriaIngredient>(Path.Combine(directory, "nutrition5k-ingredients.json"));
    }

    private static T[] Read<T>(string file) => File.Exists(file)
        ? JsonSerializer.Deserialize<T[]>(File.ReadAllText(file), Json) ?? []
        : [];

    public sealed record Portion(string Measure, decimal Grams);
    public sealed record Food(long Id, string Name, decimal KcalPer100g, decimal? ProteinPer100g,
        decimal? FatPer100g, decimal? CarbsPer100g, Portion[] Portions);
    public sealed record Exercise(string Id, string Name, string Equipment, string Level, string Category,
        string[] Muscles, string[] Instructions, string Source = "Free Exercise DB", string? SourceUrl = null,
        string? License = null, string? LicenseUrl = null, string? Author = null, string? BaseLicense = null,
        string? BaseLicenseUrl = null, string? BaseAuthor = null);
    public Food? GetFood(long id) => foods.FirstOrDefault(x => x.Id == id);
    public Exercise? GetExercise(string id) => exercises.FirstOrDefault(x => x.Id == id);

    public Food? FindPreparedFood(string name, string lookup)
    {
        var regional = regionalFoods.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase) ||
            x.Aliases.Any(a => a.Equals(name, StringComparison.OrdinalIgnoreCase) || a.Equals(lookup, StringComparison.OrdinalIgnoreCase)));
        if (regional is not null)
            return new(0, regional.Name, regional.KcalPer100g, regional.ProteinPer100g,
                regional.FatPer100g, regional.CarbsPer100g, []);
        var words = Words(lookup);
        if (words.Length == 0) return null;
        // Accept an exact normalized food name, including inverted USDA names such as "Soup, vegetable".
        return foods.Where(x => x.KcalPer100g > 0)
            .FirstOrDefault(x => Words(x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(words));
    }

    public sealed record RegionalFood(string Id, string Name, string[] Aliases, decimal KcalPer100g,
        decimal ProteinPer100g, decimal CarbsPer100g, decimal FatPer100g);
    public sealed record CafeteriaIngredient(string Id, string Name, decimal KcalPer100g,
        decimal FatPer100g, decimal CarbsPer100g, decimal ProteinPer100g);
    public sealed record DishIngredient(string Name, decimal Grams);
    public sealed record CafeteriaDish(string Id, decimal Kcal, decimal Grams, decimal Fat, decimal Carbs,
        decimal Protein, DishIngredient[] Ingredients);

    public sealed record Evidence(Food[] Foods, Exercise[] Exercises)
    {
        public RegionalFood[] RegionalFoods { get; init; } = [];
        public CafeteriaDish[] CafeteriaDishes { get; init; } = [];
        public CafeteriaIngredient[] CafeteriaIngredients { get; init; } = [];
        public string? RecipeNote { get; init; }
        public bool HasRecords => Foods.Length > 0 || Exercises.Length > 0 || RegionalFoods.Length > 0 ||
            CafeteriaDishes.Length > 0 || CafeteriaIngredients.Length > 0 || RecipeNote is not null;
        public string ToReference() => JsonSerializer.Serialize(new
        {
            FoodSource = "USDA FoodData Central FNDDS 2021–2023; nutrients per 100 g edible food",
            ExerciseSource = "Free Exercise DB v1.0.0 (Unlicense, text only) and wger individually licensed text records; wger records include source and attribution",
            RegionalSource = "Basaqr et al. (2025), Frontiers in Nutrition, Table 3, https://doi.org/10.3389/fnut.2025.1658078, CC BY; estimated mean per 100 g across three Saudi recipes",
            CafeteriaSource = "Google Research Nutrition5k, https://github.com/google-research-datasets/Nutrition5k, CC BY 4.0; individual US cafeteria dish observations, dish nutrients per entire listed mass; ingredient values per 100 g",
            RegionalFoods, RecipeNote,
            Foods = Foods.Select(food =>
            {
                var cup = food.Name.StartsWith("Rice,", StringComparison.OrdinalIgnoreCase)
                    ? food.Portions.FirstOrDefault(p => p.Measure == "1 cup, cooked") : null;
                return cup is null ? food with { Portions = food.Portions.Take(2).ToArray() } : food with
                {
                    Portions = [new Portion("1 level tablespoon, cooked (approximate)", decimal.Round(cup.Grams / 16, 2)),
                        .. food.Portions.Where(p => !p.Measure.Contains("cup", StringComparison.OrdinalIgnoreCase)).Take(1)]
                };
            }),
            Exercises, CafeteriaDishes, CafeteriaIngredients
        }, Json);
    }

    private static readonly (string Pattern, long Id)[] FoodAliases =
    [
        ("شورب[هة].{0,10}عدس|lentil soup", 2707462),
        ("رز|أرز|rice", 2708403),
        ("(?:دجاج|جاج).{0,10}(?:مشوي|صدر)|(?:صدر|مشوي).{0,10}(?:دجاج|جاج)|grilled chicken|chicken breast", 2705968),
        ("حمص|hummus", 2707402),
        ("فلافل|falafel", 2707408),
        ("خبز|رغيف|pita bread", 2707616)
    ];

    private static readonly (string Pattern, string Id)[] ExerciseAliases =
    [
        ("هامر كيرل|هامر كرْل|hammer curl", "Hammer_Curls"),
        ("بايسبس.{0,15}(دامبل|دمبل)|dumbbell bicep curl", "Dumbbell_Bicep_Curl"),
        ("سحب.{0,15}(دامبل|دمبل)|dumbbell row", "One-Arm_Dumbbell_Row"),
        ("(?:سكوات|قرفصاء).{0,12}(?:دامبل|دمبل)|dumbbell squat", "Dumbbell_Squat")
    ];

    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
        { "the", "a", "an", "with", "of", "how", "what", "is", "for", "and", "to", "in", "do",
            "exercise", "food", "meal", "calorie", "calories", "kcal", "protein", "grams", "gram" };

    private static string[] Words(string value) => Regex.Matches(value.ToLowerInvariant(), "[a-z]+")
        .Select(x => x.Value).Where(x => x.Length > 1 && !StopWords.Contains(x)).Distinct().ToArray();

    private static int Score(string name, string[] query)
    {
        var words = Words(name);
        return query.Count(words.Contains);
    }

    /// <summary>Best-matching foods for one plain English name; the leading word of a USDA name is the food itself.</summary>
    public Food[] SearchFoods(string name, int take = 10)
    {
        var query = Words(name);
        if (query.Length == 0) return [];
        string Stem(string word) => word.Length > 3 ? word.TrimEnd('s') : word;
        var main = Stem(query[0]);
        return foods.Select(x => (Food: x, Words: Words(x.Name).Select(Stem).ToArray()))
            .Select(x => (x.Food, Leads: x.Words.FirstOrDefault() == main, Has: x.Words.Contains(main), Score: query.Count(q => x.Words.Contains(Stem(q)))))
            .Where(x => x.Score > 0 && (x.Has || x.Score >= 2))
            .OrderByDescending(x => x.Score + (x.Leads ? 1.5 : 0)).ThenBy(x => x.Food.Name.Length).Take(take).Select(x => x.Food).ToArray();
    }

    /// <summary>Whether the exercise data has this movement; every meaningful word of the English name must be in one record.</summary>
    public bool HasExercise(string name)
    {
        static string Stem(string word) => word.Length > 3 ? word.TrimEnd('s') : word;
        var words = Words(name).Select(Stem).Where(x => x is not ("form" or "technique" or "proper" or "workout" or "training" or "instruction" or "perform" or "tutorial")).ToArray();
        return words.Length > 0 && exercises.Any(x => { var own = Words(x.Name).Select(Stem).ToHashSet(); return words.All(own.Contains); });
    }

    /// <summary>Whole regional dishes named in the text, as per-100 g references with negative ids of their own.</summary>
    public Food[] RegionalDishes(string text) => regionalFoods.Select((dish, index) => (dish, index)).Where(x => x.dish.Aliases.Any(alias =>
            Regex.IsMatch(text, $@"(?<!\p{{L}})(?:و|ب|بال|ال)?{Regex.Escape(alias)}(?!\p{{L}})", RegexOptions.IgnoreCase)))
        .Select(x => new Food(-(x.index + 1), x.dish.Name, x.dish.KcalPer100g, x.dish.ProteinPer100g, x.dish.FatPer100g, x.dish.CarbsPer100g, [])).ToArray();

    public Evidence Retrieve(string text, IEnumerable<string>? translatedQueries = null, string? focus = null)
    {
        var queries = (translatedQueries ?? []).Append(text).Where(x => !string.IsNullOrWhiteSpace(x)).Take(7).ToArray();
        var foodResults = new List<Food>();
        var exerciseResults = new List<Exercise>();
        var regional = regionalFoods.Where(x => x.Aliases.Any(alias =>
            Regex.IsMatch(text, $@"(?<![\p{{L}}])(?:ال)?{Regex.Escape(alias)}(?![\p{{L}}])", RegexOptions.IgnoreCase))).ToArray();
        if (regional.Any(x => x.Id == "saudi2025-12") && regional.Any(x => x.Id == "saudi2025-22"))
        {
            var chicken = Regex.IsMatch(text, "دجاج|جاج|chicken", RegexOptions.IgnoreCase);
            var meat = Regex.IsMatch(text, "لحم|لحم[هة]|meat|lamb|beef", RegexOptions.IgnoreCase);
            if (chicken != meat)
                regional = regional.Where(x => x.Id != (chicken ? "saudi2025-12" : "saudi2025-22")).ToArray();
        }
        var maqluba = Regex.IsMatch(text, "مقلوب[هة]|maqluba|maqlouba|maklouba", RegexOptions.IgnoreCase);
        var recipeNote = maqluba
            ? "Maqluba (مقلوبة): no verified whole-dish nutrient record. Typical components may include rice, chicken or meat, eggplant or cauliflower and added oil. Ask about protein, vegetables, oil and component weights as needed; use matching USDA components as estimates, do not give a sourced whole-dish value without a recipe."
            : null;
        if (maqluba)
            foodResults.AddRange(foods.Where(x => new long[] { 2708403, 2708404, 2705956, 2709897, 2709902, 2709929, 2709930 }.Contains(x.Id)));
        if (regional.Any(x => x.Id is "saudi2025-5" or "saudi2025-12" or "saudi2025-22") &&
            Regex.IsMatch(text, "حص[ةتي]|صحن|اكل|آكل|أكل|ملاعق|كمية|كميات|portion|serving", RegexOptions.IgnoreCase))
        {
            var components = new List<long> { 2708403, 2708404 };
            if (regional.Any(x => x.Id is "saudi2025-5" or "saudi2025-12")) components.Add(2705905);
            if (regional.Any(x => x.Id == "saudi2025-22")) components.Add(2705956);
            foodResults.AddRange(foods.Where(x => components.Contains(x.Id)));
        }
        foreach (var (pattern, id) in FoodAliases)
            if (Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase) && foods.FirstOrDefault(x => x.Id == id) is { } food)
                foodResults.Add(food);
        foreach (var (pattern, id) in ExerciseAliases)
            if (Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase) && exercises.FirstOrDefault(x => x.Id == id) is { } exercise)
                exerciseResults.Add(exercise);
        if (regional.Length == 0 && foodResults.Count == 0 && exerciseResults.Count == 0 && (focus is "nutrition" or "all"))
        {
            foreach (var query in queries.Select(Words).Where(x => x.Length > 0))
                foodResults.AddRange(foods.Select(x => (Food: x, Score: Score(x.Name, query)))
                    .Where(x => x.Score >= Math.Min(2, query.Length))
                    .OrderByDescending(x => x.Score).ThenBy(x => x.Food.Name.Length).Take(2).Select(x => x.Food));
        }
        var dumbbells = Regex.IsMatch(text, "دامبل|دمبل|dumbbell", RegexOptions.IgnoreCase);
        if (regional.Length == 0 && exerciseResults.Count == 0 && foodResults.Count == 0 && (focus is "workout" or "all" || dumbbells))
        {
            exerciseResults.AddRange(exercises.Where(x => x.Source == "wger" && Regex.IsMatch(x.Name, "[\u0600-\u06ff]") &&
                text.Contains(x.Name, StringComparison.OrdinalIgnoreCase)).Take(2));
            foreach (var query in queries.Select(Words).Where(x => x.Length > 0))
                exerciseResults.AddRange(exercises
                    .Where(x => !dumbbells || x.Equipment.Contains("dumbbell", StringComparison.OrdinalIgnoreCase))
                    .Select(x => (Exercise: x, Score: Score(x.Name, query)))
                    .Where(x => x.Score >= Math.Min(2, query.Length))
                    .OrderByDescending(x => x.Score).ThenBy(x => x.Exercise.Name.Length).Take(3).Select(x => x.Exercise));
            if (dumbbells && exerciseResults.Count == 0)
                exerciseResults.AddRange(exercises.Where(x => x.Equipment == "dumbbell" && x.Level == "beginner" && x.Category == "strength")
                    .Take(4));
        }
        var cafeteria = Regex.IsMatch(text, "nutrition5k|nutrition 5k", RegexOptions.IgnoreCase);
        var searchWords = queries.SelectMany(Words).Where(x => x is not ("nutrition" or "nutrition5k" or "dish" or "example")).Distinct().ToArray();
        var examples = cafeteria && regional.Length == 0 && !maqluba && searchWords.Length > 0
            ? cafeteriaDishes.Where(x => !x.Ingredients.Any(i => i.Name == "unknown ingredient"))
                .Select(x => (Dish: x, Score: Score(string.Join(" ", x.Ingredients.Select(i => i.Name)), searchWords)))
                .Where(x => x.Score >= Math.Min(2, searchWords.Length))
                .OrderByDescending(x => x.Score).ThenBy(x => x.Dish.Ingredients.Length).Take(2).Select(x => x.Dish).ToArray()
            : [];
        var ingredients = cafeteria && regional.Length == 0 && !maqluba
            ? cafeteriaIngredients.Where(x => x.Name != "unknown ingredient" && Score(x.Name, searchWords) > 0)
                .OrderByDescending(x => Score(x.Name, searchWords)).ThenBy(x => x.Name.Length).Take(3).ToArray()
            : [];
        return new(foodResults.DistinctBy(x => x.Id).Take(8).ToArray(),
            exerciseResults.DistinctBy(x => x.Id).Take(5).ToArray())
        {
            RegionalFoods = regional.Take(5).ToArray(), RecipeNote = recipeNote,
            CafeteriaDishes = examples, CafeteriaIngredients = ingredients
        };
    }

    public string? CookedRiceAnswer(string question)
    {
        if (!Regex.IsMatch(question, "رز أبيض مطبوخ|أرز أبيض مطبوخ|الأرز الأبيض المطبوخ|رز ابيض مطبوخ") ||
            !Regex.IsMatch(question, "ملعق|ملاعق") ||
            Regex.IsMatch(question, "طبخنا|مع دجاج|مع لحمة|مع سمك|تسجيل|سجّل|خطة|سكري|حامل"))
            return null;
        var normalized = string.Concat(question.Select(c => char.GetNumericValue(c) is >= 0 and <= 9
            ? (char)('0' + (int)char.GetNumericValue(c)) : c));
        var weights = Regex.Matches(normalized, @"(?<grams>[0-9]+(?:[.,][0-9]+)?)\s*(?:غرام|جرام|غم)");
        if (weights.Count != 1 ||
            !decimal.TryParse(weights[0].Groups["grams"].Value.Replace(',', '.'),
                System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var grams) ||
            grams is <= 0 or > 2000)
            return null;
        var rice = foods.FirstOrDefault(x => x.Id == 2708403);
        var cup = rice?.Portions.FirstOrDefault(x => x.Measure == "1 cup, cooked");
        if (rice is null || cup is null || cup.Grams <= 0) return null;
        var spoons = decimal.Round(grams * 16 / cup.Grams, 1);
        var calories = decimal.Round(grams * rice.KcalPer100g / 100, 1);
        return $"حسب USDA FoodData Central (FDC ID: {rice.Id})، {grams:0.#} غرام من الرز الأبيض المطبوخ تحتوي تقريبًا على {calories:0.#} سعرة حرارية، وتعادل حوالي {spoons:0.#} ملعقة كبيرة ممسوحة. التحويل تقديري وبيختلف حسب كثافة الرز وحجم الملعقة.";
    }
}
