using LIFT.Models;

namespace LIFT.Services;

/// <summary>Fixed assistant messages in the client's own language, never both at once.</summary>
public static class ClientAiReplyLanguage
{
    private static readonly Dictionary<string, string> ArabicErrors = new()
    {
        ["Conversation not found."] = "المحادثة غير موجودة.",
        ["Review and explicitly confirm your profile data before generation."] = "راجع بيانات ملفك وأكّدها قبل التوليد.",
        ["Review and confirm your data before requesting generation."] = "راجع بياناتك وأكّدها قبل طلب التوليد.",
        ["Generation inputs changed. Review and confirm your updated data."] = "تغيّرت بيانات ملفك بعد تجهيز التأكيد. اطلب الخطة من جديد لمراجعة البيانات المحدّثة.",
        ["This confirmation expired. Prepare an updated request."] = "انتهت صلاحية التأكيد. اطلب الخطة من جديد.",
        ["Generation failed. Start a new request to retry."] = "فشل التوليد. ابدأ طلبًا جديدًا.",
        ["This request is no longer generating."] = "هذا الطلب لم يعد قيد التوليد.",
        ["Request changed concurrently. Reload its status."] = "تغيّر الطلب أثناء التنفيذ. حدّث الصفحة لمعرفة حالته.",
        ["Generation could not be completed. No plan was published. Start a new request to retry."] = "تعذّر إكمال التوليد ولم تُنشر أي خطة. ابدأ طلبًا جديدًا.",
        ["The draft or account changed. Reload the conversation and try again."] = "تغيّرت المسودة أو بيانات الحساب. حدّث المحادثة وحاول مرة أخرى."
    };

    private static readonly Dictionary<string, string> ArabicValues = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Build strength"] = "زيادة القوة", ["Lose weight"] = "إنقاص الوزن", ["Improve fitness"] = "تحسين اللياقة", ["Build muscle"] = "بناء العضلات",
        ["fitness"] = "لياقة", ["Build a consistent routine"] = "بناء روتين ثابت", ["Build a consistent fitness routine"] = "بناء روتين رياضي ثابت",
        ["home-cooked meals"] = "وجبات بيتية", ["No stated restrictions"] = "لا توجد قيود مذكورة", ["Maintain health"] = "الحفاظ على الصحة", ["Other"] = "أخرى", ["Beginner"] = "مبتدئ", ["Intermediate"] = "متوسط", ["Advanced"] = "متقدم",
        ["Home"] = "البيت", ["Gym"] = "الجيم", ["Outdoors"] = "في الخارج", ["Mixed"] = "متنوع", ["Low"] = "منخفض", ["Light"] = "خفيف",
        ["Moderate"] = "متوسط", ["High"] = "عالٍ", ["none"] = "لا يوجد", ["has"] = "يوجد", ["unsure"] = "غير متأكد",
        ["workout"] = "تمارين", ["nutrition"] = "تغذية", ["weekly"] = "أسبوعية", ["daily"] = "يومية",
        ["Approved specialist plan"] = "من خطة معتمدة من المختص",
        ["Estimated maintenance · Mifflin-St Jeor · specialist review required"] = "تقدير لتثبيت الوزن · معادلة Mifflin-St Jeor · يلزم مراجعة المختص"
    };

    public static ClientAiResult Localize(ClientAiResult result, bool arabic) =>
        arabic && result.Error is { } error && ArabicErrors.TryGetValue(error, out var text) ? result with { Error = text } : result;

    /// <summary>Translates known profile choices; anything the client typed is shown as written.</summary>
    public static string Value(string? value, bool arabic) => string.IsNullOrWhiteSpace(value) ? "—"
        : arabic && ArabicValues.TryGetValue(value.Trim(), out var text) ? text : value.Trim();
}
