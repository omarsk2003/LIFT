using LIFT.Models;
using LIFT.Services;

if (args.FirstOrDefault() == "--plan-request-inputs") { PlanRequestInputChecks.Run(); return; }
if (args.FirstOrDefault() == "--plan-generation-smoke") { await PlanGenerationSmoke.Run(args); return; }

if (args.FirstOrDefault() == "--evaluate") { await AiEvaluation.Run(args); return; }
if (args.FirstOrDefault() == "--meal-agent-evaluate") { await MealAgentChecks.Evaluate(args); return; }
if (args.FirstOrDefault() == "--meal-choice-evaluate") { await MealChoiceEvaluation.Run(args); return; }
if (args.FirstOrDefault() == "--pdf-smoke") { await PlanPdfChecks.Smoke(args); return; }
if (args.FirstOrDefault() == "--knowledge-eval") { await KnowledgeEvaluation.Run(args); return; }
if (args.FirstOrDefault() == "--regional-check")
{
    var knowledge = new ClientKnowledge(args[1]);
    var mansaf = knowledge.Retrieve("كم سعرة في المنسف؟");
    var kabsa = knowledge.Retrieve("كبسة بالدجاج واللحم");
    var chicken = knowledge.Retrieve("كبسة بالدجاج");
    var maqluba = knowledge.Retrieve("المقلوبة بالدجاج والباذنجان");
    var cafeteria = knowledge.Retrieve("Nutrition5k white rice chicken", focus: "nutrition");
    if (mansaf.RegionalFoods is not [{ KcalPer100g: 239.86m, ProteinPer100g: 12.27m }] ||
        kabsa.RegionalFoods.Length != 2 || chicken.RegionalFoods is not [{ KcalPer100g: 108.43m }] ||
        maqluba.RecipeNote is null || maqluba.RegionalFoods.Length != 0 ||
        !maqluba.Foods.Any(x => x.Id == 2709930) ||
        cafeteria.CafeteriaDishes.Length == 0 || cafeteria.CafeteriaIngredients.Length == 0)
        throw new InvalidOperationException("Regional source or metadata retrieval failed.");
    Console.WriteLine("PASS regional variants, maqluba components and Nutrition5k metadata retrieval.");
    return;
}
if (args.FirstOrDefault() == "--lunch-check")
{
    var knowledge = new ClientKnowledge(args[1]);
    var lunchDay = new DateOnly(2026, 12, 21);
    var target = ClientLunchPortions.Resolve(2350, [], lunchDay);
    var approved = ClientLunchPortions.Resolve(2350,
        [new NutritionPlanMeal { MealName = "Lunch", Description = "Chicken and rice\n650 kcal | P 45g" }], lunchDay);
    if (target is not { Calories: 825, Estimated: true } || approved is not { Calories: 650, Estimated: false } ||
        ClientLunchPortions.Resolve(null, [], lunchDay) is not null)
        throw new Exception("Lunch target resolution failed");
    foreach (var dish in new[] { "منسف باللحم والجميد", "كبسة بالدجاج", "مقلوبة بالدجاج والباذنجان" })
    {
        var answer = ClientLunchPortions.Answer($"طبخنا {dish} وفي سلطة. قديش أحط بصحني للغدا؟", approved, knowledge);
        if (answer is null || !answer.Contains("ملاعق كبيرة") && !answer.Contains("ملعقة كبيرة") ||
            !answer.Contains("650 سعرة") || !answer.Contains("المجموع التقريبي"))
            throw new Exception("Lunch serving failed: " + dish);
        Console.WriteLine(answer);
    }
    Console.WriteLine("PASS approved lunch target, daily fallback and component quantities.");
    return;
}
if (args.FirstOrDefault() == "--meal-confirm-check")
{
    var knowledge = new ClientKnowledge(args[1]);
    _ = ClientLunchPortions.Answer("طبخنا كبسة بالدجاج ومعها سلطة، قديش أحط بصحني للغدا؟",
        new ClientLunchPortions.Target(825, true, 2350), knowledge, out var suggestion);
    if (suggestion is not { Calories: 828, Protein: > 0, Carbs: > 0, Fat: > 0 } ||
        !suggestion.Description.Contains("295 غرام") || !suggestion.Description.Contains("230 غرام"))
        throw new Exception("Suggested portion nutrition should match displayed component quantities.");
    if (ClientSuggestedMeal.Recognize("أكلت نفس الوجبة اللي اقترحتها") != ClientSuggestedMeal.Confirmation.SamePortion ||
        ClientSuggestedMeal.Recognize("أكلت نفس الوجبة كم سعره ضايل الي؟") != ClientSuggestedMeal.Confirmation.SamePortion ||
        ClientSuggestedMeal.Recognize("إذا أكلت نفس الوجبة كم ضايل؟") != ClientSuggestedMeal.Confirmation.None ||
        ClientSuggestedMeal.Recognize("أكلتها") != ClientSuggestedMeal.Confirmation.SamePortion ||
        ClientSuggestedMeal.Recognize("أكلت نص الوجبة") != ClientSuggestedMeal.Confirmation.AdjustedPortion ||
        ClientSuggestedMeal.Recognize("أكلت ١٥٠ غرام رز و١٠٠ غرام دجاج") != ClientSuggestedMeal.Confirmation.AdjustedPortion ||
        ClientSuggestedMeal.Recognize("لسا ما أكلتها") != ClientSuggestedMeal.Confirmation.None ||
        ClientSuggestedMeal.Recognize("أكلت تفاحة") != ClientSuggestedMeal.Confirmation.None)
        throw new Exception("Only confirmed matching portions may be recorded.");
    var half = ClientSuggestedMeal.Adjust(suggestion, "أكلت نص الوجبة", knowledge);
    var changed = ClientSuggestedMeal.Adjust(suggestion, "أكلت ١٥٠ غرام رز و١٠٠ غرام دجاج", knowledge);
    if (half is not { Calories: 414, Protein: 34.27m } || !half.Description.Contains("147.5 غرام") ||
        changed is not { Calories: 407, Protein: 30.97m } || !changed.Description.Contains("150 غرام") ||
        !changed.Description.Contains("100 غرام"))
        throw new Exception($"Actual component calculations failed: {half?.Calories}/{half?.Protein}; {changed?.Calories}/{changed?.Protein}");
    var noSalad = ClientSuggestedMeal.Adjust(suggestion, "أكلت بس 150 غرام رز و100 غرام دجاج", knowledge);
    if (noSalad is not { Calories: 383, Protein: 29.9m } || noSalad.Description.Contains("السلطة"))
        throw new Exception("Explicitly limiting eaten components must omit omitted foods.");
    suggestion.LoggedComponentsJson = half.ComponentsJson;
    var corrected = ClientSuggestedMeal.Adjust(suggestion, "عدّل الرز 100 غرام", knowledge);
    if (corrected is null || !corrected.Description.Contains("الدجاج المطبوخ دون عظم 115 غرام") ||
        ClientSuggestedMeal.Adjust(suggestion, "أكلت نص الوجبة", knowledge)?.Calories != 414)
        throw new Exception("Correction should retain previous actual quantities and repeated fractions must not halve them again.");
    if (!ClientSuggestedMeal.DailyBalance(2350, [new() { Calories = 828 }]).Contains("1522") ||
        ClientSuggestedMeal.DailyBalance(2350, [new() { Calories = 828 }, new()]).Contains("1522"))
        throw new Exception("Remaining calories must distinguish incomplete entries.");
    Console.WriteLine("PASS precise suggested portions, confirmation recognition and calorie balance.");
    return;
}
if (args.FirstOrDefault() == "--mixed-lunch-check")
{
    var knowledge = new ClientKnowledge(args[1]);
    var target = new ClientLunchPortions.Target(825, true, 2350);
    ClientMixedLunch.Dish[] dishes = [new("شوربة عدس", "Soup, lentil", "", "side"),
        new("كبسة", "", "دجاج", "main")];
    var combined = ClientMixedLunch.Calculate(dishes, "طبخنا شوربة عدس وكبسة بالدجاج للغدا", target, knowledge);
    if (combined.Suggestion is not { Calories: >= 820 and <= 830, Protein: > 40 } ||
        !combined.Reply.Contains("250 غرام") || !combined.Reply.Contains("150 سعرة") ||
        !combined.Reply.Contains("كبسة") || !combined.Reply.Contains("ملعقة كبيرة ممسوحة"))
        throw new Exception("The mixed meal must use one target and include all food portions.");
    var clarify = ClientMixedLunch.Calculate([dishes[0], dishes[1] with { Details = "" }],
        "طبخنا شوربة عدس وكبسة للغدا", target, knowledge);
    if (!clarify.Clarify || clarify.Suggestion is not null) throw new Exception("Unknown protein must be clarified.");
    var second = ClientMixedLunch.Calculate([new("مندي", "Mandi", "", "main"),
        new("شوربة خضار", "Soup, vegetable", "", "side")], "مندي وشوربة خضار للغدا", target, knowledge);
    if (second.Suggestion is null || !second.Reply.Contains("مندي") || !second.Reply.Contains("شوربة خضار"))
        throw new Exception("Other dishes must also be supported via the knowledge base.");
    Console.WriteLine(combined.Reply);
    Console.WriteLine("PASS common meal budget, unknown protein clarification, alternative dish combination.");
    return;
}
if (args.FirstOrDefault() == "--workout-log-check")
{
    const string reportText = "اليوم عملت بنش برس 3 جولات 10 عدات وزن 50 كيلو وسكوات 4 جولات 8 عدات وزن 60 كيلو";
    const string reportJson = """
        {"status":"ready","question":"","exercises":[{"name":"بنش برس","weight":50,"unit":"kg","sets":3,"reps":10,"weightNote":"unspecified"},{"name":"سكوات","weight":60,"unit":"kg","sets":4,"reps":8,"weightNote":"unspecified"}]}
        """;
    var report = ClientWorkoutLog.Parse(reportJson, reportText);
    if (!ClientWorkoutLog.IsRequest(reportText) || report.Status != "ready" || report.Exercises.Length != 2 ||
        ClientWorkoutLog.IsRequest("رح اعمل سكوات 3 جولات 10 عدات وزن 50 كيلو") ||
        ClientWorkoutLog.Parse(reportJson, "عملت بنش 3 جولات 10 عدات وزن 50").Status != "clarify")
        throw new Exception("Workout extraction must retain actual reported values.");
    var record = ClientWorkoutLog.ToEntry(report.Exercises[0], Guid.NewGuid(), new DateOnly(2026, 12, 21), DateTimeOffset.UtcNow);
    if (record.WeightKg != 50 || record.Sets != 3 || record.Reps != 10) throw new Exception("Workout record calculation failed.");
    var knowledge = new ClientKnowledge(args[1]);
    var wger = knowledge.Retrieve("كيف أعمل قفز الرافعات؟", focus: "workout");
    if (!wger.Exercises.Any(x => x.Source == "wger" && x.Author is not null && x.License is not null))
        throw new Exception("Wger retrieval must preserve attribution.");
    Console.WriteLine("PASS workout performance extraction and attributed wger retrieval.");
    return;
}

