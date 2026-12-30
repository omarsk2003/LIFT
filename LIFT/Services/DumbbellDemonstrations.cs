using System.Text.RegularExpressions;

namespace LIFT.Services;

public sealed record DumbbellDemonstration(string Id, string Title, string Instructions,
    string FileName = "", string MediaPath = "", string Author = "", string AuthorUrl = "", string LicenseVersion = "",
    string? EndFileName = null, string? EndMediaPath = null, string? ReferenceUrl = null,
    string? RepDbId = null, string? ElbowInstructions = null,
    bool Remote = false, bool Held = false, string? EndCaption = null, string? EnglishTitle = null, string? StartCaption = null, string? AnimationFile = null, string? ArabicTitle = null)
{
    /// <summary>One animation of the whole movement, shown instead of the two pictures where it may be used.</summary>
    public string? AnimationUrl => AnimationFile is not null ? GymVisualPictures.Address + AnimationFile + ".gif" : OwnExercisePictures.UrlFor(RepDbId) ?? GymVisualPictures.UrlFor(RepDbId);
    public bool OwnAnimation => AnimationFile is null && OwnExercisePictures.UrlFor(RepDbId) is not null;
    public string SourceUrl => "https://commons.wikimedia.org/wiki/File:" + FileName;
    public string MediaUrl => RepDbId is null ? "https://upload.wikimedia.org/wikipedia/commons/" + MediaPath + "/" + FileName
        : Remote ? $"{RepDbPictures.Address}{RepDbId}-{(Held ? "main" : "start")}.webp"
        : $"/Client/AIAssistant/repdb/{RepDbId}-start.webp";
    public string LicenseUrl => $"https://creativecommons.org/licenses/by-sa/{LicenseVersion}/";
    public string? EndSourceUrl => EndFileName is null ? null : "https://commons.wikimedia.org/wiki/File:" + EndFileName;
    public string? EndMediaUrl => Held ? null : Remote ? $"{RepDbPictures.Address}{RepDbId}-peak.webp" : RepDbId is not null ? $"/Client/AIAssistant/repdb/{RepDbId}-peak.webp"
        : EndFileName is null ? null : "https://upload.wikimedia.org/wikipedia/commons/" + EndMediaPath + "/" + EndFileName;
}

public static partial class DumbbellDemonstrations
{
    public const string MessagePrefix = "exercise_gif:";

    private static readonly DumbbellDemonstration Curl = new("curl", "Dumbbell Bicep Curl",
        """
        شو بتدرّب؟ الحركة الأساسية هي ثني المرفق. البايسبس (العضلة ذات الرأسين العضدية) والعضلة العضدية بيساعدوا على رفع الوزن.

        ١. وضعية البداية: وقف بثبات، وخلي الدامبل جنب الفخذ، والرسغ على استقامة الساعد. خلي أعلى الذراع قريب من جسمك.
        ٢. الرفع: اطلع الزفير واثنِ المرفق. لفّ راحة اليد لفوق إذا بدأت بقبضة محايدة، وارفع الوزن باتجاه الكتف بدون ما تدفع كتفك للأمام.
        ٣. النزول: خذ شهيق ونزّل الدامبل بتحكّم لحد ما ترجع لوضعية البداية ضمن مدى مريح. الرفع والنزول مع بعض تكرار واحد.

        راقب حالك: إذا عم تتأرجح بظهرك، أو رسغك عم ينثني، أو الوزن عم ينزل بسرعة، جرّب وزن أخف. إذا معك دامبل واحد، اعمل الحركة بإيد واحدة وبدّل بين الجهتين.
        """,
        ReferenceUrl: "https://www.acefitness.org/resources/pros/expert-articles/9033/building-better-biceps-evidence-based-exercises-for-strength-and-function/",
        RepDbId: "bicep-curl",
        ElbowInstructions: "بالصورة الأولى، الكوع بجانب جسمك. بالصورة الثانية، الكوع مثني وأعلى الذراع لسه قريب من الجذع. خلّي الحركة من المرفق وتجنّب دفعه لقدّام حتى ترفع الوزن.",
        ArabicTitle: "بايسبس بالدمبل");

    private static readonly DumbbellDemonstration Hammer = new("hammer", "Hammer Curl",
        """
        ١. البداية: خلّي أعلى الذراع قريب من الجذع، والمرفق جنب جسمك. امسك الدامبل بحيث الإبهام باتجاه الأمام والرسغ على استقامة الساعد.
        ٢. الرفع: اثنِ المرفق وارفع الوزن. حافظ على اتجاه القبضة، وخلي أعلى الذراع ثابت تقريبًا.
        ٣. الرجوع: نزّل الدامبل بتحكّم لحد ما ترجع للبداية. إذا المرفق عم يندفع لقدّام أو الجسم عم يتأرجح، جرّب وزن أخف.
        """,
        RepDbId: "hammer-curl",
        ElbowInstructions: "بالصورة الأولى، خلّي الكوع جنب الجذع. بالصورة الثانية، اثنِ الكوع ليرتفع الساعد باتجاه الكتف، وخلي أعلى الذراع ثابت تقريبًا. إذا الكوع عم يندفع لقدّام، خفّف الوزن.",
        ArabicTitle: "هامر كيرل بالدمبل");

