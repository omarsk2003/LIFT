namespace LIFT.Services;

/// <summary>
/// The app's own animations, for the exercises whose movement is in neither picture collection. The poses were generated with AI
/// from a written description only, never from a Gym visual or RepDB picture, and checked against the written guides.
/// They need no licence, so unlike the Gym visual ones they are shown everywhere.
/// </summary>
public static class OwnExercisePictures
{
    public const string Address = "/Client/AIAssistant/exercises/";
    public static readonly IReadOnlySet<string> Ids = new HashSet<string>
    {
        "hip-thrust", "bird-dog", "superman", "glute-kickback", "walking", "cat-stretch", "arm-circles", "standing-hip-circles", "towel-triceps-extension"
    };

    public static string? UrlFor(string? id) => id is not null && Ids.Contains(id) ? Address + id + ".gif" : null;
}