var count = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception(name); count++; Console.WriteLine("PASS " + name); }
var curlDemo = DumbbellDemonstrations.ForQuestion("معي دامبل، كيف أتمرن؟");
foreach (var (layout, name, measure) in new[]
{
    ("bowl", "شوربة عدس", "زبدية صغيرة"),
    ("sandwich", "خبز السندويشة", "رغيف صغير"),
    ("bread", "خبز عربي", "نصف رغيف"),
    ("plate", "رز مطبوخ", "نصف كوب")
})
{
    var reply = new ClientPhotoMeal.Reply("plate", layout, name, "",
        [new(name, 80, measure, layout == "plate" ? "rice" : layout == "bowl" ? "soup" : "bread")]);
    var persisted = ClientPhotoMeal.Read(ClientPhotoMeal.PlateTag, ClientPhotoMeal.Serialize(reply));
    Check(persisted?.Layout == layout &&
          persisted.Items[0].Measure == (layout switch {
              "plate" => "حوالي 8 ملعقة كبيرة ممسوحة",
              "bread" => "حوالي 1.33 رغيف عربي، إذا كان الرغيف حوالي 60 غرام",
              _ => measure
          }),
        "food photo preserves layout and appropriate household units for " + layout);
}
var photoMeal = MaqlubaPlate.Read(MaqlubaPlate.FromIngredients("مع دجاج وفي سلطة"));
Check(photoMeal.Count == 3 && photoMeal[0].Measure == "٨ ملاعق كبيرة ممسوحة",
    "photo maqluba plate shows rice spoons and confirmed sides");
