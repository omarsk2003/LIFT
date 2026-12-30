using System.Globalization;
using System.Text.RegularExpressions;
using LIFT.Models;

namespace LIFT.Services;

public static class ClientLunchPortions
{
    public sealed record Target(int Calories, bool Estimated, int? DailyCalories, bool FromUser = false);
    public sealed record Item(ClientKnowledge.Food Food, string Name, int Grams, string Measure)
    {
        public decimal Calories => Food.KcalPer100g * Grams / 100;
    }

    public static Target? Resolve(int? dailyCalories, IReadOnlyList<NutritionPlanMeal> meals, DateOnly today)
    {
        var lunches = meals.Where(x => Regex.IsMatch(x.MealName, @"\blunch\b|غداء|غدا|الغداء|الغدا", RegexOptions.IgnoreCase)).ToArray();
        var day = ((int)today.DayOfWeek + 6) % 7 + 1;
        var numberedDays = meals.Select(x => Regex.Match(x.MealName, @"\bDay\s+(?<day>\d+)\b", RegexOptions.IgnoreCase))
            .Where(x => x.Success).Select(x => x.Groups["day"].Value).Distinct().ToArray();
        // A daily plan uses Day 1 regardless of the weekday on which the client follows it.
        if (numberedDays is ["1"]) day = 1;
        var forToday = lunches.Where(x => Regex.IsMatch(x.MealName, $@"\bDay\s+{day}\b", RegexOptions.IgnoreCase)).ToArray();
        if (forToday.Length > 0) lunches = forToday;
        else if (lunches.Any(x => Regex.IsMatch(x.MealName, @"\bDay\s+\d+\b", RegexOptions.IgnoreCase))) lunches = [];
        var amounts = lunches.Select(x => ReadCalories(x.Description) ?? ReadCalories(x.MealName)).ToArray();
        if (amounts.Length > 0 && amounts.All(x => x.HasValue) && amounts.Distinct().Count() == 1 &&
            (dailyCalories is null || amounts[0] <= dailyCalories))
            return new(amounts[0]!.Value, false, dailyCalories);
        if (dailyCalories is >= 1200 and <= 5000)
            return new((int)Math.Round(dailyCalories.Value * .35m / 5, MidpointRounding.AwayFromZero) * 5, true, dailyCalories);
        return null;
    }

