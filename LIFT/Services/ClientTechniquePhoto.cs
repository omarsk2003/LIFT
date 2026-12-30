using System.Text.Json;
using System.Text.RegularExpressions;

namespace LIFT.Services;

/// <summary>
/// Reviews one photo of the client doing an exercise. Asked for an opinion, the vision model praised a sagging push-up and
/// called a curl a lunge. So it only says where the joints are and whether the back follows a straight line; the angles, the
/// verdict and every word of the reply come from here, and whatever cannot be measured is said to be unknown.
/// </summary>
public static class ClientTechniquePhoto
{
    public enum Family { None, Line, Lunge, Squat, Hinge, Curl, Bridge }
    public sealed record Joint(double X, double Y, bool Visible);
    public sealed record Joints(Joint Ear, Joint Shoulder, Joint Elbow, Joint Wrist, Joint Hip, Joint Knee, Joint Ankle);
    public sealed record Look(string Spine, Joints Joints, string Exercise);
    public sealed record Finding(string Status, string Arabic, string English);
    /// <param name="Exercise">The exercise judged, or null when it is not known.</param>
    public sealed record Review(string? Exercise, Family Family, bool Measured, Finding[] Findings);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The words sent with a photo ask about form rather than food.</summary>
    public static bool Asks(string prompt) => Regex.IsMatch(prompt,
        @"تكني[كق]|وضعي|فورم|[أا]دائي|حركتي|تمرين|تمارين|بتمرن|(?<!\p{L})[أا]لعب|\b(?:form|technique|posture|exercise|workout|doing (?:it|this) (?:right|correctly))\b", RegexOptions.IgnoreCase)
        || ClientExerciseGuides.SubjectOf(prompt) is not null || FamilyOf(prompt) != Family.None;

    private static string? IdOf(string name) => ClientExerciseGuides.ExtraIn(name)?.Id ?? ClientExerciseGuides.Named(name).FirstOrDefault()?.Id;

    public static Family FamilyOf(string name) => IdOf(name) switch
    {
        "bicep-curl" or "hammer-curl" => Family.Curl,
        "db-squat" => Family.Squat,
        "incline-push-ups" or "push-up" or "plank" => Family.Line,
        "lunge" or "bulgarian-split-squat" => Family.Lunge,
        "bodyweight-squat" or "squat" or "db-goblet-squat" => Family.Squat,
        "deadlift" or "romanian-deadlift" or "barbell-row" => Family.Hinge,
        "glute-bridge" or "hip-thrust" => Family.Bridge,
        null when Regex.IsMatch(name, @"\b(?:bicep|biceps|hammer|dumbbell|barbell|ez[ -]bar) curls?\b|بايسبس|بايسيبس|هامر", RegexOptions.IgnoreCase) => Family.Curl,
        _ => Family.None
    };

    private static readonly string[] Names = ["ear", "shoulder", "elbow", "wrist", "hip", "knee", "ankle"];
    private static readonly object LookSchema = new
    {
        type = "object", required = new[] { "base", "spine", "joints", "exercise" },
        properties = new Dictionary<string, object>
        {
            ["base"] = new { type = "string", @enum = new[] { "standing", "bent_over", "one_knee_down", "kneeling", "sitting", "lying_face_up", "face_down_on_hands", "hanging", "running", "no_person" } },
            ["spine"] = new { type = "string", @enum = new[] { "straight", "rounded_upward_like_an_arch", "sagging_or_arched_inward", "cannot_tell" } },
            ["joints"] = new { type = "object", required = Names, properties = Names.ToDictionary(x => x, _ => (object)new { type = "object", required = new[] { "x", "y", "visible" },
                properties = new { x = new { type = "integer" }, y = new { type = "integer" }, visible = new { type = "boolean" } } }) },
            ["exercise"] = new { type = "string", maxLength = 60 }
        }
    };
    // Neutral on purpose: naming the expected exercise or the common mistakes made the model see them.
    private const string LookPrompt = "Locate the joints of the exercising person on the side of the body nearest the camera (for a lunge, the front leg). " +
        "Give the centre of each joint as x and y on a 0-1000 grid, x from the left edge, y from the top edge. visible=false when it is hidden. " +
        "base: how the body is supported. spine: the shape of the line from hips to neck. exercise: the usual English gym name of what the person is doing, or none.";
    private const string BackPrompt = "Imagine a ruler laid from the hips to the shoulders of this person. outline: does the back touch the ruler along its length, " +
        "or does the middle of the back bulge far away from it? Describe first, then choose.";
    private static readonly object BackSchema = new { type = "object", required = new[] { "description", "choice" }, properties = new {
        description = new { type = "string", maxLength = 160 }, choice = new { type = "string", @enum = new[] { "touches_ruler", "bulges_away", "cannot_see" } } } };
    private sealed record Back(string Choice);

