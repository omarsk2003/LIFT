using System.Text.RegularExpressions;

namespace LIFT.Services;

public static class ClientHomeMeal
{
    public const string ConfirmTag = "home_meal_confirm";
    public const string IngredientsTag = "home_meal_ingredients";
    public const string ConfirmQuestion = "قصدك قديش تحط بصحنك من الطبخة الجاهزة، ولا كميات المكوّنات للطبخ؟";
    public const string IngredientsQuestion = "شو فيها الطبخة؟ فيها دجاج، لحمة، سمك أو من دونهم؟ وفي سلطة أو خضار معها؟";

    // "كم قطعة ممكن اكل" can only be about the client's own portion.
    private static bool AsksHowMuchToEat(string text) => Regex.IsMatch(text, @"(?:كم|قديش).{0,30}(?<!\p{L})(?:[اأآ]كل|[اأ]وكل)(?!\p{L})");

    public static bool IsAmbiguousCookedMeal(string text) => !AsksHowMuchToEat(text) &&
        Regex.IsMatch(text, "طبخنا|عملنا|الطبخة جاهز|الطبخه جاهز") &&
        Regex.IsMatch(text, "الكميات|كمية|قديش|كم") &&
        !Regex.IsMatch(text, "سعر[هة]|سعرات|بروتين|كربوهيدرات|القيم[هة] الغذائي[هة]|المغذيات") &&
        !Regex.IsMatch(text, "حصتي|حصّتي|بصحني|صحنـي|صحن[يك]|آكل|اوكل|أوكل|اكل منها|أكل منها|وصفة|وصفه|قبل الطبخ|المقادير");

    // The client may answer the clarification by repeating the option it offered.
    private static bool RepeatsPortionOption(string text) => text.Length <= 80 && Regex.IsMatch(text.Trim(),
        @"^(?:(?:لا|يعني|قصدي)[\s،,]+)*(?:(?:قديش|كم|شو|كمية|الكمية)\s+)?(?:(?:ب)?(?:تحط|احط|أحط|حط)\s+)?(?:بصحن[يك]|(?:من )?الطبخ[ةه] (?:ال)?جاهز[ةه])(?!\p{L})");

    public static bool ConfirmsPortion(string text) =>
        (RepeatsPortionOption(text) || Regex.IsMatch(text.Trim(), @"^(?:آه|اه|نعم|أيوه|ايوه|أكيد|اكيد|صح|تمام|حصتي|حصّتي|بدي حصتي|قصدي حصتي|قصدي كمية الأكل)(?=$|[\s،,.!؟?])")) &&
        !Regex.IsMatch(text, "وصفة|وصفه|المقادير|المكو[ّ]?نات|للطبخ|قبل الطبخ");

    public static bool RequestsPreparedServing(string text) =>
        Regex.IsMatch(text, "طبخنا|عملنا|الطبخة جاهز|الطبخه جاهز|منسف|كبسه|كبسة|مقلوب[هة]|" + ClientPastryPortions.Pattern + "|" + ClientLocalDishes.EggTomatoPattern + "|" + ClientStuffedPortions.Pattern) &&
        (AsksHowMuchToEat(text) || Regex.IsMatch(text, "حصتي|حصّتي|بصحني|بصحنـي|صحن[يك]|كم.{0,12}(?:آكل|أكل|اكل|اوكل|أوكل|أحط|احط)|قديش.{0,12}(?:آكل|أكل|اكل|اوكل|أوكل|أحط|احط)")) &&
        !Regex.IsMatch(text, "سجّل|سجل|أكلت|اكلت|تخطيت|وصفة|وصفه|المقادير|قبل الطبخ");

    public const string MainIngredientsQuestion = "طيب شو مكوناتها الأساسية؟ مثلًا رز، برغل، عدس، معكرونة، خبز، بطاطا أو خضار؟";

    public static bool MentionsMainIngredient(string text) => Regex.IsMatch(text,
        "(?<!\\p{L})(?:و|ب|بال|ال|وال)?(?:رز|أرز|ارز|برغل|عدس|فريك[ةه]|معكرون[ةه]|مكرون[ةه]|خبز|عجين[ةه]?|طحين|بطاطا|بطاطس|حمص|فول|فاصوليا|بازيلا|باميا|ملوخي[ةه]|سبانخ|بندور[ةه]|طماطم|باذنجان|كوسا|لبن|جميد)(?!\\p{L})");

    public static bool MentionsProtein(string text) =>
        Regex.IsMatch(text, "جاج|لحمة|لحمه|لحم|سمك|تونة|تونه|نباتي|بدون بروتين|بدونهم|ولا واحد|(?<!\\p{L})(?:ال|و)?بيض(?:ات|[هة])?(?!\\p{L})");

    public static bool MentionsVegetables(string text) => Regex.IsMatch(text, "سلط[هة]|خضار|خضروات|خضراوات");

    public static bool IsIngredientReply(string text) =>
        text.Length <= 180 && !Regex.IsMatch(text, "[؟?]|كيف|ليش|متى|وين|بدي|اشرح|وريني|احسب") &&
        (MentionsProtein(text) || MentionsVegetables(text));

    public static string? MissingIngredients(string text) => ClientPastryPortions.Matches(text)
        ? ClientPastryPortions.MentionsFilling(text) ? null : ClientPastryPortions.FillingQuestion
        : ClientStuffedPortions.Matches(text) ? ClientStuffedPortions.Missing(text)
        : ClientLocalDishes.HasFixedRecipe(text) ? null
        // "None of them" leaves an unknown dish unknown, so its portion would be a guess.
        : Regex.IsMatch(text, "بدونهم|من دونهم|ولا واحد") && MentionsVegetables(text) && !MentionsMainIngredient(text) && ClientLocalDishes.Contents(text) is null &&
          !Regex.IsMatch(text, "مقلوب[هة]|كبس[هة]|منسف") ? MainIngredientsQuestion
        : (MentionsProtein(text), MentionsVegetables(text)) switch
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
        (level spoons, a small or medium plate, or an approximate piece size). For layered dishes separate rice, protein and salad.
        For cooked rice, always use level tablespoons (ملاعق كبيرة ممسوحة) as the household measure. Never give
        cups for cooked rice. Use about 10 g per level measuring tablespoon as a rough estimate (e.g. 80 g ≈
        8 level tablespoons). If the user prefers a serving ladle, ask how many tablespoons their ladle holds
        before expressing the amount in ladles. Ladle sizes and rice density vary.
        A piece varies by cut and salad weight varies with ingredients; label these as estimates and exclude
        bones and unreported dressing.
        Never measure salad, vegetables or any other solid food in cups: nobody eats them from a cup. A small salad plate
        (صحن صغير) is roughly 75 g and a medium one 150 g; say the weight changes with ingredients. When giving serving sizes, write one line per component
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
        If you do not know a dish name, ask what is in it. Never change the name, guess that it is meat, or give it a portion first.
        جزمز (also جظ مظ) is eggs cooked with tomato, like shakshuka; it has no meat.
        For pastries, pies and other filled dough, answer in number of pieces and always include the dough; the filling alone is never the portion.
        When several prepared dishes are eaten in the same meal, share ONE meal calorie target among all dishes;
        give separate portions and their combined total, and never assign the full lunch target to each dish.
        """;
}