Check(MaqlubaPlate.Read(MaqlubaPlate.FromIngredients("بدونهم وبلا سلطة")).Count == 1 &&
      MaqlubaPlate.FromIngredients("مع سمك") is null && MaqlubaPlate.Read("maqluba_plate:random").Count == 0,
    "photo maqluba plate omits absent items and rejects unconfirmed ingredients");
Check(ClientHomeMeal.IsAmbiguousCookedMeal("اليوم طبخنا مقلوبه بالبيت شو الكميات الي احطها؟")
      && !ClientHomeMeal.IsAmbiguousCookedMeal("طبخنا مقلوبة. شو الكمية اللي أحطها بصحني؟")
      && !ClientHomeMeal.IsAmbiguousCookedMeal("طبخنا مقلوبة. كم سعرة حرارية في 100 غرام؟"),
    "cooked-meal clarification distinguishes ambiguous quantities from a serving request");
Check(ClientHomeMeal.ConfirmsPortion("آه قصدي حصتي") && !ClientHomeMeal.ConfirmsPortion("آه قصدي الوصفة"),
    "portion confirmation does not capture an explicit recipe request");
Check(ClientHomeMeal.IsIngredientReply("مع دجاج") && ClientHomeMeal.MissingIngredients("مع دجاج") == "في سلطة أو خضار جنب الطبخة؟"
      && ClientHomeMeal.MissingIngredients("مع سمك وبلا سلطة") is null,
    "home meal only asks for missing ingredients and respects explicit absence of salad");
