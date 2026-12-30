using System.Text.RegularExpressions;
using LIFT.Models;

namespace LIFT.Services;

/// <summary>
/// Stuffed vegetables counted by the piece. The model once counted "rice and meat" as meat alone, so the rice, meat,
/// vegetable and sauce of one piece are fixed here.
/// </summary>
public static class ClientStuffedPortions
{
    public const string Pattern = @"(?<!\p{L})(?:و|ب|بال|ال)?(?:محشي|محاشي|يبرق|ورق (?:ال)?(?:عنب|دوالي))(?!\p{L})";
    public const string Question = "شو نوع المحشي: كوسا، باذنجان، ملفوف ولا ورق عنب؟ وباللحمة ولا رز بس؟";
    public const string MeatQuestion = "المحشي باللحمة ولا رز بس؟";
    private const string Kinds = "كوسا|باذنجان|بتنجان|ملفوف|عنب|دوالي|يبرق|فليفل[ةه]";
    private const string NoMeat = @"(?:بدون|بلا|من دون|ما في(?:ها|ه)?|مافي) (?:ال)?لحم|بدونهم|من دونهم|ولا واحد|(?<!\p{L})(?:ال)?(?:رز|أرز|ارز) (?:بس|فقط)|نباتي";

    public sealed record Part(long FoodId, string Label, decimal Grams);
    public sealed record Piece(string Name, string Unit, int Example, Part[] Parts, bool KindAssumed = false)
    {
        public decimal Grams => Parts.Sum(x => x.Grams);
    }

    /// <summary>A whole stuffed chicken or lamb, and sheikh el-mahshi, are other dishes.</summary>
    public static bool Matches(string text) => Regex.IsMatch(text, Pattern) && !Regex.IsMatch(text, @"شيخ (?:ال)?محشي|(?:دجاج[ةه]?|جاج[ةه]?|فراخ|خروف|حمام|كب[ةه]) (?:ال)?محشي");
    private static bool StatesKind(string text) => Regex.IsMatch(text, Kinds);
    private static bool StatesMeat(string text) => Regex.IsMatch(text, "لحم|جاج|" + NoMeat);
    public static bool Describes(string text) => StatesKind(text) || StatesMeat(text);

    public static string? Missing(string text) => StatesMeat(text) ? null : StatesKind(text) ? MeatQuestion : Question;

    /// <summary>One piece of every kind named in the text; medium zucchini when none is named.</summary>
    public static Piece[] Pieces(string text)
    {
        bool Has(string pattern) => Regex.IsMatch(text, pattern);
        var meat = !Has(NoMeat);
        var filling = meat ? "باللحمة" : "بالرز";
        var size = Has("صغير|صغار") ? .6m : Has("كبير|كبار") ? 1.5m : 1m;
        Piece Vegetable(string name, long id, bool assumed = false) => new($"محشي {name} {filling}", "حبة", 3, meat
            ? [new(id, name, 50 * size), new(2708403, "رز", 28 * size), new(2705854, "لحمة مفرومة", 14 * size), new(2709721, "بندورة", 8 * size)]
            : [new(id, name, 52 * size), new(2708403, "رز", 40 * size), new(2709721, "بندورة", 8 * size)], assumed);
        var pieces = new List<Piece>();
        if (Has("كوسا")) pieces.Add(Vegetable("كوسا", 2709997));
        if (Has("باذنجان|بتنجان")) pieces.Add(Vegetable("باذنجان", 2709930));
        if (Has("عنب|دوالي|يبرق")) pieces.Add(new($"ورق عنب {filling}", "حبة", 10, [new(meat ? 2706621 : 2709064, $"ورق عنب {filling}", 21)]));
        // There is no meatless cabbage-roll reference; the meat one would overstate it.
        if (Has("ملفوف") && meat) pieces.Add(new("ملفوف باللحمة", "لفة", 8, [new(2706620, "ملفوف باللحمة", 35)]));
        if (Has("فليفل[ةه]")) pieces.Add(new($"فليفلة محشية {filling}", "حبة", 2, [new(meat ? 2709073 : 2709074, $"فليفلة محشية {filling}", 149)]));
        if (pieces.Count == 0 && !StatesKind(text)) pieces.Add(Vegetable("كوسا", 2709997, true));
        return pieces.ToArray();
    }

