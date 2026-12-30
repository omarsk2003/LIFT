using System.Text.RegularExpressions;
using LIFT.Models;

namespace LIFT.Services;

/// <summary>
/// Builds one day of meals from USDA records (ClientKnowledge). The model only chooses ingredients;
/// gram weights, calories and macros are calculated here, so they always describe the listed food.
/// </summary>
public sealed class PlanMealBuilder
{
    public const string Protein = "protein", Carb = "carb", Vegetable = "vegetable", Fruit = "fruit", Fat = "fat";
    public static readonly string[] Slots = ["breakfast", "lunch", "dinner"];
    private static readonly double[] CalorieShare = [.30, .40, .30];

    private sealed record Entry(long Id, string Ar, string En, string Role, string Slots, int Min, int Max, string Tags = "", string? Group = null);
    private sealed record Item(Entry Entry, ClientKnowledge.Food Food);

    // B/L/D = breakfast/lunch/dinner. Weights are edible, as-eaten grams for a 2200 kcal day. IDs are USDA FNDDS records in foods.json.
    private static readonly Entry[] Catalog =
    [
        new(2707154, "بيض مسلوق", "boiled eggs", Protein, "B", 60, 200, "egg"),
        new(2707205, "أومليت بدون دهون مضافة", "omelet without added fat", Protein, "B", 60, 220, "egg"),
        new(2705714, "جبنة فيتا", "feta cheese", Protein, "B", 40, 110, "dairy"),
        new(2705722, "جبنة موزاريلا", "mozzarella cheese", Protein, "B", 40, 110, "dairy"),
        new(2705756, "جبنة قريش قليلة الدسم", "low-fat cottage cheese", Protein, "B", 100, 300, "dairy"),
        new(2705422, "لبن يوناني", "Greek yogurt", Protein, "B", 150, 350, "dairy"),
        new(2707367, "فول مدمس", "cooked fava beans", Protein, "B", 120, 350, "plant"),
        new(2707402, "حمص بالطحينة", "hummus", Protein, "B", 60, 180, "plant", "chickpea"),

        new(2705968, "صدر دجاج مشوي", "grilled chicken breast", Protein, "L", 80, 260, "meat poultry"),
        new(2705831, "ستيك لحم بقري", "beef round steak", Protein, "L", 80, 260, "meat red", "beef"),
        new(2706287, "سلمون مشوي", "grilled salmon", Protein, "L", 80, 240, "fish", "salmon"),
        new(2706320, "سمك بلطي مشوي", "grilled tilapia", Protein, "L", 80, 280, "fish"),
        new(2705905, "لحم غنم مطبوخ", "cooked lamb", Protein, "L", 70, 200, "meat red"),
        new(2706109, "صدر ديك رومي مشوي", "roasted turkey breast", Protein, "L", 80, 260, "meat poultry", "turkey"),
        new(2705854, "لحم بقري مفروم مطبوخ", "cooked ground beef", Protein, "L", 70, 200, "meat red", "beef"),
        new(2706362, "روبيان مشوي", "grilled shrimp", Protein, "L", 100, 300, "fish"),
        new(2707425, "عدس مطبوخ", "cooked lentils", Protein, "L", 150, 400, "plant", "lentil"),

        new(2706311, "تونة معلبة مصفاة", "canned tuna, drained", Protein, "D", 80, 260, "fish"),
        new(2707418, "حمص حب مطبوخ", "chickpeas", Protein, "D", 120, 320, "plant", "chickpea"),
        new(2707383, "فاصوليا حمراء مطبوخة", "kidney beans", Protein, "D", 120, 340, "plant"),
        new(2707462, "شوربة عدس", "lentil soup", Protein, "D", 250, 500, "plant", "lentil"),
        new(2706242, "سمك قد مشوي", "grilled cod", Protein, "D", 100, 300, "fish"),
        new(2705847, "روست لحم بقري", "roast beef", Protein, "D", 70, 220, "meat red", "beef"),
        new(2706040, "فخذ دجاج مشوي بدون جلد", "grilled skinless chicken thigh", Protein, "D", 80, 240, "meat poultry", "chicken-thigh"),
        new(2705750, "جبنة ريكوتا", "ricotta cheese", Protein, "D", 100, 260, "dairy"),

        new(2707616, "خبز عربي", "pita bread", Carb, "BD", 30, 160, "gluten"),
        new(2707730, "خبز عربي أسمر", "whole-wheat pita", Carb, "BD", 30, 160, "gluten"),
        new(2707710, "توست قمح كامل", "whole-wheat toast", Carb, "B", 30, 170, "gluten"),
        new(2707755, "خبز جاودار", "rye bread", Carb, "BD", 30, 170, "gluten"),
        new(2707788, "خبز شعير", "barley bread", Carb, "BD", 30, 170, "gluten"),
        new(2708408, "أرز أبيض مطبوخ", "cooked white rice", Carb, "L", 80, 420),
        new(2708414, "أرز أسمر مطبوخ", "cooked brown rice", Carb, "L", 80, 420),
        new(2708438, "برغل مطبوخ", "cooked bulgur", Carb, "L", 100, 480, "gluten"),
        new(2708357, "معكرونة مسلوقة", "cooked pasta", Carb, "L", 80, 380, "gluten"),
        new(2708441, "كسكس مطبوخ", "cooked couscous", Carb, "L", 100, 450, "gluten"),
        new(2708400, "كينوا مطبوخة", "cooked quinoa", Carb, "L", 100, 420),
        new(2709384, "بطاطا مشوية", "baked potato", Carb, "L", 100, 480, "", "potato"),
        new(2709388, "بطاطا مسلوقة", "boiled potato", Carb, "D", 100, 450, "", "potato"),
        new(2709699, "بطاطا حلوة مشوية", "baked sweet potato", Carb, "BD", 100, 450),
        new(2709910, "ذرة مسلوقة", "boiled corn", Carb, "D", 100, 420),

        new(2709784, "خيار", "cucumber", Vegetable, "BD", 60, 200),
        new(2709719, "بندورة", "tomatoes", Vegetable, "BD", 60, 200),
        new(2709799, "فلفل حلو", "bell pepper", Vegetable, "BD", 60, 160),
        new(2709791, "جرجير", "arugula", Vegetable, "BD", 30, 100),
        new(2709660, "جزر", "raw carrots", Vegetable, "BD", 50, 150),
        new(2709822, "سلطة خضار بدون صلصة", "vegetable salad without dressing", Vegetable, "LD", 80, 250),
        new(2709645, "بروكلي مطبوخ", "cooked broccoli", Vegetable, "L", 80, 220),
        new(2709615, "سبانخ مطبوخة", "cooked spinach", Vegetable, "L", 80, 220),
        new(2709991, "كوسا مطبوخة", "cooked zucchini", Vegetable, "L", 80, 250),
        new(2709852, "فاصوليا خضراء مطبوخة", "cooked green beans", Vegetable, "L", 80, 220),
        new(2709773, "ملفوف", "raw cabbage", Vegetable, "LD", 60, 180),

        new(2709215, "تفاح", "apple", Fruit, "B", 80, 250),
        new(2709224, "موز", "banana", Fruit, "B", 60, 200),
        new(2709171, "برتقال", "orange", Fruit, "B", 80, 260),
        new(2709237, "عنب", "grapes", Fruit, "B", 60, 220),
        new(2709239, "كيوي", "kiwi", Fruit, "B", 70, 220),
        new(2709249, "دراق", "peach", Fruit, "B", 80, 260),
        new(2709254, "إجاص", "pear", Fruit, "B", 80, 250),
        new(2709270, "بطيخ", "watermelon", Fruit, "B", 120, 400),
        new(2709283, "فراولة", "strawberries", Fruit, "B", 80, 300),

        new(2710186, "زيت زيتون", "olive oil", Fat, "BLD", 2, 30),
        new(2709223, "أفوكادو", "avocado", Fat, "BD", 20, 160),
        new(2710090, "زيتون أسود", "black olives", Fat, "BD", 15, 90),
        new(2707587, "طحينة", "tahini", Fat, "LD", 3, 45),
        new(2707486, "لوز", "almonds", Fat, "BL", 4, 50, "nuts"),
        new(2707531, "جوز", "walnuts", Fat, "BD", 4, 45, "nuts")
    ];

