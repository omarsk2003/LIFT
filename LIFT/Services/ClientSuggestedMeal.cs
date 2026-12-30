using System.Text.RegularExpressions;
using System.Globalization;
using System.Text.Json;
using LIFT.Models;

namespace LIFT.Services;

public static class ClientSuggestedMeal
{
    public const string SuggestionTag = "meal_suggestion";
    public const string LoggedTag = "meal_suggestion_logged";
    public const string ClarifyTag = "meal_suggestion_clarify";
    public enum Confirmation { None, SamePortion, AdjustedPortion, Clarify }
    public sealed record Component(string Name, decimal Grams, ClientKnowledge.Food? Food);
    private sealed record NutrientComponent(string Name, decimal Grams, long? FoodId, decimal? Kcal,
        decimal? Protein, decimal? Carbs, decimal? Fat);
    private sealed record PortionSnapshot(string Title, NutrientComponent[] Items);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static ClientMealSuggestion Create(string title, IEnumerable<Component> components)
    {
        return Build(new(title, components.Select(x => new NutrientComponent(x.Name, x.Grams, x.Food?.Id,
            x.Food?.KcalPer100g, x.Food?.ProteinPer100g, x.Food?.CarbsPer100g, x.Food?.FatPer100g)).ToArray()));
    }

