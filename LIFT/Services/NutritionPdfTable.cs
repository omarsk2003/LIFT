using System.Text.RegularExpressions;
using System.Globalization;

namespace LIFT.Services;

public static class NutritionPdfTable
{
    private const string Number = @"[0-9٠-٩۰-۹]+(?:[.,٫][0-9٠-٩۰-۹]+)?";
    private const string NutrientNumber = @"[-+]?" + Number;
    private const string Missing = "Not stated / غير مذكور";
    private sealed class Meal(string name)
    {
        public string Name { get; } = name;
        public List<string> Food { get; } = [];
        public string? Quantity { get; set; }
        public string Calories { get; set; } = Missing;
        public string Protein { get; set; } = Missing;
        public string Carbs { get; set; } = Missing;
        public string Fat { get; set; } = Missing;
        public string Day { get; set; } = "";
    }

    public static string? Format(string source, bool nutritionValuesReviewed = false, bool nutritionValuesEstimated = false)
    {
        source = ExpandMealTables(source);
        var meals = new List<Meal>();
        var notes = new List<string>();
        Meal? current = null;
        var activeDay = "";
        foreach (var raw in source.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            var clean = Regex.Replace(line, @"^#{1,4}\s+", "").Replace("**", "");
            var dayHeading = Regex.Match(clean, $@"^(?:Day|اليوم)\s*(?<day>{Number})(?:\s|$|[·:-])", RegexOptions.IgnoreCase);
            if (line.StartsWith('#') && dayHeading.Success) { activeDay = dayHeading.Groups["day"].Value; current = null; continue; }
            var colon = clean.IndexOfAny([':', '：']);
            var label = colon >= 0 ? clean[..colon] : clean;
            var isMeal = label.Length <= 100 && Regex.IsMatch(label,
                @"\b(breakfast|lunch|dinner|snack|meal\s*\d+)\b|(?:وجبة\s*)?(?:الإفطار|الافطار|الفطور|الغداء|العشاء|سناك|وجبة خفيفة)", RegexOptions.IgnoreCase);
            if (isMeal && (colon >= 0 || line.StartsWith('#')))
            {
                var numbered = Regex.Match(label, $@"^(?:(?:Day|اليوم)\s*)?(?<day>{Number})\s*[·.-]\s*", RegexOptions.IgnoreCase);
                current = new Meal(label) { Day = numbered.Success ? numbered.Groups["day"].Value : activeDay };
                meals.Add(current);
                if (colon >= 0 && colon + 1 < clean.Length) current.Food.Add(clean[(colon + 1)..].Trim());
                continue;
            }
            if (current is null)
            {
                if (!nutritionValuesReviewed && clean.Equals("Approved specialist plan", StringComparison.OrdinalIgnoreCase)) continue;
                // Plan targets are not calculated daily totals. Do not repeat
                // unverified or conflicting figures above the validated table.
                if (!Regex.IsMatch(clean, $@"{Number}.*(?:kcal|calories|protein|carbs|fat|سعر|بروتين|كربوهيدرات|دهون)|(?:calories|protein|carbs|fat|سعر|بروتين|كربوهيدرات|دهون).*{Number}", RegexOptions.IgnoreCase)) notes.Add(line);
                continue;
            }
            if (line.StartsWith('#')) { current = null; notes.Add(line); continue; }
            if (clean.StartsWith("Quantity:", StringComparison.OrdinalIgnoreCase)) { current.Quantity = clean[9..].Trim(); continue; }
            // Only use standalone meal totals. Ingredient estimates inside prose
            // must never be promoted into totals for the whole meal.
            var calories = Regex.Match(clean, $@"^(?<n>{NutrientNumber})\s*(?:kcal|calories|سعرة|سعرات)", RegexOptions.IgnoreCase);
            var labelledCalories = Regex.Match(clean, $@"^(?:Calories|السعرات)(?:\s*الحرارية)?\s*[:：]\s*(?<n>{NutrientNumber})", RegexOptions.IgnoreCase);
            var numericSummary = calories.Success || labelledCalories.Success || Regex.IsMatch(clean, @"^(?:Calories|السعرات|P|Protein|بروتين|C|Carbs|Carbohydrates|كربوهيدرات|F|Fat|دهون)\s*[:：]", RegexOptions.IgnoreCase);
            if (numericSummary)
            {
                if (calories.Success || labelledCalories.Success) current.Calories = (calories.Success ? calories : labelledCalories).Groups["n"].Value;
                string Read(string labels) => Regex.Match(clean, $@"(?:^|[|·;،\s])(?:{labels})\s*[:：]?\s*(?<n>{NutrientNumber})", RegexOptions.IgnoreCase) is { Success: true } match ? match.Groups["n"].Value : Missing;
                var protein = Read("P|Protein|بروتين"); var carbs = Read("C|Carbs|Carbohydrates|كربوهيدرات|كارب"); var fat = Read("F|Fat|دهون");
                if (protein != Missing) current.Protein = protein;
                if (carbs != Missing) current.Carbs = carbs;
                if (fat != Missing) current.Fat = fat;
                continue;
            }
            current.Food.Add(clean);
        }
        if (!meals.Any(x => x.Food.Count > 0)) return null;
        static string Cell(string value) => value.Replace('|', '／').Replace('\n', ' ');
        var lines = new List<string>(notes)
        {
            "",
            "| Meal / الوجبة | Food / الطعام | Quantity / الكمية | Calories / السعرات (kcal) | Protein / البروتين (g) | Carbs / الكربوهيدرات (g) | Fat / الدهون (g) |",
            "| --- | --- | --- | --- | --- | --- | --- |"
        };
        var groups = meals.GroupBy(x => x.Day).ToList();
        foreach (var day in groups)
        {
            var totals = new decimal[4];
            var complete = true;
            foreach (var meal in day)
            {
                var rawNumbers = new[] { ReadNumber(meal.Calories), ReadNumber(meal.Protein), ReadNumber(meal.Carbs), ReadNumber(meal.Fat) };
                var numbers = rawNumbers.Select(value => value.HasValue ? (decimal?)Math.Round(value.Value, 2, MidpointRounding.AwayFromZero) : null).ToArray();
                var valid = (nutritionValuesReviewed || nutritionValuesEstimated) && rawNumbers.All(x => x.HasValue && x.Value is >= 0 and <= 1_000_000);
                if (valid)
                {
                    var energy = 4 * numbers[1]!.Value + 4 * numbers[2]!.Value + 9 * numbers[3]!.Value;
                    valid = Math.Abs(energy - numbers[0]!.Value) <= Math.Max(5m, numbers[0]!.Value * .02m);
                }
                complete &= valid;
                if (valid) for (var col = 0; col < totals.Length; col++) totals[col] += numbers[col]!.Value;
                var originalFood = string.Join(" ", meal.Food);
                var food = Regex.Replace(originalFood, @"\([^)]*(?:بروتين|كربوهيدرات|دهون|protein|carbs|fat)[^)]*\)", "", RegexOptions.IgnoreCase);
                food = Regex.Replace(food, $@"{Number}\s*(?:g|جم|غرام)?\s*(?:protein|carbs|fat|بروتين|كربوهيدرات|دهون)\b|(?:protein|carbs|fat|بروتين|كربوهيدرات|دهون)\s*[:：]?\s*{Number}\s*(?:g|جم|غرام)?", "", RegexOptions.IgnoreCase);
                food = Regex.Replace(food, $@"{NutrientNumber}\s*(?:kcal|calories|سعرة|سعرات)", "", RegexOptions.IgnoreCase);
                var quantity = Regex.Matches(food,
                    $@"{Number}\s*(?:g\b|kg\b|ml\b|grams?\b|cups?\b|eggs?\b|tbsp\b|tsp\b|oz\b|ounces?\b|slices?\b|pieces?\b|servings?\b|جرام|غرام|جم|غم|كوب|أكواب|اكواب|ملعقة|ملاعق|بيضات|بيضة|حبات|حبة|قطعة)|(?:half|quarter|one|a)\s+(?:cup|tbsp|tsp|slice|piece)\b|بيضتان|بيضتين|ملعقتان|ملعقتين|كوبان|كوبين|قطعتان|قطعتين|حبتان|حبتين|(?:نصف|ربع|ثلث)?\s*(?:كوب|ملعقة(?: كبيرة| صغيرة)?)\s+(?:من\s+)?[\p{{L}}]+(?:\s+[\p{{L}}]+)?",
                    RegexOptions.IgnoreCase).Select(x => x.Value.Trim()).Distinct().ToArray();
                var values = valid ? numbers.Select(x => Display(x!.Value)).ToArray() : ["—", "—", "—", "—"];
                lines.Add($"| {Cell(meal.Name)} | {Cell(food.Trim())} | {Cell(meal.Quantity ?? (quantity.Length > 0 ? string.Join("; ", quantity) : Missing))} | {string.Join(" | ", values)} |");
            }
            var label = day.Key.Length > 0 ? $"Day {day.Key} total / إجمالي اليوم {day.Key}" : groups.Count > 1 ? "Unspecified day total / إجمالي يوم غير محدد" : "Daily total / الإجمالي اليومي";
            var totalValues = complete ? totals.Select(Display).ToArray() : ["—", "—", "—", "—"];
            lines.Add($"| {label} | {(complete ? "Sum of displayed meals / مجموع الوجبات" : "Incomplete or unverified / غير مكتمل أو غير موثق")} | — | {string.Join(" | ", totalValues)} |");
        }
        lines.Add("");
        lines.Add(nutritionValuesEstimated
            ? "AI estimates, not verified ingredient nutrition. Totals add displayed values only; specialist review is required. / قيم تقديرية بالذكاء الاصطناعي؛ الإجمالي جمع للأرقام المعروضة فقط وتلزم مراجعة المختص."
            : "— = unreviewed, missing or inconsistent nutrition; incomplete totals are withheld. Figures are not food-database verified. / — قيم غير معتمدة أو ناقصة أو متناقضة؛ لا يُحسب إجمالي ناقص، ولم تُتحقق الأرقام من قاعدة أغذية.");
        return string.Join("\n", lines);
    }