    public static async Task<Review?> ReviewAsync(IOllamaClient ai, string model, string prompt, string image, CancellationToken ct)
    {
        var look = JsonSerializer.Deserialize<Look>(await ai.ChatAsync(model, [new("user", LookPrompt, [image])], LookSchema, 500, ct, contextTokens: 8192), Json);
        if (look?.Joints is not { Ear: not null, Shoulder: not null, Elbow: not null, Wrist: not null, Hip: not null, Knee: not null, Ankle: not null })
            throw new InvalidDataException("Invalid technique review.");
        // The client's own words decide; the model's guess is used only when they did not name the exercise.
        var named = FamilyOf(prompt) != Family.None || ClientExerciseGuides.SubjectOf(prompt) is not null;
        var exercise = named ? prompt : look.Exercise ?? "";
        var family = FamilyOf(exercise);
        if (!named && family == Family.None) return new(null, Family.None, false, []);
        var name = NameOf(exercise);
        if (family == Family.None) return new(name, family, false, []);
        var (width, height) = Size(Convert.FromBase64String(image));
        var findings = Measure(family, look.Joints, width, height, name);
        // A guessed name that the joints do not support is not repeated to the client.
        if (findings is null) return new(named ? name : null, named ? family : Family.None, false, []);
        if (family is Family.Hinge or Family.Squat)
        {
            var back = JsonSerializer.Deserialize<Back>(await ai.ChatAsync(model, [new("user", BackPrompt, [image])], BackSchema, 160, ct, contextTokens: 4096), Json);
            if (back?.Choice == "bulges_away") findings.Insert(0, new("fix", "ضهرك مقوّس. خفف الوزن، ارفع صدرك، وشدّ بطنك قبل ما تتحرك.", "Your back is rounded. Use less weight, lift your chest and brace before you move."));
            else if (back?.Choice == "touches_ruler") findings.Insert(0, new("ok", "ضهرك مستقيم.", "Your back is straight."));
        }
        return new(name, family, findings.Count > 0, findings.ToArray());
    }

    private static string NameOf(string text) => IdOf(text)
        ?? (Regex.IsMatch(text, "hammer|هامر", RegexOptions.IgnoreCase) ? "hammer-curl" : "bicep-curl");

