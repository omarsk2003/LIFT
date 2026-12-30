using LIFT.Models;

namespace LIFT.Services;

/// <summary>Exercise choices for generated plans. IDs refer to the local exercise dataset (exercises.json).</summary>
public static class PlanExerciseCatalog
{
    public enum Kind { Reps, Hold, Cardio }
    public sealed record Option(string Id, string Ar, Kind Kind = Kind.Reps);

    // Each position trains one area and owns its options, so no exercise can appear twice in a plan.
    // The last option in each position is gentle, for clients whose limitations rule out the others.
    private static readonly Option[][] Home =
    [
        [new("Bodyweight_Squat", "سكوات بوزن الجسم"), new("Step-up_with_Knee_Raise", "صعود الدرجة مع رفع الركبة"), new("Side_Leg_Raises", "رفع الرجل الجانبي")],
        [new("Incline_Push-Up", "ضغط مائل على سطح مرتفع"), new("Pushups", "تمرين الضغط"), new("Isometric_Chest_Squeezes", "ضغط الكفين الثابت للصدر", Kind.Hold)],
        [new("Plank", "بلانك", Kind.Hold), new("Side_Bridge", "بلانك جانبي", Kind.Hold), new("Dead_Bug", "تمرين الحشرة الميتة")],
        [new("Butt_Lift_Bridge", "جسر الأرداف"), new("Single_Leg_Glute_Bridge", "جسر الأرداف برجل واحدة"), new("Glute_Kickback", "رفس الرجل للخلف")],
        [new("Jumping_Jacks", "قفز الجاك", Kind.Cardio), new("Shadow_Boxing", "ملاكمة الظل", Kind.Cardio), new("Trail_Running_Walking", "مشي", Kind.Cardio)],
        [new("Crunches", "طحن البطن"), new("Reverse_Crunch", "طحن البطن العكسي"), new("Standing_Hip_Circles", "دوائر الورك وقوفًا")],
        [new("Superman", "تمرين سوبرمان", Kind.Hold), new("Inchworm", "مشي الدودة"), new("Cat_Stretch", "إطالة القطة", Kind.Hold)],
        [new("Body_Tricep_Press", "ضغط الترايسبس بوزن الجسم"), new("Standing_Towel_Triceps_Extension", "ترايسبس بالمنشفة وقوفًا"), new("Arm_Circles", "دوائر الذراعين")]
    ];
    // Gym plans use only machines, cables and dumbbells: no gym option is also a home option.
    private static readonly Option[][] Gym =
    [
        [new("Leg_Press", "ضغط الأرجل على الجهاز"), new("Dumbbell_Squat", "سكوات بالدمبل"), new("Thigh_Abductor", "فتح الأرجل على الجهاز")],
        [new("Dumbbell_Bench_Press", "بنش برس بالدمبل"), new("Machine_Bench_Press", "ضغط الصدر على الجهاز"), new("Butterfly", "تفتيح الصدر على الجهاز")],
        [new("Seated_Cable_Rows", "سحب أرضي بالكيبل"), new("Wide-Grip_Lat_Pulldown", "سحب علوي واسع"), new("One-Arm_Dumbbell_Row", "سحب دمبل بذراع واحدة")],
        [new("Walking_Treadmill", "مشي على السير", Kind.Cardio), new("Bicycling_Stationary", "دراجة ثابتة", Kind.Cardio), new("Elliptical_Trainer", "جهاز الإليبتكال", Kind.Cardio)],
        [new("Machine_Shoulder_Military_Press", "ضغط الأكتاف على الجهاز"), new("Seated_Dumbbell_Press", "ضغط الأكتاف بالدمبل جلوسًا"), new("Reverse_Machine_Flyes", "تفتيح خلفي للكتف على الجهاز")],
        [new("Lying_Leg_Curls", "ثني الأرجل استلقاءً"), new("Seated_Leg_Curl", "ثني الأرجل جلوسًا"), new("One-Legged_Cable_Kickback", "رفس الرجل للخلف بالكيبل")],
        [new("Cable_Crunch", "طحن البطن بالكيبل"), new("Ab_Crunch_Machine", "طحن البطن على الجهاز"), new("Pallof_Press", "ضغط بالوف بالكيبل")],
        [new("Dumbbell_Bicep_Curl", "بايسبس بالدمبل"), new("Hammer_Curls", "هامر كيرل"), new("Triceps_Pushdown", "ترايسبس بالكيبل")]
    ];

