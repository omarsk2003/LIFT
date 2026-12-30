using System.Text.RegularExpressions;
using LIFT.Models;

namespace LIFT.Services;

/// <summary>
/// Answers "how many pieces" for home-made filled pastries. Each reference is the whole pastry, so the dough is always
/// counted together with its filling.
/// </summary>
public static class ClientPastryPortions
{
    public const string Pattern = "معجنات|معجن[هة]|فطاير|فطائر|فطير[هة]|صفيح[هة]|سمبوس[كةه]|سنبوس[كةه]|fatayer|sfiha|sambousek|savou?ry pastr(?:y|ies)";
    public const string FillingQuestion = "شو حشوة المعجنات؟ لحمة، دجاج، جبنة، سبانخ ولا خضار؟";
    public const int PieceGrams = 85, SmallPieceGrams = 35;

    public static bool Matches(string text) => Regex.IsMatch(text, Pattern, RegexOptions.IgnoreCase);

    public static bool MentionsFilling(string text) => Regex.IsMatch(text,
        "لحم|جاج|جبن|قشقوان|سبانخ|خضار|خضروات|خضراوات|زعتر|بطاطا|بطاطس|meat|beef|lamb|chicken|cheese|spinach|vegetable", RegexOptions.IgnoreCase);

    /// <summary>The whole-pastry reference for the stated filling, or null when there is none.</summary>
    public static (long Id, string Name)? Reference(string text)
    {
        bool Has(string pattern) => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase);
        if (Has("لحم|meat|beef|lamb") && !Has("(?:بدون|بلا|من دون) (?:ال)?لحم|meatless")) return (2708728, "معجنات باللحمة");
        if (Has("جاج|chicken")) return (2708728, "معجنات بالدجاج");
        if (Has("سبانخ|spinach")) return (2708729, "معجنات بالسبانخ");
        if (Has("جبن|قشقوان|cheese")) return (2708726, "معجنات بالجبنة");
        if (Has("خضار|خضروات|خضراوات|vegetable")) return (2708735, "معجنات بالخضار");
        return null;
    }

    /// <summary>A short "how many calories is that?" which names no food of its own.</summary>
    public static bool AsksCaloriesOfSameMeal(string text) => text.Length <= 60 && Regex.IsMatch(text.Trim(),
        @"^(?:(?:طيب|يعني|و?هدول|و?هاي|و?هيك|كلهم|بطلع|بطلعو|بطلعوا|بيطلع|بيطلعو|بيطلعوا|فيهم|فيها)[\s،]+)*(?:كم|اكم|قديش)\s+(?:سعر(?:[ةه]|ات)|كالوري|السعرات)(?:\s+(?:حراري[ةه]|تقريبا|تقريباً|تقريبًا|بطلعو|بطلعوا|بيطلعو|بيطلعوا|فيهم|فيها|هيك|هدول|هاي|كلهم))*\s*[؟?.!]*$");

    public static string? Answer(string text, ClientLunchPortions.Target? target, ClientKnowledge knowledge, out ClientMealSuggestion? suggestion)
    {
        suggestion = null;
        if (!Matches(text) || Reference(text) is not { } reference || knowledge.GetFood(reference.Id) is not { } food) return null;
        // Two fillings in one question are two foods; one reference cannot stand for both.
        if (Regex.IsMatch(text, "لحم|جاج") && Regex.IsMatch(text, "جبن|قشقوان|سبانخ")) return null;
        var small = Regex.IsMatch(text, "صغير|صغار|ميني|\\b(?:small|mini)\\b", RegexOptions.IgnoreCase);
        var size = small ? SmallPieceGrams : PieceGrams;
        int Calories(decimal pieces) => (int)Math.Round(food.KcalPer100g * size * pieces / 100 / 5) * 5;
        var piece = $"القطعة {(small ? "الصغيرة" : "الوسط")} (حوالي {size} غرام مع العجين والحشوة) ≈ {Calories(1)} سعرة.";
        var closing = "\nالرقم تقديري، وبيختلف حسب حجم القطعة وكمية الزيت والحشوة. إذا قطعكم أصغر أو أكبر احكيلي وزنها التقريبي." +
            "\nالمرجع: USDA FoodData Central (FDC ID: " + food.Id + ").";
        // The stored target is for lunch; it says nothing about breakfast or dinner.
        var otherMeal = Regex.IsMatch(text, "فطور|عشاء|العشا|breakfast|dinner", RegexOptions.IgnoreCase);
        if (target is null || otherMeal || target.Calories is < 250 or > 1800)
            return $"**{reference.Name}:** {piece}\n- قطعة واحدة ≈ {Calories(1)} سعرة\n- قطعتين ≈ {Calories(2)} سعرة\n- 3 قطع ≈ {Calories(3)} سعرة\n" +
                "ما عندي هدف سعرات معتمد لهاي الوجبة، فاختار العدد حسب سعرات وجبتك، أو احكيلي الرقم المخصص إلها بخطتك." + closing;
        // Half pieces keep the portion within the target instead of rounding above it.
        var pieces = Math.Clamp(Math.Floor(target.Calories / (food.KcalPer100g * size / 100) * 2) / 2, .5m, small ? 8m : 4m);
        if (small) pieces = Math.Max(1, Math.Floor(pieces));
        var grams = size * pieces;
        suggestion = ClientSuggestedMeal.Create(reference.Name, [new(reference.Name, grams, food)]);
        return (ClientLunchPortions.IsLunch(text) ? "" : "بافتراض إن هاي وجبة الغداء؛ إذا لوجبة ثانية احكيلي قبل اعتماد الكمية.\n") +
            $"**ممكن تاكل {Count(pieces)} تقريبًا ≈ {Calories(pieces)} سعرة**" + (suggestion.Protein is { } protein ? $" (بروتين حوالي {protein:0} غرام)" : "") + ".\n" +
            $"- {reference.Name}: {piece}\n" +
            (target.Estimated ? $"- قدرت الغداء بحوالي {target.Calories} سعرة (35% من {target.DailyCalories} سعرة باليوم)." : $"- هدف الغداء بخطتك {target.Calories} سعرة.") +
            closing + "\nبعد الأكل احكيلي «أكلت نفس الوجبة» أو كم قطعة أكلت فعليًا عشان أسجلها.";
    }

    private static string Count(decimal pieces)
    {
        var half = pieces % 1 != 0;
        var name = (int)pieces switch { 0 => "", 1 => half ? "قطعة" : "قطعة واحدة", 2 => "قطعتين", var n => $"{n} قطع" };
        return name.Length == 0 ? "نص قطعة" : half ? name + " ونص" : name;
    }
}
