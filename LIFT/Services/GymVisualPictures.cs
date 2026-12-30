using System.Text.Json;
using System.Text.RegularExpressions;

namespace LIFT.Services;

/// <summary>
/// Animated exercise pictures, © Gym visual (https://gymvisual.com/), as listed by github.com/hasaneyldrm/exercises-dataset.
/// That repository's MIT licence does NOT cover the pictures: using them outside this local, educational copy needs a licence
/// from Gym visual. So they are off unless the app runs in Development with ExercisePictures:Source = "gymvisual", they are shown
/// at their permitted 180×180 with the owner's credit, and no picture file is kept in this project.
/// </summary>
public static class GymVisualPictures
{
    public const string TagPrefix = DumbbellDemonstrations.MessagePrefix + "gv:";
    public const string Address = "https://cdn.jsdelivr.net/gh/hasaneyldrm/exercises-dataset@7455efae41b330c265e7cd4b78dfa848e7ce5ebd/videos/";
    public sealed record Entry(string Name, string File);
    private static Entry[] entries = [];
    public static bool Enabled { get; private set; }

    // Chosen by looking at each animation. The ones in OwnExercisePictures are missing from the collection, or its entry of that name shows another
    // movement: its "superman push-up" is a push-up and its "bench hip extension" is a kickback on a bench with a straight leg.
    private static readonly Dictionary<string, string> Chosen = new()
    {
        ["cable-kickback"] = "0228-Kpajagk", ["machine-shoulder-press"] = "2318-dNFYIU1", ["cable-pallof-press"] = "0979-9pa4H5m",
        ["jumping-jacks"] = "3220-f9lVSSI", ["shadow-boxing"] = "2271-hoXt6wv", ["body-tricep-press"] = "0816-fSrPP6B",
        ["side-lying-hip-abduction"] = "0710-7WaDzyL", ["step-ups"] = "0431-aXtJhlg", ["incline-push-ups"] = "0493-B1EVP9F",
        ["isometric-chest-squeeze"] = "1297-HbSG1Pw", ["single-leg-glute-bridge"] = "3645-rmEukuS", ["reverse-crunches"] = "0872-nCU1Ekp",
        ["inchworm"] = "1471-ZgsNQ6d", ["db-squat"] = "0413-HsvHqgf", ["hip-abduction"] = "0597-CHpahtl",
        ["chest-press-machine"] = "0577-T0yTjgW", ["machine-chest-fly"] = "0596-v3xmPAR", ["incline-treadmill-walk"] = "3666-rjiM4L3",
        ["stationary-bike"] = "2138-H1PESYI", ["elliptical-trainer"] = "2141-rjtuP6X", ["machine-reverse-fly"] = "0602-myfUsKf",
        ["lying-leg-curl"] = "0586-17lJ1kr", ["cable-crunch"] = "0175-WW95auq", ["machine-seated-crunch"] = "1452-Wgaz7pm",
        ["db-goblet-squat"] = "1760-yn8yg1r", ["squat"] = "0043-qXTaZnJ", ["bulgarian-split-squat"] = "0410-qx4fgX7",
        ["bodyweight-squat"] = "3119-75Bgtjy", ["romanian-deadlift"] = "0085-wQ2c4XD", ["deadlift"] = "0032-ila4NZS",
        ["db-bench-press"] = "0289-SpYC0Kp", ["bench-press"] = "0025-EIeI8Vf", ["push-up"] = "0662-I4hDWkc",
        ["pull-up"] = "0652-lBDjFxJ", ["lat-pulldown"] = "0198-RVwzP10", ["seated-cable-row"] = "0861-fUBheHs",
        ["single-arm-db-row"] = "0292-C0MA9bC", ["barbell-row"] = "0027-eZyBC3j", ["seated-db-press"] = "0405-znQUdHY",
        ["lateral-raise"] = "0334-DsgkuIt", ["lunge"] = "3470-kMzUs9Y", ["side-plank"] = "0705-RKjH6Lt",
        ["plank"] = "2135-VBAWRPG", ["glute-bridge"] = "3013-u0cNiij", ["crunches"] = "0274-TFqbd8t",
        ["tricep-pushdown"] = "0201-3ZflifB", ["dips"] = "0251-9WTm7dq", ["horizontal-leg-press"] = "0739-10Z2DXU",
        ["leg-extension"] = "0585-my33uHU", ["seated-leg-curl"] = "0599-Zg3XY7P", ["standing-calf-raise"] = "1373-bJYHBIN",
        ["face-pull"] = "0233-ZfyAGhK", ["mountain-climbers"] = "0630-RJgzwny", ["dead-bug"] = "0276-iny3m5y",
        ["bicep-curl"] = "0294-NbVPDMW", ["hammer-curl"] = "0313-slDvUAU", ["single-arm-dumbbell-overhead-tricep-extension"] = "0362-nAuHPcD",
        ["db-fly"] = "0308-yz9nUhF", ["db-preacher-curl"] = "0372-jivWf8n"
    };

