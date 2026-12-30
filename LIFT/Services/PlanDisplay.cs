using System.Text.RegularExpressions;
using LIFT.Models;

namespace LIFT.Services;

public sealed record PlanDay(string Name, DateOnly? Date, bool IsToday, bool Passed);

/// <summary>
/// How plan days and exercises are written on screen: weekday names and English exercise names. Meals and instructions stay as written.
/// The stored plan keeps the text the specialist approved; anything not in the plan catalogs is shown unchanged.
/// </summary>
public static class PlanDisplay
{
    private static readonly string[] Weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

    /// <summary>Plan day 1 is Monday, as in the client's training days. A one-day plan has no weekday.</summary>
    public static string Day(int day, bool oneDayPlan) => !oneDayPlan && day is >= 1 and <= 7 ? Weekdays[day - 1] : "Day " + day;
    public static string Day(string? day, bool oneDayPlan) => int.TryParse(day, out var number) ? Day(number, oneDayPlan) : "—";
    /// <summary>Weekday number of a date in the plan's own numbering: Monday is 1.</summary>
    public static int Number(DateOnly date) => ((int)date.DayOfWeek + 6) % 7 + 1;

    /// <summary>Places a weekly plan day after today: today is 0 and yesterday's weekday is 6. Days without a weekday keep the plan's order.</summary>
    public static int FromToday(int? day, bool oneDayPlan, DateOnly today) => !oneDayPlan && day is >= 1 and <= 7 ? (day.Value - Number(today) + 7) % 7 : 0;
    public static int FromToday(string? day, bool oneDayPlan, DateOnly today) => FromToday(int.TryParse(day, out var number) ? number : null, oneDayPlan, today);

    /// <summary>The plan day with its date. A weekday that already went by in a running plan keeps the date it had in that plan.</summary>
    public static PlanDay Dated(int? day, bool oneDayPlan, DateOnly today, PlanTerm? term)
    {
        if (day is null) return new("—", null, false, false);
        if (oneDayPlan || day is < 1 or > 7) return new(Day(day.Value, oneDayPlan), null, false, false);
        var date = today.AddDays(FromToday(day, false, today));
        var passed = term is not null && !term.Ended(today) && date > term.LastDay;
        return new(Day(day.Value, false), passed ? date.AddDays(-7) : date, date == today, passed);
    }
    public static PlanDay Dated(string? day, bool oneDayPlan, DateOnly today, PlanTerm? term) => Dated(int.TryParse(day, out var number) ? number : null, oneDayPlan, today, term);

    public static bool OneDay(IEnumerable<int> days) => days.Distinct().ToArray() is [1];
    public static bool OneDay(IEnumerable<string?> days) => days.Distinct().ToArray() is ["1"];

    // Exercises clients log in their own words.
    private static readonly Dictionary<string, string> Common = new()
    {
        ["سكوات"] = "Squat", ["ضغط"] = "Pushups", ["بنش برس"] = "Bench Press", ["سحب دامبل"] = "Dumbbell Row", ["سحب دمبل"] = "Dumbbell Row",
        ["ركض"] = "Running", ["جري"] = "Running", ["عقلة"] = "Pull-ups", ["ديدليفت"] = "Deadlift", ["لانجز"] = "Lunges", ["دراجة"] = "Cycling", ["سباحة"] = "Swimming"
    };

    /// <summary>The English exercise name, with the time of a timed exercise: "بلانك (30 ثانية)" is "Plank (30 sec)".</summary>
    public static string Exercise(string name)
    {
        var parts = Regex.Match(name.Trim(), @"^(.+?)(?: \((\d+) (ثانية|دقيقة)\))?$", RegexOptions.Singleline);
        var plain = parts.Groups[1].Value;
        if ((PlanExerciseCatalog.EnglishName(plain) ?? Common.GetValueOrDefault(plain)) is not { } english) return name;
        return parts.Groups[2].Success ? $"{english} ({parts.Groups[2].Value} {(parts.Groups[3].Value == "ثانية" ? "sec" : "min")})" : english;
    }

    /// <summary>The English form of a generated meal name, used only to match a video named in the other language.</summary>
    public static string Meal(string name)
    {
        var parts = Regex.Match(name.Trim(), @"^(?:(فطور|غداء|عشاء|سناك)\s*:\s*)?(.+)$", RegexOptions.Singleline);
        var foods = parts.Groups[2].Value.Split(" مع ").Select(x => PlanMealBuilder.EnglishName(x)).ToArray();
        if (foods.Any(x => x is null)) return name;
        var text = string.Join(" with ", foods);
        var slot = parts.Groups[1].Value switch { "فطور" => "Breakfast", "غداء" => "Lunch", "عشاء" => "Dinner", "سناك" => "Snack", _ => null };
        return slot is null ? text : slot + ": " + text;
    }

    public static PlanVideo? Titled(PlanVideo? video, string name) => video is null ? null : video with { Name = name };
}
