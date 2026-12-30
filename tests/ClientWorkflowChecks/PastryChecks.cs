using LIFT.Models;
using LIFT.Services;

/// <summary>Replays the pastry conversation that counted 80 g of meat as the whole meal.</summary>
internal static class PastryChecks
{
    private sealed class Reader(string meal) : IOllamaClient
    {
        public Task<string> ChatAsync(string model, IReadOnlyList<OllamaChatMessage> messages, object? format, int maxTokens, CancellationToken cancellationToken, int contextTokens = 4096) =>
            Task.FromResult(meal);
    }

    private sealed class Steps(params string[] replies) : IOllamaClient
    {
        private int next;
        public Task<string> ChatAsync(string model, IReadOnlyList<OllamaChatMessage> messages, object? format, int maxTokens, CancellationToken cancellationToken, int contextTokens = 4096) =>
            Task.FromResult(replies[next++]);
    }

    public static async Task RunAsync(Action<bool, string> check)
    {
        const string first = "اليوم ما قدرت التزم بالخطه الغذائيه وطبخنا معجنات كم قطعه ممكن اكل؟", option = "قديش تحط بصحنك من الطبخة الجاهزة",
            filling = "اللحم وتحتوي على خضروات", calories = "بطلعو كم سعره تقريبا";
        var now = DateTimeOffset.UtcNow;
        var history = new List<AiMessage>();
        void User(string body) => history.Insert(0, new() { Role = "user", Body = body, CreatedAt = now.AddMinutes(history.Count - 15) });
        var knowledge = new ClientKnowledge(Path.GetFullPath("LIFT/App_Data/Knowledge"));

        check(!ClientHomeMeal.IsAmbiguousCookedMeal(first) && ClientHomeMeal.RequestsPreparedServing(first), "\"how many pieces can I eat\" is a portion question, not a recipe question");
        check(ClientHomeMeal.ConfirmsPortion(option) && !ClientHomeMeal.ConfirmsPortion("كميات المكوّنات للطبخ") && !ClientHomeMeal.ConfirmsPortion("كم سعرة بالطبخة"), "repeating the offered option confirms the portion");
        var topic = ClientPreparedMealContext.Resolve(first, history, now);
        check(topic.Active && ClientHomeMeal.MissingIngredients(topic.Text) == ClientPastryPortions.FillingQuestion, "pastries start a topic and only their filling is asked for");
        User(first);
        check(ClientPreparedMealContext.Resolve(option, history, now).Active, "the repeated option stays on the pastry topic");
        User(option);
        topic = ClientPreparedMealContext.Resolve(filling, history, now);
        check(topic.Active && ClientHomeMeal.MissingIngredients(topic.Text) is null, "the filling reply completes the pastry question");
        var answer = ClientPastryPortions.Answer(topic.Text, new(650, false, 2000), knowledge, out var suggestion);
        check(answer!.Contains("قطعتين") && answer.Contains("580 سعرة") && answer.Contains("العجين") && suggestion?.Calories == 580, "the answer is a number of pieces with the dough counted");
        answer = ClientPastryPortions.Answer(topic.Text, null, knowledge, out suggestion);
        check(suggestion is null && answer!.Contains("قطعة واحدة ≈ 290") && answer.Contains("ما عندي هدف"), "without a target the pieces are listed and no personal amount is claimed");
        check(ClientPastryPortions.Answer(topic.Text + "\nعالعشاء", new(650, false, 2000), knowledge, out suggestion)!.Contains("ما عندي هدف"), "a lunch target is not used for dinner");
        User(filling);
        topic = ClientPreparedMealContext.Resolve(calories, history, now);
        check(topic.Active && ClientPastryPortions.Answer(topic.Text, new(650, false, 2000), knowledge, out _)!.Contains("580 سعرة"), "the calorie follow-up counts the pastries, not only the meat");
        check(!ClientPreparedMealContext.Resolve("كم سعرة بصحن رز ودجاج؟", history, now).Active && !ClientPreparedMealContext.Resolve("أكلت معجنات باللحمة", history, now).Active, "another food or an eaten report leaves the pastry topic");
        check(!ClientPreparedMealContext.Resolve(calories, [new() { Role = "user", Body = "طبخنا مقلوبة كم آكل؟", CreatedAt = now.AddMinutes(-1) }], now).Active, "other dishes keep their own calorie question");
        check(ClientPastryPortions.Answer("طبخنا فطاير سبانخ كم قطعة آكل", null, knowledge, out _)!.Contains("السبانخ") && ClientPastryPortions.Answer("طبخنا فطاير زعتر كم قطعة آكل", null, knowledge, out _) is null, "a filling without a reference is not given another filling's number");

        check(ClientPastryPortions.Answer("طبخنا معجنات قشقوان صغيره الحجم كم قطعه ممكن اكل", null, knowledge, out _) is { } mini && mini.Contains("35 غرام") && mini.Contains("بالجبنة"), "small pastries use a small piece and qashqawan is cheese");
        check(ClientPastryPortions.Answer("طبخنا معجنات لحمة وقشقوان كم قطعة آكل", null, knowledge, out _) is null, "two fillings are not counted as one");

        const string eggs = "اليوم طبخنا كمان جزمز كم ممكن اكل منها مع رغيف خبز عربي";
        topic = ClientPreparedMealContext.Resolve(eggs, history, now);
        check(topic.Active && topic.Text == eggs && ClientHomeMeal.MissingIngredients(eggs) is null, "jizmiz is a known dish and replaces the pastry topic");
        answer = ClientLocalDishes.Answer(eggs, new(650, false, 2000), knowledge, out suggestion);
        check(answer!.Contains("بيض مع بندورة") && answer.Contains("خبز عربي") && !answer.Contains("لحم") && suggestion?.Calories is > 400 and <= 650, "jizmiz is eggs with tomato and bread within the target, never meat");
        check(ClientLocalDishes.Answer(eggs, null, knowledge, out suggestion)!.Contains("مش حصة شخصية") && suggestion is null, "without a target jizmiz is only an example");
        User(eggs);
        check(ClientPreparedMealContext.Resolve(calories, history, now) is { Active: true } same && ClientLocalDishes.Matches(same.Text), "the calorie follow-up stays on jizmiz");
        check(!ClientPreparedMealContext.Resolve("اليوم طبخنا طبخلوخ كم ممكن اكل منها", history, now).Active, "a newly cooked unknown dish never gets the previous dish's answer");
        check(ClientLocalDishes.Matches("جظ مظ") && ClientLocalDishes.Matches("جز مز") && !ClientLocalDishes.Matches("جزر"), "spelling variants of jizmiz are recognised");
        check(ClientHomeMeal.MissingIngredients("طبخنا طبخلوخ كم آكل") == ClientHomeMeal.IngredientsQuestion, "an unknown dish is asked about instead of guessed");
        check(ClientHomeMeal.MissingIngredients("طبخنا طبخلوخ كم آكل\nبدونهم وما في سلطة") == ClientHomeMeal.MainIngredientsQuestion && ClientHomeMeal.MissingIngredients("طبخنا طبخلوخ كم آكل\nبدونهم وما في سلطة\nعدس وبرغل") is null, "a dish without protein still needs its main ingredients");
        check(ClientHomeMeal.MissingIngredients("اليوم طبخنا رشوف كم آكل") is null && ClientLocalDishes.Contents("صحن رشوف")!.Contains("lentils") && ClientLocalDishes.Contents("طبخلوخ") is null && ClientLocalDishes.Contents("فتحت الباب") is null, "known local dishes carry their real contents");
        check(ClientHomeMeal.MentionsProtein("بيض وبندورة") && !ClientHomeMeal.MentionsProtein("رز أبيض"), "eggs count as protein but white rice does not");

        async Task<ClientMealEstimate.Estimate?> Read(string label, string food, int grams) => await new ClientMealEstimate(
            new Reader(System.Text.Json.JsonSerializer.Serialize(new { items = new[] { new { label, food, grams, kind = "food" } } })), knowledge).ReadAsync("test", "", "كم سعرة؟", "", default);
        check(await Read("خضروات", "vegetables, cooked", 100) is { Calories: 65, Unknown.Count: 0 } && await Read("خضار مطبوخة", "vegetables, mixed, cooked", 100) is { Calories: 65 }, "vegetables have a fixed reference under both spellings");
        check(await Read("سلطة خضار", "lettuce salad", 100) is { Calories: 25 or 20 }, "vegetable salad keeps the salad reference");
        check(await Read("معجنات لحم", "pastry, meat-filled", 100) is { Calories: 340 }, "a meat pastry is not counted as plain meat");

        check(await Read("جزمز", "lamb, cooked", 100) is { Calories: 165 }, "jizmiz never uses a meat reference, whatever the model calls it");

        var twice = new Steps("{\"items\":[{\"label\":\"عجينة الشيشبرك\",\"food\":\"dumplings\",\"grams\":150,\"kind\":\"dish\"},{\"label\":\"لحم مفروم\",\"food\":\"ground beef\",\"grams\":60,\"kind\":\"food\"},{\"label\":\"سلطة\",\"food\":\"lettuce salad\",\"grams\":75,\"kind\":\"food\"}]}",
            "{\"items\":[{\"label\":\"خبز\",\"food\":\"bread, pita\",\"grams\":100},{\"label\":\"لحم مفروم\",\"food\":\"ground beef\",\"grams\":50},{\"label\":\"لبن\",\"food\":\"yogurt, plain\",\"grams\":60}]}");
        var dumplings = await new ClientMealEstimate(twice, knowledge).ReadAsync("test", "", "كم سعرة بالشيشبرك؟", "", default);
        check(dumplings is { Assumed: ["شيشبرك"], Lines.Count: 4 } && dumplings.Lines.Sum(x => x.Grams) == 285 && dumplings.Lines.Count(x => x.Label.Contains("لحم")) == 1, "the filling of a known dish is counted once and the portion keeps its weight");
        check(ClientLocalDishes.NameOf("الأرز والعدس") == "مجدرة" && ClientLocalDishes.NameOf("رز ودجاج") is null, "rice with lentils is mujaddara, not plain rice");

        const string stuffedFirst = "اليوم طبخنا محشي كم حبة ممكن اكل", stuffedReply = "لحمة وما في سلطة";
        history.Clear();
        topic = ClientPreparedMealContext.Resolve(stuffedFirst, history, now);
        check(topic.Active && ClientHomeMeal.MissingIngredients(topic.Text) == ClientStuffedPortions.Question, "mahshi asks for its kind and filling, not for fish or salad");
        User(stuffedFirst);
        topic = ClientPreparedMealContext.Resolve(stuffedReply, history, now);
        check(topic.Active && ClientHomeMeal.MissingIngredients(topic.Text) is null, "the filling reply completes the mahshi question");
        answer = ClientStuffedPortions.Answer(topic.Text, null, knowledge, out suggestion);
        check(answer!.Contains("3 حبات ≈ 305 سعرة") && answer.Contains("- رز: 84 غرام") && answer.Contains("- لحمة مفرومة: 42 غرام") && answer.Contains("كوسا وسط") && !answer.Contains("سلطة") && suggestion is null, "mahshi counts rice, meat, vegetable and sauce by the piece");
        answer = ClientStuffedPortions.Answer(topic.Text, new(650, false, 2000), knowledge, out suggestion);
        check(answer!.Contains("5 حبات") && suggestion?.Calories is > 400 and <= 650, "a mahshi portion stays within the target and a sensible weight");
        check(ClientHomeMeal.MissingIngredients("طبخنا محشي كوسا كم حبة آكل") == ClientStuffedPortions.MeatQuestion && ClientStuffedPortions.Answer("طبخنا ورق عنب رز بس كم حبة آكل", null, knowledge, out _) is { } leaves && leaves.Contains("10 حبات") && leaves.Contains("بالرز") && !leaves.Contains("لحمة:"), "meatless grape leaves use the rice reference");
        check(ClientStuffedPortions.Answer("طبخنا محشي كوسا وورق عنب باللحمة كم آكل", new(650, false, 2000), knowledge, out suggestion) is { } mixed && mixed.Contains("محشي كوسا") && mixed.Contains("ورق عنب") && suggestion is null, "two kinds are priced per piece instead of being mixed");
        check(ClientStuffedPortions.Answer("طبخنا محشي ملفوف بدون لحمة كم آكل", null, knowledge, out _) is null && !ClientStuffedPortions.Matches("دجاج محشي") && !ClientStuffedPortions.Matches("شيخ المحشي"), "a kind without a reference and other stuffed dishes are not given mahshi numbers");
        User(stuffedReply);
        check(ClientPreparedMealContext.Resolve(calories, history, now).Active && !ClientPreparedMealContext.Resolve("كم سعرة بصحن رز؟", history, now).Active && ClientPreparedMealContext.Resolve("كوسا", history, now).Active, "calorie and kind follow-ups stay on mahshi while rice is a new question");
        const string two = "طبخنا محشي كوسا وورق عنب باللحمة كم ممكن اكل";
        history.Clear(); User(two);
        topic = ClientPreparedMealContext.Resolve("3 كوسا و5 ورق عنب", history, now);
        check(topic.Active && ClientStuffedPortions.Answer(topic.Text, null, knowledge, out suggestion) is { } sum && sum.Contains("المجموع ≈ 545 سعرة") && sum.Contains("3 حبات") && sum.Contains("5 حبات") && suggestion is not null, "stated counts of two kinds are added up");
        history.Clear(); User("طبخنا 50 حبة محشي كوسا باللحمة كم ممكن اكل");
        check(ClientStuffedPortions.Answer(history[0].Body, null, knowledge, out _)!.Contains("3 حبات") && ClientPreparedMealContext.Resolve("٤ حبات", history, now) is { Active: true } four && ClientStuffedPortions.Answer(four.Text, null, knowledge, out _)!.Contains("4 حبات"), "the number cooked is not the number eaten, and a later count is");
        var counted = await new ClientMealEstimate(new Steps("{\"items\":[{\"label\":\"محشي\",\"food\":\"stuffed zucchini\",\"grams\":200,\"kind\":\"dish\"},{\"label\":\"الأرز واللحم\",\"food\":\"lamb, cooked\",\"grams\":100,\"kind\":\"food\"}]}"), knowledge).ReadAsync("test", "", "كم سعرة بصحن محشي؟", "", default);
        check(counted is { Lines.Count: 4, Calories: 305 } && counted.Lines.Sum(x => x.Grams) == 300, "a mahshi calorie question gives the same number as the portion answer");

        static ClientAiRoute Route(string context, string domain, params string[] names) => new() { Intent = "general", InScope = true, Context = context, KnowledgeDomain = domain, KnowledgeQueries = names,
            PlanType = "", Period = "", Sex = "", HealthyAdult = "", MealText = "", Portion = "", SearchQuery = "", NeedsWeb = false, NeedsLocation = false };
        check(ClientAiRouting.ReferenceNames("شو فوائد الكرياتين؟", Route("none", "nutrition", "creatine")) is ["creatine"], "a topic is looked up by its English name only");
        check(ClientAiRouting.ReferenceNames("كيف خطتي؟", Route("nutrition", "nutrition", "meal")).Length == 0 && ClientAiRouting.ReferenceNames("متى موعدي؟", Route("none", "none", "meeting")).Length == 0
            && ClientAiRouting.ReferenceNames("شو هو", Route("none", "nutrition", "كرياتين", "a@b.com 0791234567")).Length == 0, "personal, account and non-name text is never sent out");
        var web = Route("none", "nutrition", "creatine"); web.NeedsWeb = true;
        check(ClientAiRouting.ReferenceNames("سعر الكرياتين", web).Length == 0, "live questions keep using web search");
    }
}