    /// <summary>The English name of a plan food; null when it is not one of them.</summary>
    public static string? EnglishName(string food) => Catalog.FirstOrDefault(x => x.Ar == food.Trim())?.En;

    private readonly Item[] foods;
    private readonly bool arabic;
    private readonly List<(string Slot, string Role, Entry Entry)> used = [];
    private List<(string Slot, string Role, Entry Entry)> pending = [];

    public PlanMealBuilder(ClientKnowledge knowledge, ClientProfile profile, bool arabic)
    {
        this.arabic = arabic;
        foods = Catalog.Where(x => !Excluded(x, profile)).Select(x => new Item(x, knowledge.GetFood(x.Id) is
            { ProteinPer100g: not null, CarbsPer100g: not null, FatPer100g: not null } food
                ? food : throw new InvalidOperationException($"Nutrition reference {x.Id} is missing."))).ToArray();
    }

    public static string[] Roles(string slot) => slot == "breakfast" ? [Protein, Carb, Vegetable, Fruit, Fat] : [Protein, Carb, Vegetable, Fat];

    /// <summary>Choices for the next day. Foods used earlier in the week are withheld, so repeats are not offered at all.</summary>
    public string[] Options(string slot, string role) => Available(slot, role).Select(Name).ToArray();

    public List<AiMealDraft> Build(int day, IReadOnlyDictionary<string, Dictionary<string, string>> choices, NutritionTargets targets)
    {
        var picks = new List<(string Slot, Item Item)>();
        foreach (var slot in Slots)
            foreach (var role in Roles(slot))
            {
                var available = Available(slot, role);
                var name = choices.GetValueOrDefault(slot)?.GetValueOrDefault(role);
                var chosen = available.FirstOrDefault(x => Name(x) == name) ?? throw new System.Text.Json.JsonException("Unknown or missing ingredient.");
                // The same food family is not served twice in one day when another choice exists.
                if (role != Fat && picks.Any(x => Family(x.Item) == Family(chosen)))
                    chosen = available.FirstOrDefault(x => picks.All(p => Family(p.Item) != Family(x))) ?? chosen;
                picks.Add((slot, chosen));
            }
        var grams = Portions(picks, targets);
        pending = picks.Select(x => (x.Slot, x.Item.Entry.Role, x.Item.Entry)).ToList();
        return Slots.Select(slot =>
        {
            var parts = picks.Select((x, i) => (x.Slot, x.Item, Grams: grams[i])).Where(x => x.Slot == slot).ToArray();
            decimal Sum(Func<ClientKnowledge.Food, decimal?> value) => Math.Round(parts.Sum(x => value(x.Item.Food)!.Value * x.Grams / 100), 1);
            string Part(string role) => Name(parts.First(x => x.Item.Entry.Role == role).Item);
            var label = arabic ? slot switch { "breakfast" => "فطور", "lunch" => "غداء", _ => "عشاء" } : char.ToUpperInvariant(slot[0]) + slot[1..];
            return new AiMealDraft
            {
                Day = day,
                Name = arabic ? $"{label}: {Part(Protein)} مع {Part(Carb)}" : $"{label}: {Part(Protein)} with {Part(Carb)}",
                Description = string.Join(arabic ? "، " : ", ", parts.Select(x => arabic ? $"{Name(x.Item)} {x.Grams} غرام" : $"{x.Grams} g {Name(x.Item)}")),
                Protein = Sum(x => x.ProteinPer100g), Carbs = Sum(x => x.CarbsPer100g), Fat = Sum(x => x.FatPer100g)
            };
        }).ToList();
    }

