using System.Text.RegularExpressions;
using LIFT.Models;

namespace LIFT.Services;

/// <summary>Local dish names the language model does not know. It once read "جزمز" (eggs with tomato) as a kind of meat.</summary>
public static class ClientLocalDishes
{
    public const string EggTomatoPattern = @"(?<!\p{L})(?:ال|بال|و)?(?:جز\s?مز|جظ\s?مظ|شكشوك[ةه])(?!\p{L})|\bshakshou?ka\b";
    private const long EggTomatoId = 2707229, BreadId = 2707616;
    private const int GramsPerEgg = 75, LoafGrams = 90;

    // What the dish is made of, for the model and the ingredient estimate. Fixed: the recipe needs no question about its protein.
    private static readonly (string Name, string Pattern, string Contents, bool Fixed)[] Known =
    [
        ("رشوف", "رشوف", "Jordanian dish of lentils and cracked wheat cooked in jameed yogurt with a little onion and ghee; no meat or fish", true),
        ("مجدرة", @"مجدر[ةه]|(?:[أا]رز|رز)\s+و(?:ال)?عدس|عدس\s+و(?:ال)?(?:[أا]رز|رز)", "lentils cooked with rice or bulgur, with fried onion and olive oil; no meat", true),
        ("شيشبرك", "شيش\\s?برك", "small dough dumplings filled with minced lamb or beef, cooked in yogurt sauce", true),
        ("مكمورة", "مكمور[ةه]", "layers of dough with chicken, onion and olive oil", true),
        ("قلاية بندورة", "قلاي[ةه](?: (?:ال)?(?:بندور[ةه]|طماطم))?", "tomatoes cooked in olive oil with garlic; meat only if the client says so", true),
        ("محشي", "محشي|كوسا محشي", "zucchini, eggplant or other vegetables stuffed with rice, usually with minced meat, cooked in tomato sauce", false),
        ("فتة", "فت[ةه]", "toasted or soaked bread with yogurt and chickpeas, with meat or chicken only if the client says so", false),
        ("مفتول", "مفتول", "large hand-rolled wheat couscous served with chickpeas and onion broth, usually with chicken", false)
    ];
    private static bool Names(string text, string pattern) => Regex.IsMatch(text, $@"(?<!\p{{L}})(?:و|ب|بال|ال)?(?:{pattern})(?!\p{{L}})");
    public static string? Contents(string text) => Known.Where(x => Names(text, x.Pattern)).Select(x => x.Contents).FirstOrDefault();
    public static string? NameOf(string text) => Known.Where(x => Names(text, x.Pattern)).Select(x => x.Name).FirstOrDefault();
    public static bool HasFixedRecipe(string text) => Matches(text) || Known.Any(x => x.Fixed && Names(text, x.Pattern));
    public static string? Facts(string text) => Known.Where(x => Names(text, x.Pattern)).Select(x => $"{x.Name}: {x.Contents}.").ToArray() is { Length: > 0 } facts ? string.Join("\n", facts) : null;

    public static bool Matches(string text) => Regex.IsMatch(text, EggTomatoPattern, RegexOptions.IgnoreCase);
    public static ClientKnowledge.Food? Reference(string text, ClientKnowledge knowledge) => Matches(text) ? knowledge.GetFood(EggTomatoId) : null;

    public static string? Answer(string text, ClientLunchPortions.Target? target, ClientKnowledge knowledge, out ClientMealSuggestion? suggestion)
    {
        suggestion = null;
        // Meat, cheese or an egg-free version is another recipe; this reference is only eggs, tomato and fat.
        if (Reference(text, knowledge) is not { } dish || Regex.IsMatch(text, "لحم|جاج|جبن|نقانق|سجق|بدون بيض|بلا بيض")) return null;
        var name = Regex.IsMatch(text, "شكشوك|shaksh", RegexOptions.IgnoreCase) ? "شكشوكة" : "جزمز";
        var bread = Regex.IsMatch(text, "خبز|رغيف") && !Regex.IsMatch(text, "(?:بدون|بلا) (?:ال)?(?:خبز|رغيف)") ? knowledge.GetFood(BreadId) : null;
        var loaf = Regex.IsMatch(text, "(?:نص|نصف) رغيف") ? .5m : Regex.IsMatch(text, "رغيفين") ? 2m : 1m;
        static int Round(decimal calories) => (int)Math.Round(calories / 5) * 5;
        var breadGrams = LoafGrams * loaf;
        var breadCalories = bread is null ? 0 : Round(bread.KcalPer100g * breadGrams / 100);
        var perEgg = dish.KcalPer100g * GramsPerEgg / 100;
        var personal = target is { Calories: >= 250 and <= 1800 } && !Regex.IsMatch(text, "فطور|عشاء|العشا|breakfast|dinner", RegexOptions.IgnoreCase);
        // Without a target two eggs are shown as an ordinary example, never as a personal amount.
        var eggs = personal ? (int)Math.Clamp(Math.Floor((target!.Calories - breadCalories) / perEgg), 1, 4) : 2;
        var grams = eggs * GramsPerEgg;
        var dishCalories = Round(dish.KcalPer100g * grams / 100);
        var components = new List<ClientSuggestedMeal.Component> { new(name, grams, dish) };
        if (bread is not null) components.Add(new("خبز عربي", breadGrams, bread));
        var meal = ClientSuggestedMeal.Create(name, components);
        if (personal) suggestion = meal;
        var eggText = eggs switch { 1 => "بيضة وحدة", 2 => "بيضتين", _ => $"{eggs} بيضات" };
        return (personal && !ClientLunchPortions.IsLunch(text) ? "بافتراض إن هاي وجبة الغداء؛ إذا لوجبة ثانية احكيلي قبل اعتماد الكمية.\n" : "") +
            $"**{(personal ? "ممكن تاكل" : "كمثال لحصة عادية")} حوالي {dishCalories + breadCalories} سعرة**" + (meal.Protein is { } protein ? $" (بروتين حوالي {protein:0} غرام)" : "") + ":\n" +
            $"- {name} (بيض مع بندورة): {grams} غرام، يعني حصة فيها {eggText} ≈ {dishCalories} سعرة\n" +
            (bread is null ? "" : $"- خبز عربي: {breadGrams:0.#} غرام ({(loaf == .5m ? "نص رغيف" : loaf == 2 ? "رغيفين" : "رغيف وسط")}) ≈ {breadCalories} سعرة\n") +
            (personal ? target!.Estimated ? $"قدرت الغداء بحوالي {target.Calories} سعرة (35% من {target.DailyCalories} سعرة باليوم).\n" : $"هدف الغداء بخطتك {target.Calories} سعرة.\n"
                : "ما عندي هدف سعرات معتمد لهاي الوجبة، فهذا مثال عام مش حصة شخصية.\n") +
            "الرقم تقديري، والزيت أكثر إشي بيغيّره. إذا طبختكم فيها إشي ثاني غير البيض والبندورة احكيلي." +
            $"\nالمرجع: USDA FoodData Central (FDC ID: {dish.Id}{(bread is null ? "" : ", " + bread.Id)}).";
    }
}
