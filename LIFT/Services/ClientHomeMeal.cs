using System.Text.RegularExpressions;

namespace LIFT.Services;

public static class ClientHomeMeal
{
    public const string ConfirmTag = "home_meal_confirm";
    public const string IngredientsTag = "home_meal_ingredients";
    public const string ConfirmQuestion = "قصدك قديش تحط بصحنك من الطبخة الجاهزة، ولا كميات المكوّنات للطبخ؟";
    public const string IngredientsQuestion = "شو فيها الطبخة؟ فيها دجاج، لحمة، سمك أو من دونهم؟ وفي سلطة أو خضار معها؟";

    public static bool IsAmbiguousCookedMeal(string text) =>
        Regex.IsMatch(text, "طبخنا|عملنا|الطبخة جاهز|الطبخه جاهز") &&
        Regex.IsMatch(text, "الكميات|كمية|قديش|كم") &&
        !Regex.IsMatch(text, "سعر[هة]|سعرات|بروتين|كربوهيدرات|القيم[هة] الغذائي[هة]|المغذيات") &&
        !Regex.IsMatch(text, "حصتي|حصّتي|بصحني|صحنـي|صحن[يك]|آكل|اكل منها|أكل منها|وصفة|وصفه|قبل الطبخ|المقادير");

    public static bool ConfirmsPortion(string text) =>
        Regex.IsMatch(text.Trim(), @"^(?:آه|اه|نعم|أيوه|ايوه|أكيد|اكيد|صح|تمام|حصتي|حصّتي|بدي حصتي|قصدي حصتي|قصدي كمية الأكل)(?=$|[\s،,.!؟?])") &&
        !Regex.IsMatch(text, "وصفة|وصفه|المقادير|قبل الطبخ");

    public static bool RequestsPreparedServing(string text) =>
        Regex.IsMatch(text, "طبخنا|عملنا|الطبخة جاهز|الطبخه جاهز|منسف|كبسه|كبسة|مقلوب[هة]") &&
        Regex.IsMatch(text, "حصتي|حصّتي|بصحني|بصحنـي|صحن[يك]|كم.{0,12}(?:آكل|أكل|اكل|أحط|احط)|قديش.{0,12}(?:آكل|أكل|اكل|أحط|احط)") &&
        !Regex.IsMatch(text, "سجّل|سجل|أكلت|اكلت|تخطيت|وصفة|وصفه|المقادير|قبل الطبخ");

    public static bool MentionsProtein(string text) =>
        Regex.IsMatch(text, "جاج|لحمة|لحمه|لحم|سمك|تونة|تونه|نباتي|بدون بروتين|بدونهم|ولا واحد");

    public static bool MentionsVegetables(string text) => Regex.IsMatch(text, "سلط[هة]|خضار");

    public static bool IsIngredientReply(string text) =>
        text.Length <= 180 && !Regex.IsMatch(text, "[؟?]|كيف|ليش|متى|وين|بدي|اشرح|وريني|احسب") &&
        (MentionsProtein(text) || MentionsVegetables(text));

    public static string? MissingIngredients(string text) => (MentionsProtein(text), MentionsVegetables(text)) switch
    {
        (true, true) => null,
        (true, false) => "في سلطة أو خضار جنب الطبخة؟",
        (false, true) => "وفيها دجاج، لحمة، سمك، أو بدونهم؟",
        _ => IngredientsQuestion
    };

    public const string Guidance = """
        Help with ordinary home meals and serving sizes. A request for a portion of an already prepared dish is
        in scope and is neither a recipe request, a food log, nor a request to change an approved plan.
        If quantities are ambiguous, ask whether the user means a portion of the prepared dish or recipe ingredients.
        For prepared dishes, ask a short question if the main ingredients are unclear. Ask what protein is present
        (chicken, meat, fish, another protein, or none) and whether salad or vegetables are available.
        Respect explicit absences and prior answers in the same conversation. Once clarified, give one example
        serving for each actual component, in approximate cooked edible grams and a matching household measure
        (cups, level spoons, or an approximate piece size). For layered dishes separate rice, protein and salad.
        For cooked rice, always use level tablespoons (ملاعق كبيرة ممسوحة) as the household measure. Never give
        cups for cooked rice. Use about 10 g per level measuring tablespoon as a rough estimate (e.g. 80 g ≈
        8 level tablespoons). If the user prefers a serving ladle, ask how many tablespoons their ladle holds
        before expressing the amount in ladles. Ladle sizes and rice density vary.
        A piece varies by cut and salad weight varies with ingredients; label these as estimates and exclude
        bones and unreported dressing.
        For an unspecified mixed vegetable salad, a cup can be illustrated as roughly 75 g for a lettuce-based mix;
        explicitly say the weight changes with ingredients. When giving serving sizes, write one line per component
        with BOTH the gram estimate and the equivalent household measure on that same line, including for salad.
        Use approved nutrition targets only if available and relevant; otherwise label the serving as a general example,
        not a personal target. Do not invent ingredients, log food, claim exact conversions, or quote a calorie balance.
        For a practical serving of mansaf, kabsa, maqluba or any mixed rice-and-protein dish, never give only
        a total plate weight or calories: list cooked rice grams and level tablespoons, edible meat/chicken/fish
        grams and approximate piece size, and sauce or vegetables separately if present. For mansaf include
        jameed sauce in grams and tablespoons if present; for kabsa distinguish meat and chicken if unclear.
        When a user asks about a dish's nutrient value per 100 g, explain the source's whole-dish average;
        component weights cannot be inferred from that average. If the user also wants their practical portion,
        give an illustrative breakdown with a clear meal target if available, or ask a short missing question.
        Use explicitly confirmed ingredients and do not repeat questions about them.
        When several prepared dishes are eaten in the same meal, share ONE meal calorie target among all dishes;
        give separate portions and their combined total, and never assign the full lunch target to each dish.
        """;
}
