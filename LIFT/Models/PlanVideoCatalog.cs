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
        _ => null
    };
}