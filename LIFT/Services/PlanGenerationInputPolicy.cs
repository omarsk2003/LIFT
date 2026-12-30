using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public static class PlanGenerationInputPolicy
{
    public static bool HasHealthText(string? value) => !string.IsNullOrWhiteSpace(value) &&
        value.Trim().TrimEnd('.', '!', '،', ' ').ToLowerInvariant() is not
            ("none" or "no" or "n/a" or "لا" or "لا يوجد" or "لا توجد" or "لايوجد" or "لايوجد شيء" or "ما في");
    public static DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(),
        TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman")).DateTime);

    public static async Task<bool> IsCurrentAsync(LiftDbContext db, PlanGenerationInputs input, ClientProfile profile,
        byte[] days, TimeProvider clock, CancellationToken ct, bool requireSameDay = true)
    {
        if ((requireSameDay && input.Day != Today(clock)) || input.Profile.UserId != profile.UserId) return false;
        foreach (var domain in PlanWorkflowPolicy.Domains(input.PlanCode))
            if (PlanWorkflowSnapshots.ProfileContext(input.Profile, input.TrainingDays, domain) !=
                PlanWorkflowSnapshots.ProfileContext(profile, days, domain)) return false;
        if (!PlanWorkflowPolicy.Domains(input.PlanCode).Contains("nutrition")) return true;
        if (input.Targets is null || !ClientAiNutritionPolicy.ValidTargets(input.Targets)) return false;
        if (input.NutritionTargetPlanId is { } targetId)
            return await db.PlanVersions.AnyAsync(x => x.Id == targetId && x.ClientId == profile.UserId &&
                x.PlanType == "nutrition" && x.Status == "approved" && x.PublishedAt != null &&
                x.Calories == input.Targets.Calories && x.ProteinGrams == input.Targets.Protein &&
                x.CarbsGrams == input.Targets.Carbs && x.FatGrams == input.Targets.Fat, ct);
        var measurement = await db.Measurements.AsNoTracking().Where(x => x.ClientId == profile.UserId && x.RecordedAt <= clock.GetUtcNow())
            .OrderByDescending(x => x.RecordedAt).ThenByDescending(x => x.Id).FirstOrDefaultAsync(ct);
        return measurement?.Id == input.MeasurementId && (measurement?.WeightKg ?? profile.StartingWeightKg) == input.Weight &&
            ClientAiNutritionPolicy.Estimate(profile, input.Weight, input.Sex, input.AdultHealthy, input.Day) == input.Targets;
    }
}