    private static string Display(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static decimal? ReadNumber(string text)
    {
        var normalized = new string(text.Select(c => c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') : c is >= '۰' and <= '۹' ? (char)('0' + c - '۰') : c).ToArray());
        if (Regex.IsMatch(normalized, @"^[-+]?\d{1,3}(?:,\d{3})+$")) return null;
        normalized = normalized.Replace('٫', '.').Replace(',', '.');
        return decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    private static string ExpandMealTables(string source)
    {
        static string[] Cells(string text) => text.Trim().Trim('|').Split('|').Select(x => x.Trim()).ToArray();
        var lines = source.Replace("\r\n", "\n").Split('\n');
        var expanded = new List<string>();
        for (var index = 0; index < lines.Length; index++)
        {
            var header = Cells(lines[index]);
            var mealColumn = Array.FindIndex(header, x => Regex.IsMatch(x, @"meal|الوجبة", RegexOptions.IgnoreCase));
            var foodColumn = Array.FindIndex(header, x => Regex.IsMatch(x, @"food|الطعام|الأكل|الاكل", RegexOptions.IgnoreCase));
            if (mealColumn < 0 || foodColumn < 0 || index + 1 >= lines.Length || !Regex.IsMatch(lines[index + 1], @"---"))
            { expanded.Add(lines[index]); continue; }
            index += 2;
            for (; index < lines.Length && lines[index].Contains('|'); index++)
            {
                var cells = Cells(lines[index]);
                if (Math.Max(mealColumn, foodColumn) >= cells.Length) continue;
                if (Regex.IsMatch(cells[mealColumn], @"total|إجمالي|مجموع", RegexOptions.IgnoreCase)) continue;
                expanded.Add($"## {cells[mealColumn]}");
                expanded.Add(cells[foodColumn]);
                foreach (var (name, pattern) in new[] { ("Quantity", "quantity|portion|الكمية"), ("Calories", "calories|السعرات"),
                    ("Protein", "protein|البروتين"), ("Carbs", "carbs|الكربوهيدرات"), ("Fat", "fat|الدهون") })
                {
                    var col = Array.FindIndex(header, x => Regex.IsMatch(x, pattern, RegexOptions.IgnoreCase));
                    if (col >= 0 && col < cells.Length && !string.IsNullOrWhiteSpace(cells[col]))
                        expanded.Add($"{name}: {cells[col]}");
                }
            }
            index--;
        }
        return string.Join("\n", expanded);
    }
}
