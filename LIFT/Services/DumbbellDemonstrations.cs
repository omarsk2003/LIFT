using System.Text.RegularExpressions;

namespace LIFT.Services;

public sealed record DumbbellDemonstration(string Id, string Title, string Instructions,
    string FileName = "", string MediaPath = "", string Author = "", string AuthorUrl = "", string LicenseVersion = "",
    string? EndFileName = null, string? EndMediaPath = null, string? ReferenceUrl = null,
    string? RepDbId = null, string? ElbowInstructions = null)
{
    public string SourceUrl => "https://commons.wikimedia.org/wiki/File:" + FileName;
    public string MediaUrl => RepDbId is null ? "https://upload.wikimedia.org/wikipedia/commons/" + MediaPath + "/" + FileName
        : $"/Client/AIAssistant/repdb/{RepDbId}-start.webp";
    public string LicenseUrl => $"https://creativecommons.org/licenses/by-sa/{LicenseVersion}/";
    public string? EndSourceUrl => EndFileName is null ? null : "https://commons.wikimedia.org/wiki/File:" + EndFileName;
    public string? EndMediaUrl => RepDbId is not null ? $"/Client/AIAssistant/repdb/{RepDbId}-peak.webp"
        : EndFileName is null ? null : "https://upload.wikimedia.org/wikipedia/commons/" + EndMediaPath + "/" + EndFileName;
}

public static partial class DumbbellDemonstrations
{
    public const string MessagePrefix = "exercise_gif:";

    private static readonly DumbbellDemonstration Curl = new("curl", "ثني المرفق بالدامبل (بايسبس)",
        """
        شو بتدرّب؟ الحركة الأساسية هي ثني المرفق. البايسبس (العضلة ذات الرأسين العضدية) والعضلة العضدية بيساعدوا على رفع الوزن.

        ١. وضعية البداية: وقف بثبات، وخلي الدامبل جنب الفخذ، والرسغ على استقامة الساعد. خلي أعلى الذراع قريب من جسمك.
        ٢. الرفع: اطلع الزفير واثنِ المرفق. لفّ راحة اليد لفوق إذا بدأت بقبضة محايدة، وارفع الوزن باتجاه الكتف بدون ما تدفع كتفك للأمام.
        ٣. النزول: خذ شهيق ونزّل الدامبل بتحكّم لحد ما ترجع لوضعية البداية ضمن مدى مريح. الرفع والنزول مع بعض تكرار واحد.

        راقب حالك: إذا عم تتأرجح بظهرك، أو رسغك عم ينثني، أو الوزن عم ينزل بسرعة، جرّب وزن أخف. إذا معك دامبل واحد، اعمل الحركة بإيد واحدة وبدّل بين الجهتين.
        """,
        ReferenceUrl: "https://www.acefitness.org/resources/pros/expert-articles/9033/building-better-biceps-evidence-based-exercises-for-strength-and-function/",
        RepDbId: "bicep-curl",
        ElbowInstructions: "بالصورة الأولى، الكوع بجانب جسمك. بالصورة الثانية، الكوع مثني وأعلى الذراع لسه قريب من الجذع. خلّي الحركة من المرفق وتجنّب دفعه لقدّام حتى ترفع الوزن.");

    private static readonly DumbbellDemonstration Hammer = new("hammer", "هامر كيرل بالدامبل",
        """
        ١. البداية: خلّي أعلى الذراع قريب من الجذع، والمرفق جنب جسمك. امسك الدامبل بحيث الإبهام باتجاه الأمام والرسغ على استقامة الساعد.
        ٢. الرفع: اثنِ المرفق وارفع الوزن. حافظ على اتجاه القبضة، وخلي أعلى الذراع ثابت تقريبًا.
        ٣. الرجوع: نزّل الدامبل بتحكّم لحد ما ترجع للبداية. إذا المرفق عم يندفع لقدّام أو الجسم عم يتأرجح، جرّب وزن أخف.
        """,
        RepDbId: "hammer-curl",
        ElbowInstructions: "بالصورة الأولى، خلّي الكوع جنب الجذع. بالصورة الثانية، اثنِ الكوع ليرتفع الساعد باتجاه الكتف، وخلي أعلى الذراع ثابت تقريبًا. إذا الكوع عم يندفع لقدّام، خفّف الوزن.");

    private static readonly DumbbellDemonstration Overhead = new("overhead", "تمديد الترايسبس فوق الرأس بيد واحدة",
        """
        ١. البداية: ارفع الدامبل فوق رأسك بيد واحدة ضمن مدى مريح، وخلي أعلى الذراع قريب من جانب الرأس.
        ٢. النزول: اثنِ المرفق حتى ينزل الدامبل خلف رأسك ببطء. راقب إن أعلى الذراع يضل ثابت تقريبًا، ووقّف النزول عند الحد المريح إلك.
        ٣. الرفع: مدّ المرفق بتحكّم حتى يرجع الدامبل فوق رأسك. تجنّب دفع المرفق لبرا أو تقويس الظهر حتى ترفع الوزن.
        """,
        RepDbId: "single-arm-dumbbell-overhead-tricep-extension",
        ElbowInstructions: "بالصورة الأولى، المرفق ممدود والذراع بجانب الرأس. بالصورة الثانية، اثنِ المرفق حتى ينزل الساعد خلف الرأس. خلي أعلى الذراع قريب من الرأس وتجنّب فتح المرفق لبرا.");

    private static readonly DumbbellDemonstration Fly = new("fly", "تفتيح الصدر بالدامبل",
        "تمدّد على بنش ثابت وابدأ والدامبلز فوق صدرك. حافظ على ثني خفيف بالمرفقين، وافتح ذراعيك تدريجيًا ضمن مدى مريح، وبعدين رجّعهم لفوق بنفس المسار.",
        "DumbbellFlye.gif", "a/a5", "Mohamed Ouda", "https://commons.wikimedia.org/wiki/User:Mohamed_Ouda", "3.0");

    private static readonly DumbbellDemonstration PreacherCurl = new("preacher", "ثني المرفق على بنش البايسبس",
        "اسند ذراعك على مسند بنش البايسبس. اثنِ المرفق وارفع الدامبل بهدوء، وبعدين نزّله بتحكّم بدون ما ترفع ذراعك عن المسند.",
        "PreacherBenchBicepsCurl.gif", "0/08", "Mohamed Ouda", "https://commons.wikimedia.org/wiki/User:Mohamed_Ouda", "3.0");

    public static DumbbellDemonstration? Find(string? modelTag) => modelTag switch
    {
        MessagePrefix + "curl" => Curl,
        MessagePrefix + "fly" => Fly,
        MessagePrefix + "preacher" => PreacherCurl,
        MessagePrefix + "hammer" => Hammer,
        MessagePrefix + "overhead" => Overhead,
        _ => null
    };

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