    // Fixed wording: generated technique cues were sometimes wrong. English uses the dataset text.
    private static readonly Dictionary<string, string> ArabicSteps = new()
    {
        ["Bodyweight_Squat"] = "قف والقدمان بعرض الكتفين، انزل كأنك تجلس على كرسي وظهرك مستقيم، ثم ادفع بالكعبين للوقوف.",
        ["Step-up_with_Knee_Raise"] = "اصعد درجة ثابتة بقدم واحدة وارفع الركبة الأخرى للأمام، ثم انزل ببطء وبدّل.",
        ["Side_Leg_Raises"] = "قف مستندًا إلى كرسي أو حائط، وارفع رجلك إلى الجانب بمدى مريح دون إمالة الجذع، ثم أنزلها ببطء.",
        ["Incline_Push-Up"] = "ضع يديك على سطح ثابت مرتفع وجسمك مستقيم، قرّب صدرك من السطح ثم ادفع للرجوع.",
        ["Pushups"] = "اليدان أوسع قليلًا من الكتفين والجسم خط مستقيم، انزل بصدرك نحو الأرض ثم ادفع للأعلى.",
        ["Isometric_Chest_Squeezes"] = "اضغط كفيك أمام صدرك بقوة متوسطة وثابتة، مع الاستمرار بالتنفس.",
        ["Plank"] = "استند على الساعدين وأصابع القدمين، وشد البطن مع إبقاء الجسم مستقيمًا دون هبوط الورك.",
        ["Side_Bridge"] = "استلقِ على جانبك واستند على الساعد، وارفع الورك ليصبح الجسم مستقيمًا، ثم بدّل الجانب.",
        ["Dead_Bug"] = "استلقِ على ظهرك وذراعاك وركبتاك للأعلى، مدّ ذراعًا والرجل المعاكسة ببطء مع تثبيت أسفل الظهر، ثم بدّل.",
        ["Butt_Lift_Bridge"] = "استلقِ على ظهرك مع ثني الركبتين، ارفع الورك بشد الأرداف، توقف لحظة ثم انزل ببطء.",
        ["Single_Leg_Glute_Bridge"] = "من وضع الجسر أبقِ قدمًا على الأرض ومدّ الأخرى، ارفع الورك ثم انزل ببطء، وبدّل الرجل.",
        ["Glute_Kickback"] = "على اليدين والركبتين، ارفع رجلًا للخلف مع ثني الركبة حتى توازي الظهر دون تقويسه، ثم بدّل.",
        ["Jumping_Jacks"] = "اقفز مع فتح الرجلين ورفع الذراعين فوق الرأس ثم ارجع، واهبط بخفة على مقدمة القدمين.",
        ["Shadow_Boxing"] = "وجّه لكمات خفيفة في الهواء مع حركة مستمرة للقدمين، وأبقِ البطن مشدودًا.",
        ["Trail_Running_Walking"] = "امشِ بسرعة تسمح لك بالكلام دون انقطاع نفس، مع ظهر مستقيم.",
        ["Crunches"] = "استلقِ مع ثني الركبتين، ارفع الكتفين قليلًا بشد البطن دون سحب الرقبة، ثم انزل ببطء.",
        ["Reverse_Crunch"] = "استلقِ على ظهرك وارفع الركبتين، اسحبهما نحو الصدر برفع الورك قليلًا، ثم ارجع ببطء.",
        ["Standing_Hip_Circles"] = "قف على رجل مستندًا إلى حائط، وارسم بركبة الرجل الأخرى دوائر بطيئة، ثم بدّل.",
        ["Superman"] = "استلقِ على بطنك وارفع الذراعين والرجلين قليلًا عن الأرض، وثبّت مع إبقاء الرقبة مرتاحة.",
        ["Inchworm"] = "انحنِ وضع يديك على الأرض، امشِ بهما للأمام حتى وضع الضغط، ثم قرّب القدمين بخطوات صغيرة.",
        ["Cat_Stretch"] = "على اليدين والركبتين، قوّس ظهرك للأعلى بلطف مع خفض الرأس، وثبّت مع التنفس.",
        ["Body_Tricep_Press"] = "ضع يديك على سطح ثابت بارتفاع الصدر، اثنِ المرفقين لتقريب رأسك منه، ثم افردهما للرجوع.",
        ["Standing_Towel_Triceps_Extension"] = "أمسك منشفة خلف رأسك بيد ومن أسفل ظهرك بالأخرى، افرد الذراع العليا ضد مقاومة خفيفة، ثم بدّل.",
        ["Arm_Circles"] = "مدّ ذراعيك إلى الجانبين وارسم دوائر صغيرة بطيئة، ثم اعكس الاتجاه.",
        ["Leg_Press"] = "ضع القدمين بعرض الكتفين على المنصة، انزل حتى زاوية مريحة للركبة، ثم ادفع دون قفل الركبتين.",
        ["Dumbbell_Squat"] = "أمسك دمبل بكل يد إلى جانبيك، انزل بالورك للخلف وظهرك مستقيم، ثم ادفع بالكعبين.",
        ["Dumbbell_Bench_Press"] = "استلقِ على المقعد، أنزل الدمبلين إلى جانبي الصدر ببطء، ثم ادفعهما للأعلى.",
        ["Machine_Bench_Press"] = "اضبط المقعد لتكون المقابض بمستوى الصدر، ادفع للأمام ثم ارجع ببطء.",
        ["Seated_Cable_Rows"] = "اجلس وظهرك مستقيم، اسحب المقبض نحو أسفل البطن مع ضم لوحي الكتف، ثم ارجع ببطء.",
        ["Wide-Grip_Lat_Pulldown"] = "أمسك البار بقبضة واسعة، اسحبه أمام وجهك إلى أعلى الصدر، ثم ارجع ببطء.",
        ["One-Arm_Dumbbell_Row"] = "اسند ركبة ويدًا على المقعد، اسحب الدمبل نحو الخصر وظهرك مستقيم، ثم بدّل.",
        ["Walking_Treadmill"] = "امشِ بسرعة تسمح لك بالكلام دون انقطاع نفس، وتجنب الاتكاء على المقابض.",
        ["Bicycling_Stationary"] = "اضبط المقعد لتبقى الركبة مثنية قليلًا أسفل الحركة، وحافظ على سرعة ثابتة مريحة.",
        ["Elliptical_Trainer"] = "حافظ على ظهر مستقيم وحركة ثابتة، بشدة تسمح لك بالكلام.",
        ["Machine_Shoulder_Military_Press"] = "اسند ظهرك إلى المقعد، ادفع المقابض للأعلى دون قفل المرفقين، ثم انزل ببطء.",
        ["Seated_Dumbbell_Press"] = "اجلس مع سند للظهر، ادفع الدمبلين من مستوى الكتف للأعلى، ثم انزل ببطء.",
        ["Thigh_Abductor"] = "اجلس وثبّت ظهرك على المسند، ادفع الوسائد للخارج بفتح الركبتين، ثم ارجع ببطء.",
        ["Butterfly"] = "اضبط المقعد لتكون يداك بمستوى الصدر، قرّب المقابض أمامك مع ثني خفيف للمرفقين، ثم ارجع ببطء.",
        ["Reverse_Machine_Flyes"] = "اجلس وصدرك على المسند، افتح ذراعيك للخلف بمستوى الكتف وبوزن خفيف، ثم ارجع ببطء.",
        ["One-Legged_Cable_Kickback"] = "ثبّت حزام الكيبل على الكاحل وتمسّك بالجهاز، ادفع رجلك للخلف دون تقويس الظهر، ثم ارجع ببطء وبدّل.",
        ["Ab_Crunch_Machine"] = "اضبط المقعد وثبّت قدميك، اثنِ الجذع للأمام بشد البطن دون سحب بالذراعين، ثم ارجع ببطء.",
        ["Pallof_Press"] = "قف جانبيًا للكيبل والمقبض عند صدرك، ادفعه للأمام وثبّت الجذع دون دوران، ثم ارجع ببطء وبدّل الجهة.",
        ["Lying_Leg_Curls"] = "استلقِ على بطنك على الجهاز، اثنِ الركبتين لسحب الوسادة نحو الأرداف، ثم ارجع ببطء.",
        ["Seated_Leg_Curl"] = "اجلس وثبّت ظهرك، اثنِ الركبتين لسحب الوسادة للأسفل، ثم ارجع ببطء.",
        ["Cable_Crunch"] = "اركع أمام الكيبل والحبل قرب رأسك، اثنِ الجذع بشد البطن دون سحب بالذراعين، ثم ارجع ببطء.",
        ["Dumbbell_Bicep_Curl"] = "ثبّت المرفقين بجانب الجسم، ارفع الدمبلين بثني الذراع، ثم انزل ببطء.",
        ["Hammer_Curls"] = "أمسك الدمبلين وراحتا اليدين متقابلتان، ارفعهما دون أرجحة الجسم، ثم انزل ببطء.",
        ["Triceps_Pushdown"] = "ثبّت المرفقين بجانب الجسم، ادفع البار للأسفل حتى فرد الذراعين، ثم ارجع ببطء."
    };

