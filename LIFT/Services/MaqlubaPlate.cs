using System.Text.RegularExpressions;

namespace LIFT.Services;

public static class MaqlubaPlate
{
    public const string QuestionTag = "maqluba_picture_question";
    public const string PlatePrefix = "maqluba_plate:";
    public static string Question(string? observed) =>
        (observed switch
        {
            "rice_salad" => "ظاهر بالصورة رز وطبق شكله سلطة. ",
            "rice" => "ظاهر بالصورة رز. ",
            _ => ""
        }) + "قبل ما أرسم حصّتك من المقلوبة، فيها دجاج، لحمة، سمك، أو بدونهم؟ وفي سلطة جنبها؟";
    public const string Caption = "مثال تقريبي لحصّة من المقلوبة. الكميات للجزء المطبوخ القابل للأكل، وملاعق الرز كبيرة ممسوحة.";

    public static bool Matches(string prompt) => Regex.IsMatch(prompt, "مقلوب[هة]|maql(?:u|ou)b[ae]?|maklouba", RegexOptions.IgnoreCase);

    public static string? FromIngredients(string text)
    {
        if (!ClientHomeMeal.IsIngredientReply(text) || !ClientHomeMeal.MentionsVegetables(text)) return null;
        var protein = Regex.IsMatch(text, "بدون (?:دجاج|جاج|لحمة|لحم|سمك|بروتين)|بدونهم|ولا واحد|نباتي") ? "none"
            : Regex.IsMatch(text, "جاج") ? "chicken"
            : Regex.IsMatch(text, "لحم") ? "meat"
            : Regex.IsMatch(text, "سمك") ? "fish" : null;
        if (protein is null) return null;
        var vegetables = Regex.IsMatch(text, @"(?:بدون|بلا|ما في|مافي|ما معها|مافيش)\s*(?:سلط[هة]|خضار)") ? "plain" : "salad";
        return PlatePrefix + protein + ":" + vegetables;
    }

    public static IReadOnlyList<PlatePortion> Read(string? tag)
    {
        if (tag?.StartsWith(PlatePrefix, StringComparison.Ordinal) != true) return [];
        var fields = tag[PlatePrefix.Length..].Split(':');
        if (fields is not [("chicken" or "meat" or "fish" or "none"), ("plain" or "salad")]) return [];
        List<PlatePortion> portions = [new("رز مطبوخ", "٨٠ غرام", "٨ ملاعق كبيرة ممسوحة", "rice")];
        if (fields[0] != "none")
        {
            var protein = fields[0] switch { "chicken" => "دجاج", "meat" => "لحمة", _ => "سمك" };
            portions.Add(new(protein, "١٠٠ غرام", "قطعة متوسطة تقريبًا، بدون عظم", "protein"));
        }
        if (fields[1] == "salad")
            portions.Add(new("سلطة خضار", "٧٥ غرام تقريبًا", "حفنة كبيرة تقريبًا من سلطة ورقية خفيفة", "salad"));
        return portions;
    }

    public sealed record PlatePortion(string Name, string Grams, string Measure, string Kind);
}