    private static readonly DumbbellDemonstration Overhead = new("overhead", "Single-Arm Overhead Triceps Extension",
        """
        ١. البداية: ارفع الدامبل فوق رأسك بيد واحدة ضمن مدى مريح، وخلي أعلى الذراع قريب من جانب الرأس.
        ٢. النزول: اثنِ المرفق حتى ينزل الدامبل خلف رأسك ببطء. راقب إن أعلى الذراع يضل ثابت تقريبًا، ووقّف النزول عند الحد المريح إلك.
        ٣. الرفع: مدّ المرفق بتحكّم حتى يرجع الدامبل فوق رأسك. تجنّب دفع المرفق لبرا أو تقويس الظهر حتى ترفع الوزن.
        """,
        RepDbId: "single-arm-dumbbell-overhead-tricep-extension",
        ElbowInstructions: "بالصورة الأولى، المرفق مثني والدمبل خلف الرأس. بالصورة الثانية، المرفق ممدود والدمبل فوق الرأس. خلي أعلى الذراع قريب من الرأس وتجنّب فتح المرفق لبرا.",
        StartCaption: "تحت، المرفق مثني خلف الرأس", EndCaption: "فوق، المرفق ممدود",
        ArabicTitle: "ترايسبس فوق الرأس بإيد وحدة");

    private static readonly DumbbellDemonstration Fly = new("fly", "Dumbbell Fly",
        "تمدّد على بنش ثابت وابدأ والدامبلز فوق صدرك. حافظ على ثني خفيف بالمرفقين، وافتح ذراعيك تدريجيًا ضمن مدى مريح، وبعدين رجّعهم لفوق بنفس المسار.",
        RepDbId: "db-fly", Remote: true, EndCaption: "نهاية الحركة", EnglishTitle: "Dumbbell Fly",
        ArabicTitle: "تفتيح الصدر بالدمبل");

    private static readonly DumbbellDemonstration PreacherCurl = new("preacher", "Dumbbell Preacher Curl",
        "اسند ذراعك على مسند بنش البايسبس. اثنِ المرفق وارفع الدامبل بهدوء، وبعدين نزّله بتحكّم بدون ما ترفع ذراعك عن المسند.",
        RepDbId: "db-preacher-curl", Remote: true, EndCaption: "بعد ثني المرفق", EnglishTitle: "Dumbbell Preacher Curl",
        ArabicTitle: "بايسبس على البنش");

    private const string ArabicSuffix = ":ar";
    /// <summary>Marks whether the picture is titled in Arabic, because the client wrote the exercise name in Arabic.</summary>
    public static string WithName(string tag, bool arabic) => (tag.EndsWith(ArabicSuffix, StringComparison.Ordinal) ? tag[..^ArabicSuffix.Length] : tag) + (arabic ? ArabicSuffix : "");

    // An exercise without a known Arabic name gets no title at all rather than one in the other language.
    public static DumbbellDemonstration? Find(string? tag) => tag is not null && tag.EndsWith(ArabicSuffix, StringComparison.Ordinal)
        ? FindPlain(tag[..^ArabicSuffix.Length]) is { } demo ? demo with { Title = demo.ArabicTitle ?? "" } : null : FindPlain(tag);

    private static DumbbellDemonstration? FindPlain(string? modelTag) => modelTag switch
    {
        MessagePrefix + "curl" => Curl,
        MessagePrefix + "fly" => Fly,
        MessagePrefix + "preacher" => PreacherCurl,
        MessagePrefix + "hammer" => Hammer,
        MessagePrefix + "overhead" => Overhead,
        _ => FromRemoteTag(modelTag)
    };

    /// <summary>Tags of the exercises whose pictures come from RepDB itself: "repdb:squat:p" for a pair, ":m" for one held position.</summary>
    public static string RemoteTag(string id, bool held) => $"{MessagePrefix}repdb:{id}:{(held ? "m" : "p")}";
    public static string TagFor(ClientExerciseGuides.Guide guide) => RemoteTag(guide.Id, guide.Held);