    /// <summary>The fixed Arabic steps of a plan exercise, so the chat does not contradict the client's plan.</summary>
    public static string? StepsOf(string? id) => id is null ? null : ArabicSteps.GetValueOrDefault(id);

    public static IEnumerable<Option> All => Home.Concat(Gym).SelectMany(x => x);

    // Names people write that differ from the dataset name.
    private static readonly Dictionary<string, string> Aliases = new()
    {
        ["glutebridge"] = "Butt_Lift_Bridge", ["pushup"] = "Pushups", ["crunch"] = "Crunches", ["sideplank"] = "Side_Bridge",
        ["seatedcablerow"] = "Seated_Cable_Rows", ["latpulldown"] = "Wide-Grip_Lat_Pulldown", ["shoulderpress"] = "Seated_Dumbbell_Press",
        ["treadmillwalking"] = "Walking_Treadmill", ["walking"] = "Trail_Running_Walking", ["stationarybike"] = "Bicycling_Stationary",
        ["machineshoulderpress"] = "Machine_Shoulder_Military_Press", ["machinechestfly"] = "Butterfly", ["hipabductormachine"] = "Thigh_Abductor", ["machinechestpress"] = "Machine_Bench_Press", ["standingsidelegraise"] = "Side_Leg_Raises"
    };
    private static readonly Dictionary<string, string> Names = All.SelectMany(x => new[] { (Key(x.Id), x.Id), (Key(x.Ar), x.Id) })
        .Concat(Aliases.Select(x => (x.Key, x.Value))).DistinctBy(x => x.Item1).ToDictionary(x => x.Item1, x => x.Item2);
    private static readonly HashSet<string> GymIds = Gym.SelectMany(x => x).Select(x => x.Id).ToHashSet();

