namespace LIFT.Models;

public static class PlanVideoCatalog
{
    public static string? Find(string name) => name.Trim().ToLowerInvariant() switch
    {
        "goblet squat" => "rkGCDFN3rho",
        "dumbbell bench press" => "JjyvW9IpBXw",
        "seated cable row" => "vwHG9Jfu4sw",
        "romanian deadlift" => "-ZB0hHAwe0Q",
        "lat pulldown" => "Z_3xHwuO8Tk",
        "split squat" => "JyMiO1iQzEY",
        "shoulder press" => "SacxWpWIpIY",
        "incline walk" => "vdsaHSr1H_E",
        "overnight oats" => "qOH88GrttNE",
        "chicken rice bowl" => "zURCV71ckRo",
        "greek yogurt snack" => "ApNbVQsK25M",
        "salmon and potatoes" => "1ooEYowKmG0",
        _ => LIFT.Services.PlanExerciseCatalog.IdOf(name) is { } id ? Gym.GetValueOrDefault(id) : null
    };

    // Every gym exercise a generated plan can contain, whatever the language of the plan.
    private static readonly Dictionary<string, string> Gym = new()
    {
        ["Leg_Press"] = "P-FZknD_DxM", ["Dumbbell_Squat"] = "DOJ6m8SdKYA", ["Thigh_Abductor"] = "5O_Y9l__iao",
        ["Dumbbell_Bench_Press"] = "JjyvW9IpBXw", ["Machine_Bench_Press"] = "q8BvWzOCpyg", ["Butterfly"] = "Dbly77Jgbo8",
        ["Seated_Cable_Rows"] = "vwHG9Jfu4sw", ["Wide-Grip_Lat_Pulldown"] = "Z_3xHwuO8Tk", ["One-Arm_Dumbbell_Row"] = "fURsHPHgssI",
        ["Walking_Treadmill"] = "8i3Vrd95o2k", ["Bicycling_Stationary"] = "rlOOqDgDU3U", ["Elliptical_Trainer"] = "M4j_vJlfZvs",
        ["Machine_Shoulder_Military_Press"] = "yUPzAHvgx40", ["Seated_Dumbbell_Press"] = "SacxWpWIpIY", ["Reverse_Machine_Flyes"] = "8iB5-YKcS3g",
        ["Lying_Leg_Curls"] = "lUH80pneL5w", ["Seated_Leg_Curl"] = "Z5pRnXaCjpM", ["One-Legged_Cable_Kickback"] = "bVrmtCI00Ys",
        ["Cable_Crunch"] = "0KEP6A1deBE", ["Ab_Crunch_Machine"] = "6ri-1I4dhT4", ["Pallof_Press"] = "84SDe0eYJ88",
        ["Dumbbell_Bicep_Curl"] = "oZ7P1EHPkQw", ["Hammer_Curls"] = "zC3nLlEvin4", ["Triceps_Pushdown"] = "4aIY0A12wQc"
    };
}

/// <summary>The demonstration shown beside a plan item: a YouTube id, or the address of a file the specialist uploaded.</summary>
public sealed record PlanVideo(string Name, string? YouTubeId, string? FileUrl)
{
    /// <summary>The assigned specialist's own video for this item comes first, then the built-in one.</summary>
    public static PlanVideo? For(string name, IEnumerable<PlanVideo> specialistVideos) =>
        specialistVideos.FirstOrDefault(x => Matches(x.Name, name)) ??
        (PlanVideoCatalog.Find(name) is { } id ? new(name, id, null) : null);

    // Meal names may start with the meal of the day ("Lunch: rice"); a specialist may leave that part out.
    public static bool Matches(string videoName, string itemName)
    {
        var video = videoName.Trim();
        var item = itemName.Trim();
        var colon = item.IndexOf(": ", StringComparison.Ordinal);
        // A coach may name the video in English while the client's plan is in Arabic.
        if (LIFT.Services.PlanExerciseCatalog.IdOf(video) is { } id && id == LIFT.Services.PlanExerciseCatalog.IdOf(item)) return true;
        // Meals can be named in either language as well.
        video = LIFT.Services.PlanDisplay.Meal(video); item = LIFT.Services.PlanDisplay.Meal(item);
        colon = item.IndexOf(": ", StringComparison.Ordinal);
        return video.Equals(item, StringComparison.OrdinalIgnoreCase) ||
            colon >= 0 && video.Equals(item[(colon + 2)..].Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public static PlanVideo From(string name, string? youTubeUrl, string? fileUrl)
    {
        var id = System.Text.RegularExpressions.Regex.Match(youTubeUrl ?? "",
            @"^https://(?:www\.|m\.)?(?:youtube(?:-nocookie)?\.com/(?:embed/|shorts/|watch\?(?:[^#]*&)?v=)|youtu\.be/)([\w-]{11})(?![\w-])");
        return id.Success ? new(name, id.Groups[1].Value, null) : new(name, null, youTubeUrl is null ? fileUrl : null);
    }
}