    private static DumbbellDemonstration? FromRemoteTag(string? tag)
    {
        if (GymVisualPictures.FromTag(tag) is { } animation) return new(animation.File, ClientExerciseGuides.DisplayName(animation.Name), "", EnglishTitle: ClientExerciseGuides.DisplayName(animation.Name), AnimationFile: animation.File);
        if (tag is null || RemoteTagShape().Match(tag) is not { Success: true } match) return null;
        var id = match.Groups["id"].Value;
        var guide = ClientExerciseGuides.Find(id);
        var extra = ClientExerciseGuides.Extras.FirstOrDefault(x => x.Id == id);
        // Its only picture is the licensed one, which is switched off here.
        if (extra is not null && extra.Tag is null) return null;
        var name = guide?.English ?? extra?.English ?? id.Replace("db-", "dumbbell-").Replace('-', ' ');
        name = ClientExerciseGuides.DisplayName(name);
        return new(id, name, "", RepDbId: id, Remote: true, Held: match.Groups["kind"].Value == "m", EndCaption: guide?.End, EnglishTitle: name, StartCaption: guide?.Start,
            ArabicTitle: guide?.Title ?? extra?.Title);
    }

    [GeneratedRegex(@"^exercise_gif:repdb:(?<id>[a-z0-9]+(?:-[a-z0-9]+)*):(?<kind>[pm])$")]
    private static partial Regex RemoteTagShape();

    public static DumbbellDemonstration? ForQuestion(string question, string? previousTag = null)
    {
        if (!MovementQuestion().IsMatch(question) || OtherEquipment().IsMatch(question)) return null;
        if (PreacherName().IsMatch(question)) return PreacherCurl;
        if (HammerName().IsMatch(question)) return Hammer;
        if (OverheadName().IsMatch(question)) return Overhead;
        if (FlyName().IsMatch(question)) return Fly;
        if (CurlName().IsMatch(question) || BasicDumbbellQuestion().IsMatch(question)) return Curl;
        return ElbowFollowUp().IsMatch(question) ? Find(previousTag) : null;
    }

    public static string ReplyFor(string question, DumbbellDemonstration demo) =>
        ElbowFollowUp().IsMatch(question) ? demo.ElbowInstructions ?? demo.Instructions : demo.Instructions;

    [GeneratedRegex(@"\bhammer\s+curl\b|هامر\s+كيرل", RegexOptions.IgnoreCase)]
    private static partial Regex HammerName();

    [GeneratedRegex(@"\b(?:single.arm\s+)?(?:dumbbell\s+)?overhead\s+triceps?\s+extension\b|(?:تمديد|تمرين)\s+(?:ال)?ترايسبس.{0,25}فوق\s+(?:ال)?ر[اأ]س", RegexOptions.IgnoreCase)]
    private static partial Regex OverheadName();

    [GeneratedRegex(@"^\s*(?:(?:اشرح\s*لي|ورّ?يني)\s+(?:بصورة\s+)?(?:كيف\s+)?)?(?:كيف\s+)?وضع(?:ية)?\s+(?:(?:ال)?كوع|(?:ال)?مرفق)[؟?!.\s]*$", RegexOptions.IgnoreCase)]
    private static partial Regex ElbowFollowUp();

    [GeneratedRegex(@"كيف|ورّ?يني|فرجيني|اشرح|شرح|طريقة|صورة|عرض|how\b|show\b|demonstrat|\bgif\b", RegexOptions.IgnoreCase)]
    private static partial Regex MovementQuestion();

    [GeneratedRegex(@"\b(?:barbell|cable|machine)\b|(?:بالبار|بالكيبل|بالكابل|بالجهاز)", RegexOptions.IgnoreCase)]
    private static partial Regex OtherEquipment();

    [GeneratedRegex(@"preacher|بريتشر|بنش البايسبس", RegexOptions.IgnoreCase)]
    private static partial Regex PreacherName();

    [GeneratedRegex(@"dumbbell\s+fl(?:y|ye|ies)|تفتيح.{0,20}(?:الصدر|دامبل)|رفرفة.{0,12}(?:للصدر|الصدر)", RegexOptions.IgnoreCase)]
    private static partial Regex FlyName();

    [GeneratedRegex(@"\b(?:biceps?\s+curl|dumbbell\s+curl)\b|(?:بايسبس|بايسيبس|باي).{0,24}(?:دامبل|دمبل)|(?:دامبل|دمبل).{0,24}(?:بايسبس|بايسيبس|باي)", RegexOptions.IgnoreCase)]
    private static partial Regex CurlName();

    [GeneratedRegex(@"(?:^|[.!؟?]\s*)(?:عندي|معي|معاي)\s+(?:دامبل|دمبل)(?:ز|ين)?(?:\s+واحد)?[،,\s]+(?:ف[اأ]\s+)?كيف\s+[اأ]تمرّ?ن(?:\s+فيه)?[؟?!.\s]*$|^\s*how (?:can|do) i (?:train|work out) with (?:a |one )?dumbbells?[?\s]*$", RegexOptions.IgnoreCase)]
    private static partial Regex BasicDumbbellQuestion();
}
