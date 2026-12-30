using LIFT.Services;

/// <summary>Meal calories come from the food data, and nobody is told to eat salad from a cup.</summary>
internal static class MealEstimateChecks
{
    private sealed class Web(WebSearchResult[]? pages) : IOllamaWebSearch
    {
        public bool IsConfigured => true;
        public Task<IReadOnlyList<WebSearchResult>> SearchAsync(string query, CancellationToken ct) => pages is null ? throw new HttpRequestException("402") : Task.FromResult<IReadOnlyList<WebSearchResult>>(pages);
    }

    private sealed class Site(string body) : HttpMessageHandler
    {
        public int Calls; public bool Limited;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls); await Task.Delay(20, ct);
            var reply = new HttpResponseMessage(Limited ? System.Net.HttpStatusCode.TooManyRequests : System.Net.HttpStatusCode.OK) { Content = new StringContent(body) };
            if (Limited) reply.Headers.RetryAfter = new(TimeSpan.FromSeconds(60));
            return reply;
        }
    }

    private sealed class Reader(string meal, string? second = null) : IOllamaClient
    {
        public int Calls;
        public Task<string> ChatAsync(string model, IReadOnlyList<OllamaChatMessage> messages, object? format, int maxTokens, CancellationToken cancellationToken, int contextTokens = 4096) =>
            Task.FromResult(++Calls == 1 ? meal : Calls == 2 && second is not null ? second : "{\"item0\":0,\"item1\":0,\"item2\":0,\"item3\":0}");
    }

    public static async Task RunAsync(Action<bool, string> check)
    {
        foreach (var text in new[] { "ما فيه سلطه وهيك الوجبه بتكون اكم كالوري؟", "كم سعرة بصحن مقلوبة؟", "قديش سعرات الشاورما", "How many calories in mansaf?" })
            check(ClientMealEstimate.Asks(text), "meal calorie question: " + text);
        foreach (var text in new[] { "كم سعرة باقي لليوم؟", "كم سعرة لازم آكل باليوم", "كم سعرة حرقت", "how many calories do I have left", "شو أكلت اليوم؟", "بدي منسف" })
            check(!ClientMealEstimate.Asks(text), "not a meal calorie question: " + text);
        var knowledge = new ClientKnowledge(Path.GetFullPath("LIFT/App_Data/Knowledge"));
        async Task<(ClientMealEstimate.Estimate? Meal, int Calls)> Read(string question, params (string Label, string Food, int Grams)[] items)
        {
            var reader = new Reader(System.Text.Json.JsonSerializer.Serialize(new { items = items.Select(x => new { label = x.Label, food = x.Food, grams = x.Grams, kind = "food" }) }));
            return (await new ClientMealEstimate(reader, knowledge).ReadAsync("test", "", question, "", default), reader.Calls);
        }
        var (mansaf, calls) = await Read("كم سعرة هيك؟", ("لحم مطبوخ", "beef, cooked", 100), ("أرز مطبوخ", "rice, white, cooked", 150), ("جميد", "yogurt, plain", 50));
        check(mansaf is { Lines: [{ Calories: 290 }, { Calories: 225 }, { Calories: 30 }], Calories: 545 } && calls == 1, "everyday foods use one fixed reference without asking the model again");
        check(ClientMealEstimate.Describe(mansaf!, true).Contains("حوالي 545 سعرة") && ClientMealEstimate.Describe(mansaf!, false).Contains("about 545 kcal"), "the total is stated plainly in both languages");
        var (maqluba, _) = await Read("كم سعرة بصحن مقلوبة دجاج؟", ("مقلوبة دجاج", "maqluba", 400));
        check(maqluba is { Lines.Count: 3 } && maqluba.Lines.Sum(x => x.Grams) == 400 && maqluba.Calories is > 450 and < 650, "maqluba is rice, chicken and eggplant, not a plate of chicken");
        var (mandi, _) = await Read("كم سعرة بصحن مندي؟", ("مندي", "مندي", 400));
        check(knowledge.RegionalDishes("كم سعرة بالمندي").Length == 1 && mandi is null, "a dish is only counted when a reference is chosen");
        var (partial, _) = await Read("كم سعرة؟", ("رز", "rice", 100), ("شي غريب", "zzqx", 100));
        check(partial is { Lines.Count: 1, Unknown: ["شي غريب"] } && ClientMealEstimate.Describe(partial, true).Contains("مش محسوبة"), "food without a reference is reported instead of guessed");
        WebSearchResult[] pages = [new("Musakhan nutrition", "https://a.example/musakhan", "Musakhan (chicken with sumac) has 210 calories per 100 g and 14 g protein."),
            new("Palestinian musakhan", "https://b.example/x", "One serving (400 g) contains 920 kcal."), new("Sumac", "https://c.example/s", "Sumac is a spice.")];
        var facts = WebDishCalories.Verified([new(1, "210 calories per 100 g", 210, 100), new(2, "One serving (400 g) contains 920 kcal", 920, 400), new(3, "Sumac has 300 kcal per 100 g", 300, 100), new(1, "250 calories per 100 g", 250, 100), new(9, "210 calories", 210, 100)], pages);
        check(facts.Select(x => x.Source).SequenceEqual([1, 2]), "a web number counts only when the page really says it");
        check(WebDishCalories.Verified([new(1, "210 calories per 100 g", 21000, 100), new(2, "contains 920 kcal", 920, 40)], pages).Count == 0, "numbers that the page does not state are rejected");
        check(WebDishCalories.Query("مسخن 400 غرام!", "musakhan") is var query && query.StartsWith("musakhan مسخن") && !query.Contains("400"), "only the dish name is searched, without the client's amounts");
        var web = new Web(pages);
        var dish = new Reader("{\"items\":[{\"label\":\"مسخن\",\"food\":\"musakhan\",\"grams\":300,\"kind\":\"dish\"}]}",
            "{\"items\":[{\"source\":1,\"quote\":\"210 calories per 100 g\",\"kcal\":210,\"grams\":100},{\"source\":2,\"quote\":\"One serving (400 g) contains 920 kcal\",\"kcal\":920,\"grams\":400}]}");
        var found = await new ClientMealEstimate(dish, knowledge, web).ReadAsync("test", "", "كم سعرة ب300 غرام مسخن؟", "", default);
        check(found is { Lines: [{ FromWeb: true, Grams: 300, Calories: 660 }], Sources.Count: 2 } && ClientMealEstimate.Describe(found, true) is var text1 && text1.Contains("من الإنترنت") && text1.Contains("https://a.example/musakhan"), "a dish outside the data uses the web value for the client's amount and names its sources");
        var parts = new Reader("{\"items\":[{\"label\":\"طبخة جدتي\",\"food\":\"zzqx\",\"grams\":400,\"kind\":\"dish\"}]}",
            "{\"items\":[{\"label\":\"رز\",\"food\":\"rice, white, cooked\",\"grams\":100},{\"label\":\"لحمة\",\"food\":\"lamb, cooked\",\"grams\":100},{\"label\":\"سماق\",\"food\":\"zzqx\",\"grams\":2}]}");
        var home = await new ClientMealEstimate(parts, knowledge, new Web(null)).ReadAsync("test", "", "كم سعرة بطبخة جدتي؟", "", default);
        check(home is { Lines.Count: 0, Unknown: ["طبخة جدتي"] } && ClientMealEstimate.Describe(home, true).Contains("ما بدي أخمّن"), "a dish nobody describes is asked about instead of given an invented recipe");
        parts.Calls = 0;
        home = await new ClientMealEstimate(parts, knowledge, new Web(null)).ReadAsync("test", "", "رز ولحمة وسماق", "", default, "رز ولحمة وسماق");
        check(home is { Lines.Count: 2, Assumed: ["طبخة جدتي"] } && home.Lines.All(x => x.Grams is > 190 and < 200) && ClientMealEstimate.Describe(home, true).Contains("مكوناتها المعتادة"), "when the web is unavailable the dish is counted from its usual ingredients and says so");
        using var wiki = System.Text.Json.JsonDocument.Parse("{\"query\":{\"pages\":[{\"pageid\":2,\"title\":\"Hassan Musa Khan\",\"extract\":\"" + new string('x', 80) + "\"},{\"pageid\":1,\"title\":\"Musakhan\",\"extract\":\"" + new string('y', 80) + "\"}]}}");
        check(WikipediaReference.Pick(wiki.RootElement, "musakhan with chicken")?.Url.EndsWith("curid=1") == true && WikipediaReference.Pick(wiki.RootElement, "jefferson curl") is null, "an article is used only when its title is the dish or exercise");
        var page = "{\"query\":{\"pages\":[{\"pageid\":7,\"title\":\"Zarbcheck\",\"extract\":\"" + new string('z', 80) + "\"}]}}";
        var site = new Site(page); var open = new WikipediaReference(new HttpClient(site) { BaseAddress = new Uri("https://wiki.example/") }, TimeProvider.System);
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => open.FindAsync("zarbcheck", default)));
        check(site.Calls == 1 && (await open.FindAsync("Zarbcheck", default))?.Title == "Zarbcheck" && site.Calls == 1, "the same dish is requested from Wikipedia once");
        check(await open.FindAsync("unknowncheck", default) is null && await open.FindAsync("unknowncheck", default) is null && site.Calls == 2, "a missing article is remembered too");
        site.Limited = true;
        try { await open.FindAsync("limitcheck", default); } catch (HttpRequestException) { }
        check(site.Calls == 3 && await open.FindAsync("othercheck", default) is null && site.Calls == 3, "after a rate limit reply no request is sent until the wait is over");
        check(WikipediaReference.UserAgent(null) == "FitnessAssistantBot/1.0" && WikipediaReference.UserAgent("https://example.org/app\r\nX: 1") == "FitnessAssistantBot/1.0 (https://example.org/appX:1)", "a contact is sent only when configured and cannot break the header");
        using var searx = System.Text.Json.JsonDocument.Parse("{\"results\":[{\"title\":\"A\",\"url\":\"https://a.example\",\"content\":\"198 calories in 100 grams\"},{\"title\":\"B\",\"url\":\"javascript:alert(1)\",\"content\":\"x\"},{\"title\":\"C\",\"url\":\"https://c.example\",\"content\":null}]}");
        check(OpenWebSearch.ReadSearxng(searx.RootElement) is [{ Url: "https://a.example" }], "SearXNG results are read and unsafe or empty ones are dropped");
        check(knowledge.HasExercise("dumbbell squat") && !knowledge.HasExercise("jefferson curl zzqx"), "exercises missing from the data are recognised");
        foreach (var question in new[] { "كيف أعمل تمرين الجيفرسون كيرل؟", "How do I do a landmine press?", "شو هو تمرين البيرد دوغ" }) check(ClientAiRouting.AsksAboutExercise(question), "exercise question: " + question);
        foreach (var question in new[] { "كيف أعمل خطة تمارين؟", "كيف أطبخ مقلوبة؟", "How do I change my plan?" }) check(!ClientAiRouting.AsksAboutExercise(question), "not an exercise question: " + question);
        var measured = ClientMealEstimate.HouseholdMeasures("- **السلطة أو الخضار:** كوب واحد (حوالي 75 غرام)\n- سلطة: كوبين\n- شوربة خضار: كوب\n- حليب: كوب\nSalad: 1 cup (75 g)");
        check(measured == "- **السلطة أو الخضار:** صحن صغير (حوالي 75 غرام)\n- سلطة: صحن وسط\n- شوربة خضار: كوب\n- حليب: كوب\nSalad: a small plate (75 g)", "salad is served on a plate while drinks and soup keep their cup");
    }
}