    // Where the animation shows the same movement with a small difference, the client is told what differs.
    private static readonly Dictionary<string, (string Arabic, string English)> Notes = new()
    {
        ["plank"] = ("بالصورة في وزن على الضهر، إنت اعمله بدون وزن.", "The picture shows a weight on the back; do it without one."),
        ["cable-pallof-press"] = ("بالصورة مطاط بدل الكيبل، والحركة نفسها.", "The picture uses a band instead of the cable; the movement is the same."),
        ["jumping-jacks"] = ("بالصورة الإيدين لمستوى الكتف. بالنسخة الكاملة ارفعهم فوق راسك.", "The picture stops with the arms at shoulder height; the full version brings them overhead."),
        ["shadow-boxing"] = ("الصورة بتبين لكمة وحدة. إنت بدّل بين الإيدين وضلّ متحرك.", "The picture shows one punch; alternate your hands and keep moving."),
        ["body-tricep-press"] = ("بالصورة الإيدين على بار. إنت بتقدر تستخدم أي سطح ثابت بارتفاع صدرك.", "The picture uses a bar; any stable surface at chest height works.")
    };
    public static string? NoteFor(string? id, bool arabic) => id is not null && UrlFor(id) is not null && Notes.TryGetValue(id, out var note) ? arabic ? note.Arabic : note.English : null;

    public static void Configure(bool enabled, string directory)
    {
        var file = Path.Combine(directory, "gymvisual-exercises.json");
        entries = enabled && File.Exists(file) ? JsonSerializer.Deserialize<Entry[]>(File.ReadAllText(file), new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [] : [];
        Enabled = entries.Length > 0;
    }

    private static string[] Words(string name) => Regex.Matches(name.ToLowerInvariant(), "[a-z0-9]+").Select(x => x.Value.Length > 3 ? x.Value.TrimEnd('s') : x.Value)
        .Select(x => x == "db" ? "dumbbell" : x).Where(x => x is not ("exercise" or "the" or "a" or "with")).Distinct().ToArray();

    // "Arnold press" without equipment means the dumbbell one, not the kettlebell one.
    private static int Ordinary(string? extra) => extra switch { null => 0, "dumbbell" => 1, "barbell" => 2, "cable" => 3, "lever" => 4, _ => 5 };

    /// <summary>The animation of exactly this exercise: every word of the name, and at most one more, such as the equipment.</summary>
    public static Entry? Search(string englishName)
    {
        var wanted = Words(englishName);
        return !Enabled || wanted.Length == 0 ? null : entries.Select(x => (Entry: x, Words: Words(x.Name)))
            .Where(x => wanted.All(x.Words.Contains) && x.Words.Length <= wanted.Length + 1)
            .OrderBy(x => x.Words.Length).ThenBy(x => Ordinary(x.Words.Except(wanted).FirstOrDefault())).ThenBy(x => x.Entry.File, StringComparer.Ordinal).Select(x => x.Entry).FirstOrDefault();
    }

    /// <summary>The animation for one of the app's own picture ids, or null when the usual pictures are to be shown.</summary>
    public static string? UrlFor(string? id)
    {
        if (!Enabled || id is null || OwnExercisePictures.Ids.Contains(id)) return null;
        var file = Chosen.GetValueOrDefault(id) ?? Search(id.Replace('-', ' '))?.File;
        return file is null ? null : Address + file + ".gif";
    }

    public static Entry? FromTag(string? tag) => !Enabled || tag is null || !tag.StartsWith(TagPrefix, StringComparison.Ordinal) ? null
        : entries.FirstOrDefault(x => x.File == tag[TagPrefix.Length..]);
}