    private static int? ReadCalories(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = string.Concat(text.Select(c => char.GetNumericValue(c) is >= 0 and <= 9
            ? (char)('0' + (int)char.GetNumericValue(c)) : c));
        var matches = Regex.Matches(text, @"(?:^|\n)\s*(?:(?:total|calories|السعرات(?: الحرارية)?|المجموع)\s*[:：]?\s*)?(?<n>\d{2,4})\s*(?:kcal|calories|سعرات|سعرة)|(?:^|\n)\s*(?:calories|السعرات(?: الحرارية)?)\s*[:：]\s*(?<n>\d{2,4})", RegexOptions.IgnoreCase);
        var values = matches.Select(m => int.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture)).Distinct().ToArray();
        return values is [>= 150 and <= 2000] ? values[0] : null;
    }

    public static bool IsLunch(string text) => Regex.IsMatch(text, "غدا|غذاء|الغدا|lunch", RegexOptions.IgnoreCase)
        && !Regex.IsMatch(text, "فطور|عشاء|العشا|breakfast|dinner", RegexOptions.IgnoreCase);

    public static string? Answer(string text, Target? target, ClientKnowledge knowledge)
        => Answer(text, target, knowledge, out _);

    public static string? Answer(string text, Target? target, ClientKnowledge knowledge, out ClientMealSuggestion? suggestion,
        bool allowUnspecifiedMeal = false)
    {
        suggestion = null;
        var mansaf = Regex.IsMatch(text, "منسف|mansaf", RegexOptions.IgnoreCase);
        var kabsa = Regex.IsMatch(text, "كبسة|كبسه|kabsa|kabsah", RegexOptions.IgnoreCase);
        var maqluba = Regex.IsMatch(text, "مقلوبة|مقلوبه|maqluba", RegexOptions.IgnoreCase);
        var title = mansaf ? "منسف" : kabsa ? "كبسة" : "مقلوبة";
        if (new[] { mansaf, kabsa, maqluba }.Count(x => x) != 1 ||
            !IsLunch(text) && (!allowUnspecifiedMeal || Regex.IsMatch(text, "فطور|عشاء|العشا|breakfast|dinner", RegexOptions.IgnoreCase))) return null;
        if (Regex.IsMatch(text, "بدون (?:دجاج|لحم|رز|بروتين)|نباتي|سمك|تونة|تونه|ما في (?:رز|لحم|دجاج)")) return null;
        var chicken = Regex.IsMatch(text, "دجاج|جاج|chicken", RegexOptions.IgnoreCase);
        var meat = Regex.IsMatch(text, "لحم|meat|lamb", RegexOptions.IgnoreCase);
        if (chicken == meat && !mansaf) return null;
        if (target is null)
            return $"بخصوص {title}، ما عندي هدف معتمد للغداء أحسب عليه حصة شخصية. كم سعرة مخصصة لغداك بخطتك؟ احكيلي الرقم عشان أحسب الرز بالملاعق مع باقي المكونات.";
        if (target.Calories < 250 || target.Calories > 1800) return null;
        var items = BuildRiceDish(text, target.Calories, knowledge, out var question);
        if (items is null) return question is null ? null : $"بخصوص {title}، عشان أحدد كمية الرز بالملاعق: " + question;
        var answer = Format(target, [(title, items)], out suggestion);
        return (!IsLunch(text) ? "بافتراض إن هاي وجبة الغداء؛ إذا لوجبة ثانية احكيلي قبل اعتماد الكمية.\n" : "") +
            $"**حصة {title}:**\n" + answer;
    }

    internal static List<Item>? BuildRiceDish(string text, int budget, ClientKnowledge knowledge, out string? question)
    {
        question = null;
        var mansaf = Regex.IsMatch(text, "منسف|mansaf", RegexOptions.IgnoreCase);
        var maqluba = Regex.IsMatch(text, "مقلوبة|مقلوبه|maqluba", RegexOptions.IgnoreCase);
        var chicken = Regex.IsMatch(text, "دجاج|جاج|chicken", RegexOptions.IgnoreCase);
        var meat = Regex.IsMatch(text, "لحم|meat|lamb", RegexOptions.IgnoreCase);
        if (chicken == meat && !mansaf)
        {
            question = "الطبخة بالدجاج ولا باللحم؟";
            return null;
        }

        var salad = Regex.IsMatch(text, "سلط[هة]|salad", RegexOptions.IgnoreCase) &&
            !Regex.IsMatch(text, "بلا سلط|بدون سلط|ما في سلط|مافي سلط|مش مع سلط|ما معها سلط");
        var eggplant = maqluba && Regex.IsMatch(text, "باذنجان|بتنجان|eggplant", RegexOptions.IgnoreCase);
        var cauliflower = maqluba && Regex.IsMatch(text, "زهر[هة]|قرنبيط|cauliflower", RegexOptions.IgnoreCase);
        var noVegetables = Regex.IsMatch(text, "بدون خضار|بلا خضار|دون خضار|رز ودجاج بس|rice and chicken only|no vegetables", RegexOptions.IgnoreCase);
        if (maqluba && !eggplant && !cauliflower && !noVegetables)
        {
            question = "المقلوبة فيها باذنجان أو زهرة أو خضار ثانية؟ عشان أحسب السعرات حسب مكونات طبختكم.";
            return null;
        }
        var sauce = mansaf && !Regex.IsMatch(text, "بدون جميد|بلا جميد|ما في جميد");
        var plainRice = Regex.IsMatch(text, "بدون زيت|بلا زيت|من دون زيت");
        var rice = knowledge.GetFood(plainRice ? 2708403 : 2708404);
        var protein = knowledge.GetFood(chicken ? 2705938 : 2705905);
        if (rice is null || protein is null) return null;
        var items = new List<Item>();
        void Add(long id, string name, int grams, string measure)
        {
            if (knowledge.GetFood(id) is { } food) items.Add(new(food, name, grams, measure));
        }
        if (salad) Add(2709822, "السلطة بدون تتبيلة", 100, "حوالي صحن صغير حسب نوع الخضار");
        if (eggplant) Add(plainRice ? 2709929 : 2709930, "الباذنجان المطبوخ", 100, "حوالي حفنة من القطع المطبوخة");
        if (cauliflower) Add(plainRice ? 2709897 : 2709902, "الزهرة المطبوخة", 100, "حوالي حفنة من الزهرات");
        if (sauce) Add(2705417, "صلصة الجميد (تقدير بلبن مخفف)", 100, "حوالي 7 ملاعق كبيرة");
        var available = budget - items.Sum(x => x.Calories);
        if (available < 150) return null;
        // Allocate energy between starch and edible protein, then round to practical five-gram weights.
        var proteinGrams = (int)Math.Round(available * .45m / protein.KcalPer100g * 100 / 5) * 5;
        var riceGrams = (int)Math.Round((available - protein.KcalPer100g * proteinGrams / 100) / rice.KcalPer100g * 100 / 5) * 5;
        if (proteinGrams < 50 || riceGrams < 40 || proteinGrams > 350 || riceGrams > 500) return null;
        items.Insert(0, new(protein, chicken ? "الدجاج المطبوخ دون عظم" : "لحم الغنم المطبوخ دون عظم", proteinGrams,
            $"حوالي {proteinGrams / 100m:0.#} قطعة بحجم راحة اليد (القطعة ≈ 100 غرام)"));
        items.Insert(0, new(rice, plainRice ? "الرز المطبوخ" : "الرز المطبوخ مع الزيت", riceGrams,
            $"حوالي {riceGrams / 10m:0.#} ملعقة كبيرة ممسوحة"));
        return items;
    }

    internal static string Format(Target target, IReadOnlyList<(string Title, List<Item> Items)> dishes, out ClientMealSuggestion suggestion)
    {
        var allItems = dishes.SelectMany(x => x.Items).ToArray();
        var total = allItems.Sum(x => x.Calories);
        suggestion = ClientSuggestedMeal.Create(string.Join(" + ", dishes.Select(x => x.Title)),
            allItems.Select(x => new ClientSuggestedMeal.Component(x.Name, x.Grams, x.Food)));
        var intro = target.FromUser ? $"هدف الغداء اللي حددته {target.Calories} سعرة." : target.Estimated
            ? $"خطتك اليومية {target.DailyCalories} سعرة، وما فيها رقم محدد للغداء. قدرت الغداء بحوالي {target.Calories} سعرة (35% من اليوم)."
            : $"هدف الغداء المسجل في خطتك {target.Calories} سعرة.";
        var sections = dishes.Select(dish =>
            (dishes.Count > 1 ? $"**{dish.Title} — {dish.Items.Sum(x => x.Grams)} غرام إجمالًا، {dish.Items.Sum(x => x.Calories):0} سعرة تقريبًا**\n" : "") +
            string.Join("\n", dish.Items.Select(x => $"- **{x.Name}:** {x.Grams} غرام — {x.Measure} — {x.Calories:0} سعرة تقريبًا.")));
        return intro + "\n\n" + (dishes.Count > 1 ? "وزّعت هدف الغداء على الأطباق مع بعض.\n\n" : "") +
            string.Join("\n\n", sections) +
            $"\n\n**المجموع التقريبي: {total:0} سعرة** (الهدف {target.Calories})." +
            (suggestion.Protein is { } grams ? $" البروتين حوالي {grams:0.#} غرام." : "") +
            "\nالحساب مبني على مراجع USDA FoodData Central للمكونات المطبوخة، والأوزان للجزء المأكول." +
            (allItems.Any(x => x.Food.Id == 0) ? " قيم الأطباق العربية المرجعية من Basaqr وآخرين (2025)، جدول 3." : "") +
            (allItems.Any(x => x.Food.Id == 2705417) ? " الجميد تقدير باستخدام اللبن العادي كمرجع تقريبي لأن تركيز الجميد الفعلي غير معروف." : "") +
            " كمية الزيت أو التتبيلة الإضافية قد تغير السعرات، ولذلك احسبها إذا كانت موجودة." +
            "\nبعد الأكل احكيلي «أكلت نفس الوجبة» أو «أكلت نص الوجبة» أو اذكر الكميات اللي أكلتها فعليًا عشان أسجلها.";
    }
}