var hammerDemo = DumbbellDemonstrations.ForQuestion("كيف أعمل هامر كيرل؟");
var overheadDemo = DumbbellDemonstrations.ForQuestion("ورّيني وضعية الكوع في تمديد الترايسبس فوق الرأس");
Check(hammerDemo?.RepDbId == "hammer-curl" && overheadDemo?.RepDbId == "single-arm-dumbbell-overhead-tricep-extension",
    "dumbbell technique questions select their own RepDB movement");
Check(DumbbellDemonstrations.ForQuestion("اشرحلي بصورة كيف وضعية الكوع", "exercise_gif:hammer") == hammerDemo
      && DumbbellDemonstrations.ForQuestion("اشرحلي بصورة كيف وضعية الكوع") is null,
    "elbow follow-up stays with the last demonstrated exercise");
Check(DumbbellDemonstrations.ReplyFor("اشرحلي بصورة كيف وضعية الكوع", hammerDemo!) == hammerDemo!.ElbowInstructions
      && DumbbellDemonstrations.ReplyFor("كيف أعمل هامر كيرل؟", hammerDemo) == hammerDemo.Instructions,
    "elbow follow-up uses focused guidance and the original question retains full steps");
Check(curlDemo?.Id == "curl" && curlDemo.Instructions.Contains("المرفق"), "Arabic dumbbell question gets an Arabic curl demonstration");
Check(DumbbellDemonstrations.ForQuestion("شو أسعار الاشتراك إذا معي دامبل؟") is null,
    "unrelated dumbbell mention does not attach a demonstration");
Check(DumbbellDemonstrations.ForQuestion("كيف أعمل تفتيح الصدر بالدامبل؟")?.Id == "fly",
    "dumbbell fly question selects the matching GIF");
Check(DumbbellDemonstrations.ForQuestion("Show me a barbell biceps curl") is null,
    "barbell question does not attach a dumbbell GIF");
Check(DumbbellDemonstrations.Find("exercise_gif:curl") == curlDemo &&
      DumbbellDemonstrations.Find("exercise_gif:https://example.org/test.gif") is null,
    "saved reply only renders known demonstration IDs");
var p = new ClientProfile { BirthDate = new(1996,12,1), HeightCm = 180, StartingWeightKg = 80, ActivityLevel = "moderate" };
var day = new DateOnly(2026,12,1);
var workoutClient = Guid.NewGuid();
TimedWorkoutBlock[] workoutBlocks = [new(2, 6), new(6, 8)];
var timedWorkout = TimedWorkoutService.BuildSession(workoutClient, day, 17, "dumbbells", workoutBlocks);
Check(timedWorkout?.TotalMinutes == 17, "workout time includes warm-up and rest");
Check(TimedWorkoutService.BuildSession(workoutClient, day, 16, "dumbbells", workoutBlocks) is null,
    "workout exceeding available minutes is rejected");
Check(TimedWorkoutService.BuildSession(workoutClient, day, 17, "bodyweight", workoutBlocks) is null,
    "workout requiring unavailable equipment is rejected");
Check(TimedWorkoutService.BuildSession(workoutClient, day, 5, "bodyweight", [new(1, 3)])?.TotalMinutes == 5,
    "short bodyweight workout fits its time budget");
Check(TimedWorkoutService.BuildSession(workoutClient, day, 4, "bodyweight", [new(1, 1)]) is null,
    "workout cannot start below minimum session time");