    private static string Key(string name) => string.Concat(name.Normalize().ToLowerInvariant().Where(char.IsLetterOrDigit));

    /// <summary>The exercise a name stands for, in Arabic or English; null when it is not one of the plan exercises.</summary>
    public static string? IdOf(string name) => Names.GetValueOrDefault(Key(name));

    // Dataset names that read badly as a title.
    private static readonly Dictionary<string, string> Titles = new()
    {
        ["Butt_Lift_Bridge"] = "Glute Bridge", ["Trail_Running_Walking"] = "Walking", ["Walking_Treadmill"] = "Treadmill Walking",
        ["Bicycling_Stationary"] = "Stationary Bike", ["Machine_Shoulder_Military_Press"] = "Machine Shoulder Press", ["Side_Bridge"] = "Side Plank",
        ["Butterfly"] = "Machine Chest Fly", ["Machine_Bench_Press"] = "Machine Chest Press", ["Thigh_Abductor"] = "Hip Abductor Machine"
    };

    /// <summary>The English title of an Arabic plan exercise; null when the name is already English or not a plan exercise.</summary>
    public static string? EnglishName(string name) => name.Any(c => c is >= '\u0600' and <= '\u06ff') && IdOf(name) is { } id
        ? Titles.GetValueOrDefault(id) ?? id.Replace('_', ' ') : null;

    /// <summary>"Gym" or "Home" for a plan exercise.</summary>
    public static string? Place(string name) => IdOf(name) is { } id ? GymIds.Contains(id) ? "Gym" : "Home" : null;

    public static IReadOnlyList<Option[]> Positions(ClientProfile profile) =>
        string.Equals(profile.TrainingLocation, "Gym", StringComparison.OrdinalIgnoreCase) ? Gym : Home;

    public static string Name(Option option, ClientKnowledge knowledge, bool arabic) => arabic ? option.Ar
        : knowledge.GetExercise(option.Id)?.Name ?? throw new InvalidOperationException($"Exercise reference {option.Id} is missing.");

    public static string Instructions(Option option, ClientKnowledge knowledge, bool arabic)
    {
        if (arabic) return ArabicSteps[option.Id];
        // The dataset record for this exercise has no text.
        if (option.Id == "Side_Bridge") return "Lie on your side, support yourself on your forearm and raise your hips until your body is straight. Hold, then switch sides.";
        var text = "";
        foreach (var step in knowledge.GetExercise(option.Id)?.Instructions ?? [])
        {
            if (text.Length > 0 && text.Length + step.Length + 1 > 600) break;
            text += (text.Length > 0 ? " " : "") + step.Trim();
        }
        return text.Length <= 1000 ? text : text[..text.LastIndexOf('.', 999)] + ".";
    }

    public static string Reps(Option option, string reps) => option.Kind switch
    {
        Kind.Hold => reps.EndsWith("sec") ? reps : "30 sec",
        Kind.Cardio => reps.EndsWith("min") ? reps : "10 min",
        _ => reps.EndsWith("sec") || reps.EndsWith("min") ? "10-12" : reps
    };
}
