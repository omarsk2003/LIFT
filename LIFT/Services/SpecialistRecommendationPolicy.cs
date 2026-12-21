using System.Text.RegularExpressions;

namespace LIFT.Services;

public sealed record SpecialistRecommendation(int Score, string? Reason);

public static class SpecialistRecommendationPolicy
{
    // Match the client's stated goal to the specialist's declared specialty.
    // A higher experience value alone never creates a recommendation.
    public static SpecialistRecommendation Evaluate(string? goal, string? specialty)
    {
        if (string.IsNullOrWhiteSpace(goal) || string.IsNullOrWhiteSpace(specialty)) return new(0, null);
        var normalized = goal.Trim().ToLowerInvariant();
        string[] terms = normalized switch
        {
            "lose weight" => ["weight loss", "fat loss", "weight management", "تخفيف الوزن", "خسارة الوزن", "نزول الوزن", "تنحيف"],
            "build muscle" => ["muscle", "hypertrophy", "bodybuilding", "sports nutrition", "بناء العضلات", "تضخيم"],
            "build strength" => ["strength", "powerlifting", "resistance training", "sports nutrition", "قوة", "القوة", "تمارين المقاومة"],
            "improve fitness" => ["fitness", "conditioning", "endurance", "sports nutrition", "لياقة", "اللياقة", "التحمل"],
            "maintain health" => ["healthy eating", "balanced nutrition", "wellness", "general fitness", "التغذية المتوازنة", "نمط حياة صحي"],
            "other" => [],
            _ => Regex.Matches(normalized, @"[\p{L}]{4,}").Select(x => x.Value)
                .Where(x => !new[] { "want", "with", "goal", "improve", "build", "other" }.Contains(x)).Distinct().ToArray()
        };
        var matches = terms.Where(term => Regex.IsMatch(specialty,
            @"(?<![\p{L}\p{N}])" + Regex.Escape(term) + @"(?![\p{L}\p{N}])", RegexOptions.IgnoreCase)).ToArray();
        return matches.Length == 0 ? new(0, null) :
            new(matches.Length, $"Because your goal is “{goal.Trim()}”, this specialist's focus on “{specialty.Trim()}” aligns with what you want to work on.");
    }
}
