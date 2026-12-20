using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using LIFT.Models;

namespace LIFT.Services;

public static class ClientAiDraftPdf
{
    public static PlanPdfContent? Create(ClientAiWorkflowState state, string source, int profileRevision,
        DateOnly today, DateTimeOffset now, bool arabic = false)
    {
        // A chat claim of being validated is never enough. Require the exact
        // server preview, live draft state, matching profile/day and valid data.
        if (state.Intent != "plan" || state.PlanType != "nutrition" || state.DraftId is null ||
            state.Period is not ("daily" or "weekly") || state.Preview != source || state.ProfileRevision != profileRevision ||
            state.Day != today || now - state.UpdatedAt > TimeSpan.FromHours(1) || state.UpdatedAt > now.AddMinutes(1) ||
            state.Targets is null || !ClientAiNutritionPolicy.ValidTargets(state.Targets) ||
            !ClientAiNutritionPolicy.ValidMeals(state.Meals, state.Period == "weekly" ? 7 : 1, state.Targets)) return null;
        static string Value(decimal number) => Math.Round(number, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture);
        var body = new StringBuilder(arabic
            ? "هذه مسودة أنشأها الذكاء الاصطناعي. القيم الغذائية تقديرية وتحتاج مراجعة المختص؛ لم تُعتمد أو تُنشر.\n"
            : "AI-generated draft. Nutrition values are estimates requiring specialist review; this plan is not approved or published.\n");
        foreach (var day in state.Meals.GroupBy(x => x.Day).OrderBy(x => x.Key))
        {
            body.AppendLine($"# Day {day.Key}");
            var mealNumber = 0;
            foreach (var meal in day)
            {
                // Explicit canonical meal headings also support model-provided
                // names outside Breakfast/Lunch/Dinner and either language.
                mealNumber++;
                var name = Regex.IsMatch(meal.Name, @"^meal\s*\d+$", RegexOptions.IgnoreCase) ? meal.Name : $"Meal {mealNumber} - {meal.Name}";
                body.AppendLine($"## {name}");
                body.AppendLine(meal.Description);
                var protein = Math.Round(meal.Protein, 2, MidpointRounding.AwayFromZero);
                var carbs = Math.Round(meal.Carbs, 2, MidpointRounding.AwayFromZero);
                var fat = Math.Round(meal.Fat, 2, MidpointRounding.AwayFromZero);
                var calories = Math.Round(4 * protein + 4 * carbs + 9 * fat);
                body.AppendLine($"{Value(calories)} kcal | P {Value(protein)}g · C {Value(carbs)}g · F {Value(fat)}g");
            }
        }
        return new(arabic ? "مسودة خطتك الغذائية بالذكاء الاصطناعي" : "Your AI-generated meal plan draft",
            arabic ? "تقديرات بالذكاء الاصطناعي - بانتظار مراجعة المختص" : "AI estimates - pending specialist review",
            body.ToString(), now, NutritionValuesEstimated: true);
    }
}
