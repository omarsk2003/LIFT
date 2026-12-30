using LIFT.Models;
using LIFT.Services;

/// <summary>Exercises are explained for a beginner, shown on request, and judged from a photo without inventing mistakes.</summary>
internal static class ExerciseCoachChecks
{
    private sealed class Eyes(params string[] replies) : IOllamaClient
    {
        public List<IReadOnlyList<OllamaChatMessage>> Asked { get; } = [];
        public Task<string> ChatAsync(string model, IReadOnlyList<OllamaChatMessage> messages, object? format, int maxTokens, CancellationToken cancellationToken, int contextTokens = 4096)
        { Asked.Add(messages); return Task.FromResult(replies[Math.Min(Asked.Count, replies.Length) - 1]); }
    }
    private sealed class Cdn(params string[] files) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        { Calls++; return Task.FromResult(new HttpResponseMessage(files.Any(x => request.RequestUri!.AbsolutePath.EndsWith("/" + x + ".webp")) ? System.Net.HttpStatusCode.OK : System.Net.HttpStatusCode.NotFound)); }
    }

    public static async Task RunAsync(Action<bool, string> check)
    {
        var guides = ClientExerciseGuides.All;
        check(guides.Select(x => x.Id).Distinct().Count() == guides.Length && guides.All(x => x.Steps.Length >= 3 && x.Mistakes.Length >= 2 && x.Breathing.Length > 0 && x.Easier.Length > 0),
            "every guide has steps, breathing, mistakes with fixes and an easier version");
        check(guides.All(x => ClientExerciseGuides.Named(x.English) is [var one] && one == x), "every guide is found by its English name and by nothing else");
        foreach (var (text, id) in new[] { ("كيف أعمل تمرين السكوات؟", "bodyweight-squat"), ("كيف بلعب سكوات بالبار", "squat"), ("شو هو تمرين الرفعة المميتة؟", "deadlift"), ("اشرحلي الرفعة الرومانية", "romanian-deadlift"),
            ("كيف أعمل تمرين الضغط", "push-up"), ("كيف أعمل ضغط الأرجل", "horizontal-leg-press"), ("كيف أعمل ضغط الكتف", "seated-db-press"), ("كيف أعمل بنش برس بالدمبل", "db-bench-press"), ("شو يعني بلانك جانبي", "side-plank"), ("ما بعرف كيف العب لانج", "lunge") })
            check(ClientExerciseGuides.Named(text) is [var found] && found.Id == id && ClientExerciseGuides.AsksForGuide(text) && ClientAiRouting.AsksAboutExercise(text), "guide for: " + text);
        foreach (var text in new[] { "كيف أعمل سكوات سومو", "how to do a front squat", "incline dumbbell bench press", "reverse lunge" }) check(ClientExerciseGuides.Named(text).Length == 0, "a variant does not get the basic guide: " + text);
        foreach (var text in new[] { "شو الفرق بين السكوات واللانج؟", "ركبتي بتوجعني بالسكوات شو أعمل؟", "كم مرة ألعب بلانك بالأسبوع؟", "كيف أبدل السكوات بتمرين ثاني؟" })
            check(!ClientExerciseGuides.AsksForGuide(text), "needs its own answer, not the fixed guide: " + text);
        check(ClientExerciseGuides.Named("كيف أعمل خبز ودبس").Length == 0 && ClientExerciseGuides.Named("ضغط الدم عندي عالي").Length == 0 && ClientExerciseGuides.Named("بدي أعبر الجسر").Length == 0, "ordinary words are not exercises");
        var squat = ClientExerciseGuides.Find("bodyweight-squat")!;
        var text1 = ClientExerciseGuides.Explain(squat, false);
        check(new[] { "التجهيز", "الخطوات", "النفس", "أخطاء شائعة", "كيف تعرف", "إذا إنت مبتدئ", "وجع حاد" }.All(text1.Contains) && !text1.Contains("مسجّل بملفك") && ClientExerciseGuides.Explain(squat, true).Contains("مسجّل بملفك"),
            "a beginner gets the whole explanation, with a warning when the profile has a limitation");
        var bug = ClientExerciseGuides.Explain(ClientExerciseGuides.Named("تمرين Dead Bug مش عارف اعمله كيف ممكن اعمله")[0], false);
        check(bug.StartsWith("**Dead Bug**") && !bug.Contains("الحشرة") && !bug.Contains("زيد الوزن") && text1.StartsWith("**Bodyweight Squat**") && guides.All(x => !AiResponseLanguage.IsArabic(x.Name)), "exercises are named in English, and one without weights is not told to add weight");
        foreach (var (text, arabic) in new[] { ("تمرين Dead Bug مش عارف اعمله", false), ("كيف أعمل تمرين الحشرة الميتة", true), ("كيف أعمل البلانك بال gym", true), ("كيف أعمل Arnold Press", false), ("كيف أعمل الأرنولد برس", true) })
            check(ClientExerciseGuides.ArabicName(text) == arabic, "the exercise name follows the client's wording: " + text);
        var bugTag = DumbbellDemonstrations.TagFor(ClientExerciseGuides.Find("dead-bug")!);
        check(ClientExerciseGuides.Explain(ClientExerciseGuides.Find("dead-bug")!, false, true).StartsWith("**الحشرة الميتة**") && DumbbellDemonstrations.Find(DumbbellDemonstrations.WithName(bugTag, true))!.Title == "الحشرة الميتة" && DumbbellDemonstrations.Find(bugTag)!.Title == "Dead Bug",
            "both the explanation and the picture use the client's name");
        check(ClientExerciseGuides.PictureReply(DumbbellDemonstrations.WithName(bugTag, true), true, true, false)!.StartsWith("هاي صور الحشرة الميتة") && ClientExerciseGuides.PictureReply(bugTag, true, true, false)!.StartsWith("هاي صور Dead Bug"), "requested pictures are named the same way");
        check(guides.All(x => !System.Text.RegularExpressions.Regex.IsMatch(ClientExerciseGuides.Explain(x, false, true), "[A-Za-z]{3}")), "an Arabic answer mentions no exercise in English");
        check(DumbbellDemonstrations.Find("exercise_gif:repdb:wall-sit:m:ar") is { Title: "" } && DumbbellDemonstrations.Find("exercise_gif:hammer:ar")!.Title.Contains("هامر") && DumbbellDemonstrations.WithName(bugTag + ":ar", false) == bugTag, "a picture without a known Arabic name has no title, and the wording can change");
        check(ClientExerciseGuides.Explain(ClientExerciseGuides.Find("plank")!, false).Contains("15-30 ثانية"), "a held exercise is dosed in seconds");

        foreach (var text in new[] { "بدي صور للتمرين", "اعطيني صور لتمرين الضغط", "ورجيني السكوات", "show me pictures of the squat", "في صورة؟" }) check(ClientExerciseGuides.WantsPictures(text), "picture request: " + text);
        foreach (var text in new[] { "شو رأيك بصورة صحن الأكل اللي بعثته", "كيف أعمل تمرين السكوات؟", "بدي أغير صورة البروفايل بالحساب تبعي لو سمحت" }) check(!ClientExerciseGuides.WantsPictures(text), "not an exercise picture request: " + text);
        var now = DateTimeOffset.UtcNow;
        AiMessage Said(string role, string body, string? tag = null) => new() { Role = role, Body = body, ModelName = tag, CreatedAt = now };
        var tagOf = DumbbellDemonstrations.TagFor(squat);
        check(ClientExerciseGuides.RecentTopic([Said("assistant", "...", tagOf), Said("user", "كيف أعمل بلانك")]).Tag == tagOf && ClientExerciseGuides.RecentTopic([Said("assistant", "نص"), Said("user", "كيف أعمل بلانك")]).Tag == "exercise_gif:repdb:plank:m:ar"
            && ClientExerciseGuides.RecentTopic([Said("user", "مرحبا")]) is (null, null), "\"send me pictures\" refers to the exercise just discussed");
        AiMessage[] older = [Said("assistant", "...", DumbbellDemonstrations.TagFor(ClientExerciseGuides.Find("dead-bug")!)), Said("user", "تمرين Dead Bug مش عارف اعمله")];
        check(ClientExerciseGuides.RecentTopic([Said("assistant", "شرح", "gemma"), Said("user", "اشرحلي تمرين Side Leg Raises لاني مش عارف اطبقه"), .. older]).Tag == "exercise_gif:repdb:side-lying-hip-abduction:p", "pictures of side leg raises are not pictures of the earlier dead bug");
        check(ClientExerciseGuides.RecentTopic([Said("assistant", "شرح", "gemma"), Said("user", "اشرحلي تمرين Zzqx Hold"), .. older]) is (null, "اشرحلي تمرين Zzqx Hold") && ClientExerciseGuides.RecentTopic([Said("assistant", "شرح", "gemma"), Said("user", "كيف أعمل دوائر الذراعين"), .. older]).Tag == "exercise_gif:repdb:arm-circles:p:ar",
            "an exercise without pictures is still the topic, never the one before it");
        foreach (var option in PlanExerciseCatalog.All)
        {
            var english = ClientExerciseGuides.SubjectOf(option.Id.Replace('_', ' ')); var ar = ClientExerciseGuides.SubjectOf(option.Ar);
            check(english is not null && ar is not null && english.Name == ar.Name && (english.PlanId is null || english.PlanId == option.Id), "plan exercise is known in both languages: " + option.Id);
        }
        foreach (var extra in ClientExerciseGuides.Extras)
        {
            var written = ClientPlanExerciseGuides.For(extra);
            check(written is { Steps.Length: 4, Mistakes.Length: >= 2 } && !ClientExerciseGuides.Explain(written, false, true).Contains("زيد الوزن") | !written.Bodyweight, "plan exercise has a full written guide: " + extra.English);
        }
        check(ClientExerciseGuides.Explain(ClientPlanExerciseGuides.For(ClientExerciseGuides.ExtraIn("تمرين Cable Crunch"))!, false).Contains("اركع قدّام الكيبل") && !ClientExerciseGuides.Explain(ClientPlanExerciseGuides.For(ClientExerciseGuides.ExtraIn("treadmill walking"))!, false).Contains("جولات"),
            "a cable crunch is explained kneeling like its picture, and walking is not counted in sets");
        check(ClientExerciseGuides.Extras.Select(x => x.Id).Distinct().Count() == ClientExerciseGuides.Extras.Length && ClientExerciseGuides.SubjectOf("cable crunch")!.Name == "Cable Crunch" && ClientExerciseGuides.Named("cable crunch").Length == 0, "a cable crunch does not get the crunch guide");
        check(ClientExerciseGuides.Extras.Count(x => x.Tag is null) == 4 && DumbbellDemonstrations.Find("exercise_gif:repdb:lying-leg-curl:p") is null, "an exercise without a free picture shows none when the licensed ones are off");
        var shown = DumbbellDemonstrations.Find(tagOf)!;
        check(shown.MediaUrl.EndsWith("/images/flat/bodyweight-squat-start.webp") && shown.EndMediaUrl!.EndsWith("/bodyweight-squat-peak.webp") && shown.Title == "Bodyweight Squat" && tagOf.Length <= 100, "a squat shows its start and end pictures");
        check(DumbbellDemonstrations.Find("exercise_gif:repdb:plank:m") is { EndMediaUrl: null } plank && plank.MediaUrl.EndsWith("plank-main.webp"), "a held exercise shows one picture");
        check(new[] { "curl", "hammer", "overhead", "fly", "preacher" }.Select(x => DumbbellDemonstrations.Find(DumbbellDemonstrations.MessagePrefix + x)!).Concat(guides.Select(x => DumbbellDemonstrations.Find(DumbbellDemonstrations.TagFor(x))!))
            .All(x => x.RepDbId is not null && (x.MediaUrl.StartsWith(RepDbPictures.Address) || x.MediaUrl.Contains("/repdb/"))), "every exercise picture comes from the one illustration set");
        check(DumbbellDemonstrations.Find("exercise_gif:repdb:../../x:p") is null && DumbbellDemonstrations.Find("exercise_gif:repdb:a b:p") is null, "a tag can never point outside the picture collection");
        check(ClientExerciseGuides.PictureReply(null, false, true, false)!.Contains("لأي تمرين") && ClientExerciseGuides.PictureReply(null, true, true, false)!.Contains("ما عندي صور") && ClientExerciseGuides.PictureReply(tagOf, true, true, false)!.Contains("وضعية البداية"),
            "missing pictures are said plainly");
        check(!ClientExerciseGuides.IsExerciseName("exercise images") && ClientExerciseGuides.IsExerciseName("arnold press exercise"), "a general picture request asks which exercise is meant");
        var cdn = new Cdn("z-press-start", "wall-sit-main"); var pictures = new RepDbPictures(new HttpClient(cdn), Microsoft.Extensions.Logging.Abstractions.NullLogger<RepDbPictures>.Instance);
        check(await pictures.TagAsync("Z Press", default) == "exercise_gif:repdb:z-press:p" && await pictures.TagAsync("wall sit", default) == "exercise_gif:repdb:wall-sit:m" && await pictures.TagAsync("zzqx move", default) is null, "other exercises are looked up by name");
        var calls = cdn.Calls;
        check(await pictures.TagAsync("z press", default) is not null && await pictures.TagAsync("zzqx move", default) is null && await pictures.TagAsync("goblet squat", default) == "exercise_gif:repdb:db-goblet-squat:p" && cdn.Calls == calls, "a known answer is not requested again");

        foreach (var text in new[] { "هيك التكنيك صح ولا لا؟", "شوف وضعيتي بالسكوات", "هيك البايسبس صح؟", "is my form right?" }) check(ClientTechniquePhoto.Asks(text), "technique photo: " + text);
        foreach (var text in new[] { "كم سعرة هالصحن؟", "شو هاد؟" }) check(!ClientTechniquePhoto.Asks(text), "not a technique photo: " + text);
        // Joint positions as the local model reported them for real and drawn photos, on its 0-1000 grid.
        static string Eye(string exercise, int width, int height, params int[] xy) => System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object> { ["base"] = "standing", ["spine"] = "straight", ["exercise"] = exercise,
            ["joints"] = new[] { "ear", "shoulder", "elbow", "wrist", "hip", "knee", "ankle" }.Select((name, i) => (name, value: new { x = xy[i * 2] * 1000 / width, y = xy[i * 2 + 1] * 1000 / height, visible = true })).ToDictionary(x => x.name, x => (object)x.value) });
        static string Png(int width, int height) { var b = new byte[32]; b[0] = 137; b[18] = (byte)(width >> 8); b[19] = (byte)width; b[22] = (byte)(height >> 8); b[23] = (byte)height; return Convert.ToBase64String(b); }
        async Task<(ClientTechniquePhoto.Review Review, string Reply, Eyes Eyes)> Judge(string prompt, int width, int height, string back, string exercise, params int[] xy)
        {
            var eyes = new Eyes(Eye(exercise, width, height, xy), "{\"description\":\"x\",\"choice\":\"" + back + "\"}");
            var review = await ClientTechniquePhoto.ReviewAsync(eyes, "test", prompt, Png(width, height), default);
            return (review!, ClientTechniquePhoto.Describe(review!, prompt, true), eyes);
        }
        int[] sagging = [745,305, 673,354, 662,490, 662,613, 473,490, 374,525, 140,571], level = [734,314, 671,354, 671,455, 671,613, 446,445, 135,613, 135,613],
            bent = [640,347, 563,255, 527,305, 473,382, 374,361, 365,592, 365,620], lungePose = [530,74, 630,381, 763,637, 630,484, 558,860, 804,860, 835,1359], curlPose = [434,104, 373,344, 318,484, 352,478, 444,667, 421,1144, 370,1353];
        var seen = await Judge("شوف تمرين الضغط تبعي صح ولا غلط", 900, 700, "", "push-up", sagging);
        check(seen.Reply.StartsWith("⚠️") && seen.Reply.Contains("وركك نازل") && !seen.Reply.Contains("الكواع"), "a sagging push-up is measured, whatever the model thinks of it");
        seen = await Judge("شوف تمرين الضغط تبعي صح ولا غلط", 900, 700, "", "push-up", level);
        check(seen.Reply.StartsWith("✅") && seen.Reply.Contains("خط مستقيم"), "a straight push-up is confirmed");
        seen = await Judge("وضعيتي بالديدلفت صح؟ ضهري بوجعني", 900, 700, "bulges_away", "none", bent);
        check(seen.Reply.StartsWith("⚠️") && seen.Reply.Contains("ضهرك مقوّس") && seen.Reply.Contains("إيديك ممدودة") && seen.Reply.Contains("وقّف هالتمرين"), "a rounded back is reported, and pain stops the exercise");
        check(seen.Eyes.Asked.All(x => !x[^1].Content.Contains("deadlift") && !x[^1].Content.Contains("ديدلفت")), "the model is never told what to expect in the photo");
        seen = await Judge("هيك التكنيك صح؟", 1024, 1536, "", "lunge", lungePose);
        check(seen.Reply.StartsWith("✅") && seen.Reply.Contains("التمرين: اللانج") && seen.Reply.Contains("94 درجة"), "a good lunge is recognised and its knee angle stated");
        seen = await Judge("تكنيكي صح بهالتمرين؟", 1024, 1536, "", "dumbbell suitcase carry", curlPose);
        check(seen.Review.Exercise is null && seen.Reply.Contains("اسم التمرين") && !seen.Reply.Contains("✅"), "an unrecognised exercise gets a question, not a verdict");
        seen = await Judge("تكنيكي صح بهالتمرين؟", 1024, 1536, "", "lunge", curlPose);
        check(!seen.Review.Measured && !seen.Reply.Contains("✅") && !seen.Reply.Contains("اللانج") && seen.Reply.Contains("اسم التمرين"), "a standing person called a lunge by the model is not praised for a lunge");
        seen = await Judge("هيك البايسبس صح؟", 1024, 1536, "", "none", curlPose);
        check(seen.Reply.StartsWith("✅") && seen.Reply.Contains("كوعك قريب"), "a named curl is measured");
        seen = await Judge("وضعيتي بالفيس بول صح؟", 1024, 1536, "", "none", curlPose);
        check(!seen.Review.Measured && seen.Reply.Contains("ما بقدر أقيسه") && seen.Reply.Contains("قارن حالك"), "an exercise that cannot be measured gets the checklist instead of a verdict");
        check(ClientTechniquePhoto.Size(Convert.FromBase64String(Png(1024, 1536))) == (1024, 1536) && ClientTechniquePhoto.Size([0xFF, 0xD8, 0xFF, 0xE0, 0, 4, 0, 0, 0xFF, 0xC0, 0, 17, 8, 6, 0, 4, 0, 3, 0, 0, 0]) == (1024, 1536), "photo proportions are read from PNG and JPEG");

        foreach (var id in OwnExercisePictures.Ids)
        {
            var known = ClientExerciseGuides.Find(id) is { } guide ? DumbbellDemonstrations.TagFor(guide) : ClientExerciseGuides.Extras.Single(x => x.Id == id).Tag;
            var file = Path.GetFullPath("LIFT/wwwroot" + OwnExercisePictures.UrlFor(id)); var bytes = File.Exists(file) ? File.ReadAllBytes(file) : [];
            check(DumbbellDemonstrations.Find(known) is { OwnAnimation: true } own && own.AnimationUrl == OwnExercisePictures.UrlFor(id) && bytes is [(byte)'G', (byte)'I', (byte)'F', _, _, _, 180, 0, 180, 0, ..]
                && ClientExerciseGuides.PictureReply(known, true, true, false)!.Contains("الحركة كاملة"), "the app's own animation is shown, licensed ones on or off: " + id);
        }
        check(Directory.GetFiles(Path.GetFullPath("LIFT/wwwroot" + OwnExercisePictures.Address)).Length == OwnExercisePictures.Ids.Count && !shown.OwnAnimation, "every own animation file belongs to an exercise");
        check(!GymVisualPictures.Enabled && shown.AnimationUrl is null && DumbbellDemonstrations.Find("exercise_gif:gv:0025-EIeI8Vf") is null, "licensed animations are off by default");
        var data = Path.GetFullPath("LIFT/App_Data/Knowledge");
        GymVisualPictures.Configure(true, data);
        check(GymVisualPictures.Enabled && DumbbellDemonstrations.Find(tagOf)!.AnimationUrl!.EndsWith(".gif") && guides.Count(x => DumbbellDemonstrations.Find(DumbbellDemonstrations.TagFor(x))!.AnimationUrl is null) == 0 && ClientExerciseGuides.Extras.All(x => DumbbellDemonstrations.Find(x.Tag) is { AnimationUrl: not null }) && GymVisualPictures.NoteFor("jumping-jacks", true)!.Contains("فوق راسك") && GymVisualPictures.NoteFor("lunge", true) is null, "locally every guide and plan exercise shows an animation, and a difference from the text is explained");
        check(await pictures.TagAsync("cable crossover zzqx", default) is null && GymVisualPictures.Search("arnold press")?.Name == "dumbbell arnold press" && GymVisualPictures.Search("curl") is null or { Name.Length: < 20 }, "other exercises are matched by their whole name");
        check(DumbbellDemonstrations.Find(await pictures.TagAsync("dumbbell arnold press", default)) is { AnimationUrl: not null } && DumbbellDemonstrations.Find("exercise_gif:gv:../../x") is null, "an animation tag only ever names a listed file");
        GymVisualPictures.Configure(false, data);
        check(!GymVisualPictures.Enabled && DumbbellDemonstrations.Find(tagOf)!.AnimationUrl is null, "turned off, the free pictures are back");
    }
}