    private static ClientMealSuggestion Build(PortionSnapshot portion)
    {
        var items = portion.Items.Where(x => x.Grams > 0).ToArray();
        var quantified = items.Length > 0 && items.All(x => x.Kcal.HasValue);
        decimal? Macro(Func<NutrientComponent, decimal?> select) =>
            items.Length > 0 && items.All(x => select(x) is not null)
                ? Math.Round(items.Sum(x => select(x)!.Value * x.Grams / 100), 2)
                : null;
        return new()
        {
            ComponentsJson = JsonSerializer.Serialize(portion, Json),
            Description = portion.Title + " · " + string.Join("، ", items.Select(x => $"{x.Name} {x.Grams.ToString("0.##", CultureInfo.InvariantCulture)} غرام")) +
                (quantified ? " (حصة مؤكدة من اقتراح Lifty؛ القيم الغذائية تقديرية من مراجع المكونات)"
                    : " (حصة مؤكدة من اقتراح Lifty؛ القيم الغذائية غير مكتملة)"),
            Calories = quantified ? (int)Math.Round(items.Sum(x => x.Kcal!.Value * x.Grams / 100), MidpointRounding.AwayFromZero) : null,
            Protein = Macro(x => x.Protein), Carbs = Macro(x => x.Carbs), Fat = Macro(x => x.Fat)
        };
    }

    private static string Normalize(string text)
    {
        var normalized = Regex.Replace(text.Trim().ToLowerInvariant(), "[\u064B-\u065F\u0670ـ]", "")
            .Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ة', 'ه').Replace('٫', '.');
        return string.Concat(normalized.Select(c => char.GetNumericValue(c) is >= 0 and <= 9
            ? (char)('0' + (int)char.GetNumericValue(c)) : c));
    }

    private const string FoodWord = @"(?:ال)?(?:ارز|رز|rice|دجاج|جاج|chicken|لحمه|لحم|meat|lamb|سلطه|salad|باذنجان|بتنجان|eggplant|زهره|قرنبيط|cauliflower|جميد|لبن|jameed|خبز|رغيف|bread|شوربه|soup|حمص|hummus|فلافل|falafel)";
    private const string Number = @"\d{1,4}(?:[.,]\d{1,2})?";
    private const string Unit = @"(?:غرامات|غرام|جرامات|جرام|غم|غ|grams?|g|ملاعق(?:\s+كبيره)?|ملعقه(?:\s+كبيره)?|tablespoons?|tbsp)";
    private static readonly Regex WeightPattern = new(
        $@"(?<amount>{Number})\s*(?<unit>{Unit})\s*(?:من\s+)?(?<food>{FoodWord})(?![\p{{L}}])|(?<food>{FoodWord})(?![\p{{L}}])\s*(?:كان\s+|صار\s+|بس\s+)?[:：]?\s*(?<amount>{Number})\s*(?<unit>{Unit})(?![\p{{L}}])",
        RegexOptions.IgnoreCase);
    private static readonly Regex FractionPattern = new(@"(?:^|\s)(?<fraction>نصها|نصفها|ربعها|ثلثها)(?=$|\s|[،,.!؟?])|(?:^|\s)(?<fraction>نص|نصف|ربع|ثلث|half|quarter|one third)(?=\s+(?:من\s+)?(?:الوجبه|الحصه|الكميه|الصحن|the meal|the portion)|\s*$|[،,.!؟?])", RegexOptions.IgnoreCase);
    private static readonly Regex OmissionPattern = new($@"(?:بدون|بلا|ما\s*اكلت|without)\s+(?<food>{FoodWord})(?![\p{{L}}])", RegexOptions.IgnoreCase);

    public static bool HasAdjustment(string text)
    {
        var normalized = Normalize(text);
        return WeightPattern.IsMatch(normalized) || FractionPattern.IsMatch(normalized) || OmissionPattern.IsMatch(normalized);
    }

    private static string FoodKind(string name)
    {
        var normalized = Normalize(name);
        if (Regex.IsMatch(normalized, "ارز|رز|rice")) return "rice";
        if (Regex.IsMatch(normalized, "دجاج|جاج|chicken")) return "chicken";
        if (Regex.IsMatch(normalized, "لحم|meat|lamb")) return "meat";
        if (Regex.IsMatch(normalized, "سلطه|salad")) return "salad";
        if (Regex.IsMatch(normalized, "باذنجان|بتنجان|eggplant")) return "eggplant";
        if (Regex.IsMatch(normalized, "زهره|قرنبيط|cauliflower")) return "cauliflower";
        if (Regex.IsMatch(normalized, "جميد|لبن|jameed")) return "sauce";
        if (Regex.IsMatch(normalized, "خبز|رغيف|bread")) return "bread";
        if (Regex.IsMatch(normalized, "شوربه|soup")) return "soup";
        if (Regex.IsMatch(normalized, "حمص|hummus")) return "hummus";
        if (Regex.IsMatch(normalized, "فلافل|falafel")) return "falafel";
        return normalized;
    }

    private static PortionSnapshot? ReadSnapshot(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<PortionSnapshot>(json, Json); }
        catch (JsonException) { return null; }
    }

    private static PortionSnapshot? ReadLegacy(ClientMealSuggestion source, ClientKnowledge knowledge)
    {
        var parts = source.Description.Split(" · ", 2);
        if (parts.Length != 2) return null;
        var end = parts[1].LastIndexOf(" (حصة مؤكدة", StringComparison.Ordinal);
        if (end < 0) return null;
        var items = new List<Component>();
        foreach (var item in parts[1][..end].Split('،'))
        {
            var match = Regex.Match(item.Trim(), @"^(?<name>.+) (?<grams>\d+(?:\.\d+)?) غرام$");
            if (!match.Success || !decimal.TryParse(match.Groups["grams"].Value, CultureInfo.InvariantCulture, out var grams)) return null;
            var name = match.Groups["name"].Value;
            var foodId = name switch
            {
                "الرز المطبوخ مع الزيت" => 2708404,
                "الرز المطبوخ" => 2708403,
                "الدجاج المطبوخ دون عظم" => 2705938,
                "لحم الغنم المطبوخ دون عظم" => 2705905,
                "السلطة بدون تتبيلة" => 2709822,
                "صلصة الجميد (تقدير بلبن مخفف)" => 2705417,
                _ => 0
            };
            // Older vegetable records did not preserve the oil variant. Leave them unquantified.
            var food = foodId > 0 ? knowledge.GetFood(foodId) : null;
            items.Add(new(name, grams, food));
        }
        return ReadSnapshot(Create(parts[0], items).ComponentsJson);
    }

    public static ClientMealSuggestion? Adjust(ClientMealSuggestion source, string text, ClientKnowledge knowledge)
    {
        var stored = ReadSnapshot(source.ComponentsJson);
        var original = stored ?? ReadLegacy(source, knowledge);
        if (original is null) return null;
        var normalized = Normalize(text);
        var fraction = FractionPattern.Match(normalized);
        var factor = fraction.Success ? fraction.Groups["fraction"].Value switch
        {
            "ربع" or "ربعها" or "quarter" => .25m,
            "ثلث" or "ثلثها" or "one third" => 1m / 3,
            _ => .5m
        } : 1m;
        // Fractions always refer to the original proposal. Absolute corrections retain previously recorded components.
        var baseline = fraction.Success ? original : ReadSnapshot(source.LoggedComponentsJson) ?? original;
        var items = baseline.Items.Select(x => x with { Grams = Math.Round(x.Grams * factor, 2) }).ToArray();
        var weights = WeightPattern.Matches(normalized);
        var omissions = OmissionPattern.Matches(normalized);
        if (!fraction.Success && weights.Count == 0 && omissions.Count == 0) return null;
        var changed = new HashSet<int>();
        foreach (Match weight in weights)
        {
            var kind = FoodKind(weight.Groups["food"].Value);
            var indices = items.Select((item, index) => (item, index)).Where(pair => FoodKind(pair.item.Name) == kind).Select(pair => pair.index).ToArray();
            if (indices.Length != 1 || !decimal.TryParse(weight.Groups["amount"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out var grams)) return null;
            if (Regex.IsMatch(weight.Groups["unit"].Value, "ملعق|ملاعق|tablespoon|tbsp"))
            {
                if (kind != "rice") return null;
                grams *= 10;
            }
            if (grams > 2000 || !changed.Add(indices[0])) return null;
            items[indices[0]] = items[indices[0]] with { Grams = grams };
        }
        foreach (Match omitted in omissions)
        {
            var kind = FoodKind(omitted.Groups["food"].Value);
            var indices = items.Select((item, index) => (item, index)).Where(pair => FoodKind(pair.item.Name) == kind)
                .Select(pair => pair.index).ToArray();
            if (indices.Length != 1 || !changed.Add(indices[0])) return null;
            items[indices[0]] = items[indices[0]] with { Grams = 0 };
        }
        if (!fraction.Success && weights.Count > 0 &&
            Regex.IsMatch(normalized, @"(?:اكلت|تناولت)\s+(?:بس|فقط|only)\s+|\b(?:i ate|i had)\s+only\b|فقط\s*[.!؟?]*$"))
            items = items.Select((item, index) => changed.Contains(index) ? item : item with { Grams = 0 }).ToArray();
        if (items.All(x => x.Grams == 0)) return null;
        var result = Build(new(original.Title, items));
        if (stored is null && fraction.Success && weights.Count == 0 && omissions.Count == 0)
        {
            // Correctly scale legacy totals even if a prior reference variant is no longer identifiable.
            result.Calories = source.Calories is { } kcal ? (int)Math.Round(kcal * factor, MidpointRounding.AwayFromZero) : null;
            result.Protein = source.Protein is { } protein ? Math.Round(protein * factor, 2) : null;
            result.Carbs = source.Carbs is { } carbs ? Math.Round(carbs * factor, 2) : null;
            result.Fat = source.Fat is { } fat ? Math.Round(fat * factor, 2) : null;
        }
        return result;
    }

    public static string AdjustmentNote(string text)
    {
        var arabic = AiResponseLanguage.IsArabic(text);
        var normalized = Normalize(text);
        if (!WeightPattern.IsMatch(normalized) || Regex.IsMatch(normalized, @"(?:اكلت|تناولت)\s+(?:بس|فقط|only)\s+|\b(?:i ate|i had)\s+only\b|فقط\s*[.!؟?]*$")) return "";
        return FractionPattern.IsMatch(normalized)
            ? (arabic ? "\nحسبت باقي المكونات حسب نسبة الحصة اللي ذكرتها." : "\nI scaled the other ingredients to the portion fraction you specified.")
            : (arabic ? "\nحسبت المكونات اللي ما ذكرتها بالكميات السابقة؛ خبرني إذا تغيرت كمان." : "\nI kept the previous amounts for ingredients you did not mention. Tell me if those changed too.");
    }

    public static ClientMealSuggestion FromPhoto(ClientPhotoMeal.Reply reply, ClientKnowledge knowledge) =>
        Create(reply.Title, reply.Items.Select(item => new Component(item.Name, item.Grams, PhotoFood(item, knowledge))));

    private static ClientKnowledge.Food? PhotoFood(ClientPhotoMeal.Portion item, ClientKnowledge knowledge)
    {
        var name = item.Name;
        long? id = item.Kind == "rice" ? (Regex.IsMatch(name, "بدون زيت|بلا زيت") ? 2708403 : 2708404)
            : Regex.IsMatch(name, "^شورب[هة] العدس$|^شورب[هة] عدس$") ? 2707462
            : Regex.IsMatch(name, "^حمص(?: بالطحين[هة])?$") ? 2707402
            : Regex.IsMatch(name, "^فلافل$") ? 2707408
            : Regex.IsMatch(name, "^خبز عربي$|^رغيف عربي$|^خبز بيتا$") ? 2707616
            : Regex.IsMatch(name, "^سلط[هة](?: خضار| خضراء| بدون تتبيلة)?$") ? 2709822
            : Regex.IsMatch(name, "^دجاج(?: مطبوخ| دون عظم)?$") ? 2705938
            : Regex.IsMatch(name, "^صدر دجاج(?: مشوي| مطبوخ)?$") ? 2705956
            : Regex.IsMatch(name, "^لحم غنم(?: مطبوخ)?$") ? 2705905
            : null;
        return id.HasValue ? knowledge.GetFood(id.Value) : null;
    }

    public static Confirmation Recognize(string text, bool followsClarification = false)
    {
        var normalized = Normalize(text);
        if (Regex.IsMatch(normalized, @"^(?:لا\s*[،,]?\s*)?(?:ما\s*اكلت|ما\s*اكلتها|لم اكل|مش اكلت)|لسا|لسه|لم اتناول|didn't eat|did not eat|haven't eaten|رح اكل|ساكل|بدي اكل|سوف|(?:^|\s)(?:اذا|لو|هل)\s+(?:اكلت|تناولت)|\bif i ate\b"))
            return Confirmation.None;
        if (Regex.IsMatch(normalized, "[؟?]") &&
            !Regex.IsMatch(normalized, "كم.{0,18}(?:ضايل|ضل|باقي|متبقي|سعر)|قديش.{0,18}(?:ضايل|ضل|باقي|متبقي)|calories.{0,12}left|how many calories"))
            return Confirmation.None;
        var past = Regex.IsMatch(normalized, @"اكلت|تناولت|خلصت الوجبه|\bi ate\b|\bi finished\b|\bhad the\b");
        var reference = Regex.IsMatch(normalized, @"نفس|الوجبه|الحصه|الكميه|اكلتها|تناولتها|اقتراح|اقترحت|الصحن|the meal|the portion|same|suggested|it\b");
        if (HasAdjustment(normalized) && (past || followsClarification || Regex.IsMatch(normalized, "عدل|صحح|غيرت|تصحيح|correct|change")) &&
            !Regex.IsMatch(normalized, "وجب[هة] ثاني[هة]?|وجب[هة] تاني[هة]?|another meal|different meal"))
            return Confirmation.AdjustedPortion;
        if (!past && !Regex.IsMatch(normalized, "سجلها|سجل الوجبه|log it|log the meal"))
            return Confirmation.None;
        if (Regex.IsMatch(normalized, @"نص|نصف|ربع|ثلث|جزء|بعض|اقل|اكثر|زياده|بدون|غيرت|ضيفت|اضفت|ثاني[هه]?|تاني[هه]?|مختلف|بدل|بس الرز|بس الدجاج|\d|[٠-٩]|امبارح|مبارح|بالامس|yesterday|half|less|more|only|instead|different"))
            return reference ? Confirmation.Clarify : Confirmation.None;
        if (!past) return Confirmation.Clarify;
        if (!reference) return Regex.IsMatch(normalized, @"^(?:خلص\s+|تمام\s+)?اكلت[.! ]*$|^i ate[.! ]*$")
            ? Confirmation.Clarify : Confirmation.None;
        return Confirmation.SamePortion;
    }

    public static bool ExplicitReference(string text) =>
        Regex.IsMatch(text, "نفس الوجب|نفس الحص|نفس الكمي|اقترحتها|اقترحته|الوجبة.{0,20}اقترح|نص الوجب|نصف الوجب|suggested meal|same meal|same portion",
            RegexOptions.IgnoreCase);

    public static string DailyBalance(int? target, IReadOnlyCollection<ClientFoodEntry> entries, bool arabic = true)
    {
        var consumed = entries.Sum(x => x.Calories ?? 0);
        if (!arabic)
        {
            var english = $"\n**Calories logged today: {consumed} kcal.**";
            if (target is not > 0) return english + " No daily calorie target is approved, so remaining calories cannot be determined.";
            if (entries.Any(x => x.Calories is null)) return english + $" Your daily target is {target} kcal. Some entries have no calorie values, so the remaining amount cannot be calculated reliably.";
            var balance = target.Value - consumed;
            return english + (balance >= 0 ? $" **Remaining against logged intake: {balance} of {target} kcal.**" : $" Logged intake exceeds the target by {-balance} kcal.") + " This uses only the food you logged.";
        }
        var reply = $"\n**السعرات المسجلة اليوم: {consumed} سعرة.**";
        if (target is not > 0)
            return reply + " ما عندك هدف سعرات يومي معتمد، فكم سعره ضايل ما بقدر أحدده.";
        if (entries.Any(x => x.Calories is null))
            return reply + $" هدفك اليومي {target} سعرة. في أكلات بدون سعرات مسجلة، فما بقدر أحدد المتبقي بدقة لحد ما نكمل قيمها.";
        var remaining = target.Value - consumed;
        return reply + (remaining >= 0
            ? $" **اللي ضايل حسب السجل: {remaining} سعرة من أصل {target} سعرة.**"
            : $" تجاوزت الهدف المسجل بمقدار {-remaining} سعرة.") +
            " الحساب حسب الأكل اللي سجلته فقط.";
    }
}
