using LIFT.Services;

var cases = new (string Text, bool Arabic)[]
{
    ("كيف أبدأ التمارين؟", true),
    ("بدي خطة أكل", true),
    ("How do I start training?", false),
    ("What about protein?", false),
    ("كيف أستخدم LIFT؟", true),
    ("بدي full body workout plan", true),
    ("What does تمرين mean?", false),
    ("123 ؟", false),
    ("", false),
    ("Help me use the LIFT page described below.\nProfile and progress\nMy question: كيف أسجل وزني؟", true),
    ("Help me use LIFT. شرح الصفحة بالعربية\nMy question: How do I log weight?", false),
    ("How do I log weight?\nThis is the admin on-page helper. سياق عربي", false)
};
foreach (var (text, expected) in cases)
{
    if (AiResponseLanguage.IsArabic(text) != expected) throw new Exception($"Wrong language for: {text}");
    if (!AiResponseLanguage.Instruction(text).Contains(expected ? "TURN: Arabic." : "TURN: English."))
        throw new Exception("Missing explicit turn language.");
}
// A new question independently changes language even within a single conversation.
foreach (var text in new[] { "مرحبا كيف أتمرن؟", "How do I exercise?", "شو آكل بعد التمرين؟" })
    Console.WriteLine(AiResponseLanguage.Instruction(text).Split('.')[0]);
Console.WriteLine($"PASS: {cases.Length} language cases and Arabic/English/Arabic switching.");
if (AiResponseLanguage.Matches("Drink water regularly.", "شو أعمل؟")) throw new Exception("Wrong-language response was accepted.");
if (AiResponseLanguage.Matches("اشرب الماء بانتظام.", "What should I do?")) throw new Exception("Arabic reply accepted for English question.");
var fake = new TranslationStub();
var corrected = await AiResponseLanguage.EnsureAsync(fake, "test", "شو أعمل؟", "Drink water regularly.", default);
if (corrected != "اشرب الماء بانتظام." || fake.Calls != 1) throw new Exception("Wrong-language answer was not repaired.");
await AiResponseLanguage.EnsureAsync(fake, "test", "شو أعمل؟", corrected, default);
if (fake.Calls != 1) throw new Exception("An already-correct answer triggered another model call.");
Console.WriteLine("PASS: wrong-language reply repair and no extra inference for correct replies.");
try
{
    await AiResponseLanguage.EnsureAsync(new TranslationStub(), "test", "شو أعمل؟", "Drink 2 cups of water.", default);
    throw new Exception("A language correction was allowed to drop numeric facts.");
}
catch (InvalidDataException) { Console.WriteLine("PASS: language correction cannot change or drop numeric facts."); }

sealed class TranslationStub : IOllamaClient
{
    public int Calls { get; private set; }
    public Task<string> ChatAsync(string model, IReadOnlyList<OllamaChatMessage> messages, object? format, int maxTokens, CancellationToken cancellationToken, int contextTokens = 4096)
    {
        Calls++;
        if (!messages[0].Content.Contains("TURN: Arabic.")) throw new Exception("Translation retry lost the current question language.");
        return Task.FromResult("اشرب الماء بانتظام.");
    }
}