    /// <summary>Records the last built day as served. Rejected days must not reduce the remaining choices.</summary>
    public void Accept() { used.AddRange(pending); pending = []; }

    private string Name(Item item) => arabic ? item.Entry.Ar : item.Entry.En;
    private static string Family(Item item) => item.Entry.Group ?? item.Entry.Id.ToString();

    private Item[] Available(string slot, string role)
    {
        Item[] Pool(string value, string key) => foods.Where(x => x.Entry.Role == value && x.Entry.Slots.Contains(char.ToUpperInvariant(key[0]))).ToArray();
        Item[] Candidates(string value)
        {
            var own = Pool(value, slot);
            // A restricted diet may leave too few options for a week; borrow suitable foods from the other meals.
            return own.Length >= 7 || value != Protein ? own : own.Concat(foods.Where(x => x.Entry.Role == value)).Distinct().ToArray();
        }
        var pool = Candidates(role);
        if (pool.Length == 0) throw new InvalidOperationException("No suitable ingredients remain after dietary exclusions.");
        var history = used.Where(x => x.Slot == slot && x.Role == role).Select(x => x.Entry).ToArray();
        var window = role is Protein or Fruit || role == Carb && Candidates(Protein).Length < 7 ? history.Length : role == Fat ? 1 : 2;
        var fresh = pool.Where(x => !history.TakeLast(window).Contains(x.Entry)).ToArray();
        if (fresh.Length > 0) return fresh;
        var least = pool.Min(x => history.Count(h => h == x.Entry));
        return pool.Where(x => history.Count(h => h == x.Entry) == least).ToArray();
    }