    private static double Angle(Joint a, Joint b, Joint c)
    {
        double ux = a.X - b.X, uy = a.Y - b.Y, vx = c.X - b.X, vy = c.Y - b.Y;
        var size = Math.Sqrt((ux * ux + uy * uy) * (vx * vx + vy * vy));
        return size == 0 ? double.NaN : Math.Acos(Math.Clamp((ux * vx + uy * vy) / size, -1, 1)) * 180 / Math.PI;
    }
    private static double Distance(Joint a, Joint b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    /// <summary>0 when the first joint is straight above the second, 90 when level with it.</summary>
    private static double Lean(Joint top, Joint bottom) => Math.Atan2(Math.Abs(top.X - bottom.X), bottom.Y - top.Y) * 180 / Math.PI;

    /// <summary>What the joints show, or null when they do not fit this exercise and nothing may be said.</summary>
    public static List<Finding>? Measure(Family family, Joints grid, int width, int height, string exercise)
    {
        Joint At(Joint x) => new(x.X * width / 1000, x.Y * height / 1000, x.Visible);
        Joint shoulder = At(grid.Shoulder), elbow = At(grid.Elbow), wrist = At(grid.Wrist), hip = At(grid.Hip), knee = At(grid.Knee), ankle = At(grid.Ankle);
        var torso = Distance(shoulder, hip);
        if (!shoulder.Visible || !hip.Visible || torso < .08 * Math.Max(width, height)) return null;
        var list = new List<Finding>();
        void Ok(string arabic, string english) => list.Add(new("ok", arabic, english));
        void Fix(string arabic, string english) => list.Add(new("fix", arabic, english));
        void Note(string arabic, string english) => list.Add(new("note", arabic, english));
        var lean = Lean(shoulder, hip);
        var kneeAngle = knee.Visible && ankle.Visible ? Angle(hip, knee, ankle) : double.NaN;
        var elbowAngle = elbow.Visible && wrist.Visible ? Angle(shoulder, elbow, wrist) : double.NaN;
        var arm = Distance(shoulder, elbow) > .15 * torso && Distance(elbow, wrist) > .08 * torso;
        switch (family)
        {
            case Family.Line:
                // The body has to be stretched out and closer to level than to upright.
                if (!ankle.Visible || lean is < 40 || Lean(shoulder, ankle) < 45 || Angle(shoulder, hip, ankle) < 110) return null;
                var bend = Angle(shoulder, hip, ankle);
                var share = Math.Abs(ankle.X - shoulder.X) < 1 ? 0 : (hip.X - shoulder.X) / (ankle.X - shoulder.X);
                var low = hip.Y > shoulder.Y + share * (ankle.Y - shoulder.Y);
                if (bend >= 167) Ok("جسمك خط مستقيم تقريبًا من الكتف للكاحل.", "Your body is close to a straight line from shoulder to ankle.");
                else if (low) Fix("وركك نازل عن خط جسمك. شدّ بطنك وأردافك وارفعه شوي.", "Your hips sag below the line of your body. Brace your stomach and glutes and lift them a little.");
                else Fix("وركك مرفوع عن خط جسمك. نزّله لحد ما يصير جسمك خط واحد.", "Your hips are above the line of your body. Lower them until you are in one line.");
                if (exercise == "push-up" && arm && wrist.Visible)
                    if (Math.Abs(wrist.X - shoulder.X) <= .4 * torso) Ok("إيدك تحت كتفك.", "Your hand is under your shoulder.");
                    else Fix("إيدك بعيدة عن كتفك. قرّبها لتصير تحت الكتف.", "Your hand is far from your shoulder. Bring it under the shoulder.");
                break;
            case Family.Lunge:
                if (double.IsNaN(kneeAngle) || lean > 60 || hip.Y > ankle.Y) return null;
                if (kneeAngle > 135) return null;
                if (kneeAngle is >= 72 and <= 115) Ok($"زاوية ركبتك الأمامية حوالي {kneeAngle:0} درجة، وهاد المطلوب (قريب من 90).", $"Your front knee is at about {kneeAngle:0} degrees, close to the 90 you want.");
                else if (kneeAngle < 72) Fix($"ركبتك الأمامية مثنية كثير (حوالي {kneeAngle:0} درجة). خذ خطوة أطول.", $"Your front knee is bent too far (about {kneeAngle:0} degrees). Take a longer step.");
                else Note($"زاوية ركبتك الأمامية حوالي {kneeAngle:0} درجة. إذا هاي آخر نقطة بتنزلها، انزل شوي كمان لحد ما تقرّب من 90.", $"Your front knee is at about {kneeAngle:0} degrees. If this is your lowest point, go a little lower, towards 90.");
                Trunk(20, 32);
                break;
            case Family.Squat:
                if (double.IsNaN(kneeAngle) || lean > 75 || hip.Y > ankle.Y) return null;
                if (kneeAngle > 140) return null;
                if (kneeAngle <= 105) Ok($"نزلتك منيحة: زاوية الركبة حوالي {kneeAngle:0} درجة.", $"Good depth: your knee is at about {kneeAngle:0} degrees.");
                else Note($"زاوية ركبتك حوالي {kneeAngle:0} درجة. إذا هاي آخر نقطة بتنزلها، حاول تنزل أكثر طالما ضهرك مستقيم.", $"Your knee is at about {kneeAngle:0} degrees. If this is your lowest point, try to go lower while your back stays straight.");
                Trunk(45, 58);
                break;
            case Family.Hinge:
                // Standing tall shows nothing about the lift.
                if (lean < 25) return null;
                if (exercise is "deadlift" or "romanian-deadlift" && arm && !double.IsNaN(elbowAngle))
                    if (elbowAngle >= 150) Ok("إيديك ممدودة، وهاد الصح.", "Your arms are straight, as they should be.");
                    else Fix("إيديك مثنية. خليهم ممدودين والشغل من الورك والرجلين.", "Your arms are bent. Keep them straight and work from the hips and legs.");
                break;
            case Family.Curl:
                if (lean > 45 || !arm || double.IsNaN(elbowAngle) || elbowAngle > 150) return null;
                var line = Math.Abs(hip.Y - shoulder.Y) < 1 ? shoulder.X : shoulder.X + (elbow.Y - shoulder.Y) / (hip.Y - shoulder.Y) * (hip.X - shoulder.X);
                if (Math.Abs(elbow.X - line) <= .42 * torso) Ok("كوعك قريب من جسمك.", "Your elbow stays close to your body.");
                else Fix("كوعك بعيد عن جسمك. ثبّته جنبك وخلي الحركة من الكوع بس.", "Your elbow is away from your body. Keep it at your side and move only the forearm.");
                if (lean <= 17) Ok("جذعك مستقيم بدون ميلان.", "Your trunk is upright.");
                else Fix($"جسمك مايل حوالي {lean:0} درجة. وقف مستقيم، وإذا ما زبطت خفف الوزن.", $"You are leaning about {lean:0} degrees. Stand upright, and use less weight if you cannot.");
                break;
            case Family.Bridge:
                if (!knee.Visible || hip.Y < Math.Min(shoulder.Y, knee.Y) - .3 * torso) return null;
                var open = Angle(shoulder, hip, knee);
                if (double.IsNaN(open) || open < 100) return null;
                if (open >= 160) Ok("وركك مرفوع منيح، وجسمك خط من الكتف للركبة.", "Your hips are high, in one line from shoulder to knee.");
                else Note($"زاوية الورك حوالي {open:0} درجة. إذا هاي أعلى نقطة، ارفع أكثر وشدّ أردافك.", $"Your hip is at about {open:0} degrees. If this is the top, lift higher and squeeze your glutes.");
                break;
            default: return null;
        }
        return list;

        void Trunk(double good, double limit)
        {
            if (lean <= good) Ok("جذعك بوضع منيح.", "Your trunk is in a good position.");
            else if (lean > limit) Fix($"جذعك مايل كثير لقدّام (حوالي {lean:0} درجة). ارفع صدرك وشدّ بطنك.", $"You lean far forward (about {lean:0} degrees). Lift your chest and brace.");
        }
    }

    /// <summary>Pixel size of a PNG, JPEG or WebP; the joints come on a square grid and need the real proportions.</summary>
    public static (int Width, int Height) Size(byte[] b)
    {
        if (b.Length > 24 && b[0] == 137) return (b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19], b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23]);
        if (b.Length > 30 && b[0] == 'R' && b[12] == 'V')
            return b[15] switch
            {
                (byte)'X' => (1 + (b[24] | b[25] << 8 | b[26] << 16), 1 + (b[27] | b[28] << 8 | b[29] << 16)),
                (byte)'L' => (1 + (b[21] | (b[22] & 0x3F) << 8), 1 + (b[22] >> 6 | b[23] << 2 | (b[24] & 0x0F) << 10)),
                _ => ((b[26] | b[27] << 8) & 0x3FFF, (b[28] | b[29] << 8) & 0x3FFF)
            };
        for (var i = 2; i + 9 < b.Length && b[i] == 0xFF;)
        {
            if (b[i + 1] is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC)) return (b[i + 7] << 8 | b[i + 8], b[i + 5] << 8 | b[i + 6]);
            i += 2 + (b[i + 2] << 8 | b[i + 3]);
        }
        throw new InvalidDataException("The image size could not be read.");
    }

    public static string Describe(Review review, string prompt, bool arabic)
    {
        var guide = ClientExerciseGuides.Find(review.Exercise);
        var extra = ClientExerciseGuides.Extras.FirstOrDefault(x => x.Id == review.Exercise);
        var name = arabic && ClientExerciseGuides.ArabicName(prompt) ? guide?.Title ?? extra?.Title ?? "" : guide?.Name ?? ClientExerciseGuides.DisplayName(extra?.English ?? "");
        var retake = arabic ? "صوّر من الجنب وجسمك كله باين، وإنت بأصعب نقطة بالحركة، وبإضاءة منيحة." : "Take it from the side with your whole body in view, at the hardest point of the movement, in good light.";
        var pain = Regex.IsMatch(prompt, @"وجع|[أا]لم(?!\p{L})|بوجع|pain|hurt", RegexOptions.IgnoreCase)
            ? arabic ? "\n\nوبما إنك ذكرت وجع: وقّف هالتمرين لحد ما يشوفك مدرب أو مختص، حتى لو الوضعية بالصورة مبينة منيحة." : "\n\nYou mentioned pain: stop this exercise until a coach or clinician has seen you, even if the photo looks fine." : "";
        if (review.Exercise is null)
            return (arabic ? "**ما قدرت أعرف أي تمرين بالصورة، فما بحكم على التكنيك تخمين.**\nابعث الصورة مرة ثانية واكتب معها اسم التمرين، مثل: «وضعيتي بالسكوات صح؟». "
                : "**I could not tell which exercise this is, so I will not guess about the technique.**\nSend the photo again with the name of the exercise, such as \"is my squat right?\". ") + retake + pain;
        var checklist = guide is null || !arabic ? "" : "\n\n**قارن حالك بهالنقاط**\n" + string.Join("\n", guide.Mistakes.Select(x => $"- إذا {x.Wrong}: {x.Right}."));
        if (!review.Measured)
            return (review.Family == Family.None
                ? arabic ? $"**{name}: هالتمرين ما بقدر أقيسه من صورة، فما بعطيك حكم مش أكيد.**" : $"**{name}: I cannot measure this exercise from a photo, so I will not give an uncertain verdict.**"
                : arabic ? $"**{name}: ما بقدر أحكم من هالصورة.** المفاصل مش باينة منيح، أو الصورة مش بأصعب نقطة بالحركة.\n{retake}" : $"**{name}: I cannot judge this photo.** The joints are not clear enough, or it was not taken at the hardest point.\n{retake}") + checklist + pain;
        string Lines(string status) => string.Join("\n", review.Findings.Where(x => x.Status == status).Select(x => "- " + (arabic ? x.Arabic : x.English)));
        bool Any(string status) => review.Findings.Any(x => x.Status == status);
        var text = (Any("fix") ? arabic ? "⚠️ **مش صح تمامًا، في إشي بدو تعديل.**" : "⚠️ **Not quite right: something needs fixing.**"
            : Any("ok") ? arabic ? "✅ **اللي قدرت أقيسه بالصورة صح.**" : "✅ **What I could measure in this photo is right.**"
            : arabic ? "**في ملاحظة على هاللقطة.**" : "**One note about this photo.**") + "\n" + (arabic ? "التمرين: " : "Exercise: ") + name;
        if (Any("fix")) text += (arabic ? "\n\n**بدو تعديل**\n" : "\n\n**To fix**\n") + Lines("fix");
        if (Any("ok")) text += (arabic ? "\n\n**صح**\n" : "\n\n**Right**\n") + Lines("ok");
        if (Any("note")) text += (arabic ? "\n\n**ملاحظة**\n" : "\n\n**Note**\n") + Lines("note");
        return text + checklist + (arabic
            ? "\n\nهاد قياس تقريبي للقطة وحدة، وما بغني عن مدرب يشوف الحركة كلها. لصورة أدق: " : "\n\nThis is an approximate measurement of one moment and does not replace a coach who sees the whole movement. For a better photo: ") + retake + pain;
    }
}
