using System.Text.RegularExpressions;
using LIFT.Models;

namespace LIFT.Services;

/// <summary>Rebuilds one prepared-dish topic from the conversation's literal user messages.</summary>
public static class ClientPreparedMealContext
{
    public sealed record Topic(string Text, bool Active);
    private const string Dish = "مقلوب[هة]|كبس[هة]|منسف|maqluba|maqlouba|kabsa|kabsah|mansaf|" + ClientPastryPortions.Pattern + "|" + ClientLocalDishes.EggTomatoPattern + "|" + ClientStuffedPortions.Pattern;

    public static bool StartsTopic(string text) => Regex.IsMatch(text, Dish, RegexOptions.IgnoreCase) &&
        (ClientHomeMeal.RequestsPreparedServing(text) || ClientHomeMeal.IsAmbiguousCookedMeal(text));

    public static bool IsFollowUp(string text)
    {
        if (text.Length > 400 || Regex.IsMatch(text,
            @"أكلت|اكلت|تناولت|سجّل|سجل|تسجيل|اشتراك|تمرين|موعد|مدرب|خطة|جدول|وصفة|وصفه|مقادير|شاورما|\b(?:ate|eaten|log|recipe|workout|subscription|plan|shawarma)\b", RegexOptions.IgnoreCase)) return false;
        // "We cooked X" with a dish that is not known here is a new dish, never a question about the previous one.
        if (Regex.IsMatch(text, @"(?<!\p{L})و?(?:طبخنا|عملنا|طبخت|عملت)(?!\p{L})") && !Regex.IsMatch(text, Dish, RegexOptions.IgnoreCase)) return false;
        return ClientHomeMeal.ConfirmsPortion(text) || ClientHomeMeal.RequestsPreparedServing(text) ||
            ClientHomeMeal.IsIngredientReply(text) || Regex.IsMatch(text,
                @"^(?:باذنجان|بتنجان|زهر[هة]|قرنبيط)(?:$|[\s،.!])|^(?:فيها|فيه|معها|معه|مع|وفيها|وفيه|بدون|بلا).{0,80}(?:باذنجان|بتنجان|زهر[هة]|قرنبيط|خضار|زيت)|(?:كم|قديش|كمية).{0,35}(?:رز|أرز|ارز|معلق[هة]|ملعق[هة]|ملاعق)|(?:رز|أرز|ارز).{0,25}(?:كم|قديش)|how many.{0,25}(?:rice|spoons?|tablespoons?)", RegexOptions.IgnoreCase);
    }

    // Fillings and "how many calories is that?" continue a pastry topic only; other dishes keep their own questions.
    private static bool Continues(string text, IEnumerable<string> topic) =>
        // "How many calories in a plate of rice?" is about the rice, not the dish before it.
        topic.Any(x => ClientLocalDishes.Matches(x) || ClientStuffedPortions.Matches(x)) && Regex.IsMatch(text, @"(?<!\p{L})(?:ال)?(?:رز|أرز|ارز)(?!\p{L})") && Regex.IsMatch(text, "كم|قديش|[؟?]") ? false :
        topic.Any(ClientStuffedPortions.Matches) ? IsFollowUp(text) || ClientPastryPortions.AsksCaloriesOfSameMeal(text) ||
            text.Length <= 60 && !Regex.IsMatch(text, @"[؟?]|كيف|ليش|بدي|أكلت|اكلت|سج[ّ]?ل") && (ClientStuffedPortions.Describes(text) || Regex.IsMatch(text, @"[0-9٠-٩]\s*(?:حب|لف)|^\s*[0-9٠-٩]{1,2}\s*$|حبتين|لفتين")) :
        topic.Any(ClientLocalDishes.Matches) ? IsFollowUp(text) || ClientPastryPortions.AsksCaloriesOfSameMeal(text) :
        !topic.Any(ClientPastryPortions.Matches) ? IsFollowUp(text) :
        !Regex.IsMatch(text, @"(?<!\p{L})(?:ال)?(?:رز|أرز|ارز)(?!\p{L})|\brice\b", RegexOptions.IgnoreCase) && (IsFollowUp(text) || ClientPastryPortions.AsksCaloriesOfSameMeal(text) ||
            text.Length <= 60 && !Regex.IsMatch(text, @"[؟?]|كيف|ليش|بدي|أكلت|اكلت|سج[ّ]?ل") && ClientPastryPortions.MentionsFilling(text));

    public static Topic Resolve(string current, IReadOnlyList<AiMessage> newestFirst, DateTimeOffset now)
    {
        if (StartsTopic(current)) return new(current, true);
        var parts = new List<string>();
        // Dish identity is conversation memory, not a daily allowance. Always read today's targets separately.
        foreach (var message in newestFirst.Where(x => x.Role == "user" && x.CreatedAt <= now.AddMinutes(1))
                     .OrderBy(x => x.CreatedAt).TakeLast(20))
        {
            if (StartsTopic(message.Body)) { parts.Clear(); parts.Add(message.Body); }
            else if (parts.Count > 0 && Continues(message.Body, parts)) parts.Add(message.Body);
            else parts.Clear(); // New topic or an eaten-food report ends the earlier serving discussion.
        }
        if (parts.Count == 0 || !Continues(current, parts)) return new(current, false);
        parts.Add(current);
        var combined = string.Join("\n", parts);
        return combined.Length <= 3000 ? new(combined, true) : new(current, false);
    }
}