    private static bool Excluded(Entry food, ClientProfile profile)
    {
        var preferences = profile.DietaryPreferences ?? "";
        bool Has(string text, string pattern) => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase);
        var tags = food.Tags.Split(' ');
        var vegan = Has(preferences, @"\bvegan\b|نباتي صرف|نباتية صرفة");
        if ((vegan || Has(preferences, @"vegetarian|نباتي")) && (tags.Contains("meat") || tags.Contains("fish"))) return true;
        if (vegan && (tags.Contains("dairy") || tags.Contains("egg"))) return true;
        var avoided = string.Join('\n', profile.AvoidedFoods, profile.FoodAllergies);
        var free = avoided + "\n" + string.Join('\n', Regex.Matches(preferences, @"[^\n,،.]*(?:free|without|no |بدون|خالي|بلا)[^\n,،.]*", RegexOptions.IgnoreCase).Select(x => x.Value));
        foreach (var (tag, pattern) in new[] { ("dairy", @"dairy|milk|lactose|cheese|حليب|لاكتوز|ألبان|البان|جبن|أجبان|اجبان"), ("egg", @"\beggs?\b|بيض"),
            ("fish", @"fish|seafood|سمك|أسماك|اسماك|بحري"), ("red", @"red meat|\bmeat\b|beef|لحم|لحوم"), ("poultry", @"poultry|chicken|دجاج|جاج|دواجن"),
            ("nuts", @"\bnuts?\b|مكسرات"), ("gluten", @"gluten|wheat|غلوتين|جلوتين|قمح") })
            if (tags.Contains(tag) && Has(free, pattern)) return true;
        return Regex.Split(free, @"[\s,،;؛./()\-]+").Select(x => Regex.Replace(x, "^(?:و?ال)", "")).Where(x => x.Length >= 3 && !Common.Contains(x.ToLowerInvariant()))
            .Any(x => food.Ar.Contains(x, StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(food.En, $@"\b{Regex.Escape(x)}\b", RegexOptions.IgnoreCase));
    }

    // Preparation words inside ingredient names must not exclude every cooked food.
    private static readonly HashSet<string> Common = ["بدون", "مشوي", "مشوية", "مسلوق", "مسلوقة", "مطبوخ", "مطبوخة", "دهون", "مضافة", "without", "with", "added",
        "grilled", "cooked", "boiled", "baked", "raw", "free", "low", "and", "none", "food", "foods"];

    // Bounded least squares: match daily calories and macros, keep a sensible calorie split, and stay near normal portions.
    private static int[] Portions(List<(string Slot, Item Item)> picks, NutritionTargets targets)
    {
        var n = picks.Count;
        var scale = Math.Clamp(targets.Calories / 2200d, .6, 1.8);
        var min = picks.Select(x => x.Item.Entry.Min * Math.Min(1, scale)).ToArray();
        var max = picks.Select(x => x.Item.Entry.Max * Math.Max(.8, scale)).ToArray();
        var usual = min.Select((x, i) => x + .4 * (max[i] - x)).ToArray();
        double Per(ClientKnowledge.Food food, int k) => (double)(k == 0 ? food.ProteinPer100g!.Value : k == 1 ? food.CarbsPer100g!.Value : food.FatPer100g!.Value) / 100;
        var rows = new List<(double[] A, double B)>();
        void Row(Func<int, double> value, double target, double weight) =>
            rows.Add((Enumerable.Range(0, n).Select(i => value(i) * weight / target).ToArray(), weight));
        double Energy(int i) => 4 * Per(picks[i].Item.Food, 0) + 4 * Per(picks[i].Item.Food, 1) + 9 * Per(picks[i].Item.Food, 2);
        Row(i => Per(picks[i].Item.Food, 0), (double)targets.Protein, 10);
        Row(i => Per(picks[i].Item.Food, 1), (double)targets.Carbs, 10);
        Row(i => Per(picks[i].Item.Food, 2), (double)targets.Fat, 10);
        Row(Energy, targets.Calories, 10);
        for (var s = 0; s < Slots.Length; s++) { var slot = Slots[s]; Row(i => picks[i].Slot == slot ? Energy(i) : 0, targets.Calories * CalorieShare[s], 1.5); }
        for (var i = 0; i < n; i++) { var index = i; var range = max[i] - min[i]; rows.Add((Enumerable.Range(0, n).Select(j => j == index ? .3 / range : 0).ToArray(), .3 * usual[i] / range)); }

        var grams = usual.ToArray();
        var residual = rows.Select(r => r.A.Select((a, i) => a * grams[i]).Sum() - r.B).ToArray();
        for (var pass = 0; pass < 3000; pass++)
            for (var i = 0; i < n; i++)
            {
                double gradient = 0, curvature = 0;
                for (var r = 0; r < rows.Count; r++) { var a = rows[r].A[i]; gradient += a * residual[r]; curvature += a * a; }
                var next = Math.Clamp(grams[i] - gradient / curvature, min[i], max[i]);
                var change = next - grams[i]; if (change == 0) continue;
                grams[i] = next;
                for (var r = 0; r < rows.Count; r++) residual[r] += rows[r].A[i] * change;
            }
        // Dense fats are weighed to the gram; everything else to 5 g.
        return grams.Select((x, i) => picks[i].Item.Entry.Role == Fat ? Math.Max(1, (int)Math.Round(x)) : Math.Max(5, (int)Math.Round(x / 5) * 5)).ToArray();
    }
}