    /// <summary>
    /// "3 كوسا و5 ورق عنب": how many pieces the client named, one number per kind. Only replies count, because a number in
    /// the first message is usually how many were cooked.
    /// </summary>
    private static int[]? StatedCounts(string text, Piece[] pieces)
    {
        var reply = text.Split('\n').Skip(1).LastOrDefault(x => Regex.IsMatch(x, @"[0-9٠-٩]|حبتين|لفتين") && !Regex.IsMatch(x, "طبخنا|عملنا|غرام|غم|سعر"));
        if (reply is null) return null;
        reply = string.Concat(reply.Select(c => c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') : c));
        reply = Regex.Replace(reply, "حبتين|لفتين", "2 حبة");
        const string number = @"(?<![0-9])([0-9]{1,2})(?![0-9])";
        int? Of(string kind) => Regex.Match(reply, number + @"\s*(?:(?:حب[ةه]|حبات|لف[ةه]|لفات)\s*)?(?:من\s+)?(?:(?:ال)?محشي\s+)?(?:ورق\s+)?(?:ال)?(?:" + kind + ")") is { Success: true } match
            ? int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : null;
        var counts = pieces.Select(x => Of(x.Name.Contains("كوسا") ? "كوسا" : x.Name.Contains("باذنجان") ? "باذنجان|بتنجان" : x.Name.Contains("ورق") ? "عنب|دوالي|يبرق" : x.Name.Contains("ملفوف") ? "ملفوف" : "فليفل[ةه]")).ToArray();
        if (pieces.Length == 1 && counts[0] is null && Regex.Matches(reply, number) is { Count: 1 } only)
            counts[0] = int.Parse(only[0].Value, System.Globalization.CultureInfo.InvariantCulture);
        return counts.All(x => x is >= 1 and <= 40) ? counts.Select(x => x!.Value).ToArray() : null;
    }

    private static int Round(decimal calories) => (int)Math.Round(calories / 5) * 5;

    /// <summary>The ingredients of a serving with the given weight, for a calorie question that names no piece count.</summary>
    public static IReadOnlyList<ClientMealEstimate.Line> Lines(string text, decimal grams, ClientKnowledge knowledge)
    {
        if (Pieces(text) is not { Length: > 0 } pieces) return [];
        var share = grams / pieces.Length;
        var lines = new List<ClientMealEstimate.Line>();
        foreach (var piece in pieces)
            foreach (var part in piece.Parts)
            {
                if (knowledge.GetFood(part.FoodId) is not { } food) return [];
                var weight = part.Grams * share / piece.Grams;
                lines.Add(new(part.Label, (int)Math.Round(weight), Round(food.KcalPer100g * weight / 100), (food.ProteinPer100g ?? 0) * weight / 100));
            }
        return lines;
    }

    public static string? Answer(string text, ClientLunchPortions.Target? target, ClientKnowledge knowledge, out ClientMealSuggestion? suggestion)
    {
        suggestion = null;
        // A chicken filling or side has no reference here.
        if (!Matches(text) || Regex.IsMatch(text, "جاج") || Pieces(text) is not { Length: > 0 } pieces ||
            pieces.SelectMany(x => x.Parts).Any(x => knowledge.GetFood(x.FoodId) is null)) return null;
        ClientKnowledge.Food Food(Part part) => knowledge.GetFood(part.FoodId)!;
        decimal Exact(Piece piece) => piece.Parts.Sum(x => Food(x).KcalPer100g * x.Grams / 100);
        var source = "\nالمرجع: USDA FoodData Central (FDC ID: " + string.Join(", ", pieces.SelectMany(x => x.Parts).Select(x => x.FoodId).Distinct()) + ").";
        const string note = "\nالرقم تقديري، وبيختلف حسب حجم الحبة وكمية الزيت واللحمة. إذا حباتكم أصغر أو أكبر احكيلي.";
        if (StatedCounts(text, pieces) is { } counts)
        {
            var chosen = pieces.SelectMany((x, i) => x.Parts.Select(p => new ClientSuggestedMeal.Component(pieces.Length > 1 ? $"{p.Label} ({x.Name})" : p.Label, p.Grams * counts[i], Food(p)))).ToArray();
            suggestion = ClientSuggestedMeal.Create(string.Join(" + ", pieces.Select(x => x.Name)), chosen);
            var each = pieces.Select((x, i) => (Text: $"- {x.Name}: {Count(counts[i], x.Unit)} ({x.Grams * counts[i]:0} غرام)", Calories: Round(Exact(x) * counts[i]))).ToArray();
            return $"**المجموع ≈ {each.Sum(x => x.Calories)} سعرة**" + (suggestion.Protein is { } total ? $" (بروتين حوالي {total:0} غرام)" : "") + "\n" +
                string.Join("\n", each.Select(x => $"{x.Text} ≈ {x.Calories} سعرة")) + note + source;
        }
        if (pieces.Length > 1)
            return "**سعرات الحبة الوحدة من كل نوع:**\n" + string.Join("\n", pieces.Select(x => $"- {x.Name}: {x.Unit} ({x.Grams:0} غرام) ≈ {Round(Exact(x))} سعرة")) +
                "\nاحكيلي كم حبة بدك من كل نوع، مثل «3 كوسا و5 ورق عنب»، وبجمعلك إياهم." + note + source;
        var one = pieces[0];
        var salad = Regex.IsMatch(text, "سلط[ةه]") && !Regex.IsMatch(text, "(?:بلا|بدون|ما في|مافي|ما معها) سلط") ? knowledge.GetFood(2709822) : null;
        var saladCalories = salad is null ? 0 : Round(salad.KcalPer100g * 75 / 100);
        var personal = target is { Calories: >= 250 and <= 1800 } && !Regex.IsMatch(text, "فطور|عشاء|العشا|breakfast|dinner", RegexOptions.IgnoreCase);
        // At most about half a kilogram, however large the target is.
        var count = personal ? (int)Math.Clamp(Math.Floor((target!.Calories - saladCalories) / Exact(one)), 1, Math.Max(1, Math.Floor(500 / one.Grams))) : one.Example;
        var rows = one.Parts.Select(x => (x.Label, Grams: x.Grams * count, Calories: Round(Food(x).KcalPer100g * x.Grams * count / 100), Food: Food(x))).ToList();
        if (salad is not null) rows.Add(("سلطة بدون تتبيلة", 75, saladCalories, salad));
        var meal = ClientSuggestedMeal.Create(one.Name, rows.Select(x => new ClientSuggestedMeal.Component(x.Label, x.Grams, x.Food)));
        if (personal) suggestion = meal;
        return (one.KindAssumed ? "حسبتها على محشي كوسا وسط؛ إذا نوع ثاني (باذنجان، ملفوف، ورق عنب) احكيلي.\n" : "") +
            (personal && !ClientLunchPortions.IsLunch(text) ? "بافتراض إن هاي وجبة الغداء؛ إذا لوجبة ثانية احكيلي قبل اعتماد الكمية.\n" : "") +
            $"**{(personal ? "ممكن تاكل" : "كمثال لحصة عادية:")} {Count(count, one.Unit)} ≈ {rows.Sum(x => x.Calories)} سعرة**" + (meal.Protein is { } protein ? $" (بروتين حوالي {protein:0} غرام)" : "") + "\n" +
            $"{one.Name}: ال{one.Unit} الوحدة حوالي {one.Grams:0} غرام ≈ {Round(Exact(one))} سعرة.\n" +
            string.Join("\n", rows.Select(x => $"- {x.Label}: {x.Grams:0} غرام ≈ {x.Calories} سعرة")) + "\n" +
            (personal ? target!.Estimated ? $"قدرت الغداء بحوالي {target.Calories} سعرة (35% من {target.DailyCalories} سعرة باليوم)." : $"هدف الغداء بخطتك {target.Calories} سعرة."
                : "ما عندي هدف سعرات معتمد لهاي الوجبة، فهذا مثال عام مش حصة شخصية.") + note + source;
    }

    private static string Count(int count, string unit) => (count, unit) switch
    {
        (1, "لفة") => "لفة وحدة", (2, "لفة") => "لفتين", (<= 10, "لفة") => $"{count} لفات",
        (1, _) => "حبة وحدة", (2, _) => "حبتين", (<= 10, _) => $"{count} حبات", _ => $"{count} {unit}"
    };
}