var targets = ClientAiNutritionPolicy.Estimate(p, 80, "male", true, day)!;
Check(targets.Calories == 2760, "maintenance formula is deterministic");
Check(ClientAiNutritionPolicy.ValidTargets(targets), "calculated macros match calories");
Check(ClientAiNutritionPolicy.Estimate(p,80,null,true,day) is null, "no sex inference");
Check(ClientAiNutritionPolicy.Estimate(p,80,"male",null,day) is null, "no health status inference");
Check(ClientAiNutritionPolicy.Estimate(p,80,"male",false,day) is null, "medical case blocked");
p.BirthDate = new(2012,1,1);
Check(ClientAiNutritionPolicy.Estimate(p,80,"male",true,day) is null, "minor estimate blocked");
Check(!ClientAiNutritionPolicy.ValidTargets(new(2000,10,10,10,"test")), "contradictory targets rejected");
var meals = Enumerable.Range(1,3).Select(i => new AiMealDraft { Day=1,Name="Meal",Description="Quantities",Protein=targets.Protein/3,Carbs=targets.Carbs/3,Fat=targets.Fat/3 }).ToList();
Check(ClientAiNutritionPolicy.ValidMeals(meals,1,targets), "balanced daily meals accepted");
Check(!ClientAiNutritionPolicy.ValidMeals(meals,7,targets), "missing weekly days rejected");
meals[0].Protein=0;
Check(!ClientAiNutritionPolicy.ValidMeals(meals,1,targets), "macro imbalance rejected");
Check(ClientAiWorkflow.Summary(targets,[new ClientFoodEntry {Description="Unknown meal"}],true).Contains("لا يمكن حساب"),"unknown intake never gets an exact remaining allowance");
Check(ClientAiWorkflow.Summary(targets,[new ClientFoodEntry {Calories=400}],false).Contains("2360"),"remaining calories computed by server");
var under = new List<AiMealDraft> {
 new(){Day=1,Name="A",Description="100g ingredients",Protein=18,Carbs=65,Fat=20},
 new(){Day=1,Name="B",Description="100g ingredients",Protein=35,Carbs=60,Fat=18},
 new(){Day=1,Name="C",Description="100g ingredients",Protein=28,Carbs=60,Fat=15}};
var fitted=ClientAiNutritionPolicy.FitPortions(under,1,new(2000,100,250,66.67m,"test"));
Check(ClientAiNutritionPolicy.ValidMeals(fitted,1,new(2000,100,250,66.67m,"test")),"portion scaling preserves nutrient ratios and meets target");
Check(fitted.All(x=>x.Description.Contains("multiply ALL")),"scaled ingredient portions are disclosed");
Check(under[0].Protein==18,"portion fitting does not mutate original meal");
var locationMessages = new List<AiMessage> {
    new() { Role = "assistant", ModelName = ClientAiConversationContext.LocationRequest, Body = "Which city?" },
    new() { Role = "user", Body = "Find nearby gyms" }
};
Check(ClientAiConversationContext.PendingLocationRequest(locationMessages) == "Find nearby gyms", "location follow-up retains original request");
foreach (var city in new[] { "Amman", "عمان" })
{
    var input = ClientAiConversationContext.ClassificationInput(city,
        ClientAiConversationContext.PendingLocationRequest(locationMessages));
    Check(input.Contains("Find nearby gyms") && input.Contains(city), "location context includes original request and " + city);
}
locationMessages[0].ModelName = ClientAiConversationContext.ScopeGuard;
Check(ClientAiConversationContext.PendingLocationRequest(locationMessages) is null, "scope refusal never becomes a location request");
locationMessages[0].ModelName = ClientAiConversationContext.LocationRequest;
locationMessages[0].Role = "user";
Check(ClientAiConversationContext.PendingLocationRequest(locationMessages) is null, "user message cannot impersonate a pending location question");
Check(ClientAiConversationContext.PendingLocationRequest([]) is null, "new conversation has no pending location");
Check(ClientAiConversationContext.ClassificationInput("What is protein?", null) == "What is protein?", "independent questions remain unchanged");
await AiReliabilityChecks.Run(Check);
await MealAgentChecks.Run(Check);
await MealEstimateChecks.RunAsync(Check);
PreparedMealChecks.Run(Check);
await PastryChecks.RunAsync(Check);
await ExerciseCoachChecks.RunAsync(Check);
await PlanPdfChecks.Run(Check);
Console.WriteLine($"{count} checks passed.");

