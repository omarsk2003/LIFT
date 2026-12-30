using LIFT.Models;
using LIFT.Services;

internal static class PreparedMealChecks
{
    public static void Run(Action<bool, string> check)
    {
        var now = DateTimeOffset.UtcNow;
        var history = new List<AiMessage>();
        void User(string body) => history.Insert(0, new() { Role = "user", Body = body, CreatedAt = now.AddMinutes(history.Count - 15) });
        User("اليوم طبخنا مقلوبه كم اوكل");
        check(ClientHomeMeal.RequestsPreparedServing(history[0].Body) && !ClientHomeMeal.IsAmbiguousCookedMeal(history[0].Body),
            "colloquial maqluba portion request is recognized without a recipe clarification");
        User("لا الطبخه جاهز كم احط بصحني");
        var topic = ClientPreparedMealContext.Resolve("دجاج وفي سلطه", history, now);
        check(topic.Active && topic.Text.Contains("مقلوبه") && topic.Text.Contains("دجاج وفي سلطه"),
            "prepared meal retains dish name when client supplies chicken and salad");
        User("دجاج وفي سلطه");
        topic = ClientPreparedMealContext.Resolve("كم معلقه ارز", history, now);
        check(topic.Active && topic.Text.Contains("مقلوبه") && topic.Text.Contains("دجاج وفي سلطه"),
            "rice-spoon question refers to the same maqluba instead of a new generic rice example");
        var knowledge = new ClientKnowledge(Path.GetFullPath("LIFT/App_Data/Knowledge"));
        var target = new ClientLunchPortions.Target(650, false, 2000);
        var answer = ClientLunchPortions.Answer(topic.Text, target, knowledge, out var suggestion, allowUnspecifiedMeal: true);
        check(suggestion is null && answer!.Contains("مقلوبة") && answer.Contains("باذنجان") && answer.Contains("ملاعق"),
            "missing maqluba vegetables trigger a named clarification rather than omitting rice or inventing ingredients");
        User("كم معلقه ارز");
        topic = ClientPreparedMealContext.Resolve("فيها باذنجان", history, now);
        answer = ClientLunchPortions.Answer(topic.Text, target, knowledge, out suggestion, allowUnspecifiedMeal: true);
        check(suggestion is not null && answer!.Contains("حصة مقلوبة") && answer.Contains("ملعقة كبيرة ممسوحة") &&
            answer.Contains("الرز") && answer.Contains("الدجاج") && answer.Contains("السلطة"),
            "complete maqluba answer contains rice grams/spoons, chicken and salad using server calculations");
        check(answer!.Contains("بافتراض إن هاي وجبة الغداء"), "unspecified meal assumption is disclosed instead of inventing a meal type");
        User("فيها باذنجان");
        check(ClientPreparedMealContext.Resolve("كم ملعقة رز؟", history, now).Active,
            "rice follow-up remains attached after the full ingredient answer");
        check(!ClientPreparedMealContext.Resolve("شو يعني بروتين؟", history, now).Active &&
            !ClientPreparedMealContext.Resolve("بدي شاورما شو الكمية؟", history, now).Active,
            "new knowledge and takeaway topics do not inherit the prepared dish");
        User("كيف أعمل تمرين السكوات؟");
        check(!ClientPreparedMealContext.Resolve("كم معلقه ارز", history, now).Active,
            "unrelated intervening topic ends the previous dish memory");
        check(!ClientPreparedMealContext.Resolve("كم معلقه ارز", history.Take(1).ToList(), now).Active,
            "a different conversation without the dish cannot inherit it");
        var olderDish = new[] { new AiMessage { Role = "user", Body = "طبخنا مقلوبة بالدجاج والباذنجان وفي سلطة، كم أحط بصحني؟", CreatedAt = now.AddDays(-2) } };
        check(ClientPreparedMealContext.Resolve("كم معلقه ارز", olderDish, now).Active,
            "dish identity survives a later follow-up while daily targets are read afresh");
        check(!ClientPreparedMealContext.Resolve("أكلت نفس الوجبة سجلها", history, now).Active,
            "an eaten-food report is never converted into a portion suggestion");
        var next = ClientPreparedMealContext.Resolve("طبخنا كبسة بالدجاج ومعها سلطة، كم أحط بصحني؟", history, now);
        check(next.Active && next.Text.Contains("كبسة") && !next.Text.Contains("مقلوبه"),
            "a newly named dish replaces the earlier dish explicitly");
    }
}
