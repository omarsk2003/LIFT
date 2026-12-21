using LIFT.Data;
using LIFT.Models;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class PlanWorkflowGate(LiftDbContext db, PlanWorkflowAccess access, TimeProvider? clock = null)
{
    public Task<string?> ValidateAsync(PlanRequest request, CancellationToken ct = default) => ValidateCoreAsync(request, true, ct);
    public Task<string?> ValidateDraftAsync(PlanRequest request, CancellationToken ct = default) => ValidateCoreAsync(request, false, ct);

    private async Task<string?> ValidateCoreAsync(PlanRequest request, bool requireApprovals, CancellationToken ct)
    {
        if (request.IsLegacy) return "Legacy records cannot be accepted as new requests.";
        var entitlement = await access.GetAsync(request.ClientId, ct);
        if (entitlement is null || entitlement.SubscriptionId != request.SubscriptionId || entitlement.PlanCode != request.PlanCode)
            return "Subscription or specialist assignment changed.";
        var expected = entitlement.Domains.Order().ToArray();
        var declared = new List<string>();
        if (request.RequiresWorkout) declared.Add("workout");
        if (request.RequiresNutrition) declared.Add("nutrition");
        if (!declared.Order().SequenceEqual(expected)) return "Request domains do not match the subscription.";
        var confirmation = await db.PlanProfileConfirmations.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == request.ProfileConfirmationId && x.ClientId == request.ClientId, ct);
        var profile = await db.ClientProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == request.ClientId, ct);
        if (confirmation is null || profile is null) return "Confirmed profile is missing.";
        var days = await db.ClientTrainingDays.AsNoTracking().Where(x => x.ClientId == request.ClientId)
            .Select(x => x.DayOfWeek).ToArrayAsync(ct);
        using var snapshot = JsonDocument.Parse(confirmation.SnapshotJson);
        if (snapshot.RootElement.TryGetProperty("GenerationInputs", out var extra) && extra.ValueKind == JsonValueKind.Object &&
            extra.Deserialize<PlanGenerationInputs>() is { } inputs &&
            !await PlanGenerationInputPolicy.IsCurrentAsync(db, inputs, profile, days, clock ?? TimeProvider.System, ct, requireSameDay: false))
            return "Confirmed calculation inputs changed.";
        var components = await db.PlanRequestComponents.AsNoTracking().Where(x => x.RequestId == request.Id).ToListAsync(ct);
        if (!components.Select(x => x.Domain).Order().SequenceEqual(expected)) return "Required domains are incomplete.";
        foreach (var component in components)
        {
            var currentContext = PlanWorkflowSnapshots.ProfileContext(profile, days, component.Domain);
            var confirmedContext = component.Domain == "workout" ? confirmation.WorkoutContextJson : confirmation.NutritionContextJson;
            if (currentContext != confirmedContext) return "Relevant profile data changed. Confirm an updated profile.";
            var plan = await db.PlanVersions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == component.PlanVersionId &&
                x.ClientId == request.ClientId && x.PlanType == component.Domain, ct);
            if (plan is null || (requireApprovals ? plan.Status != "approved" : plan.Status is not ("draft" or "pending_review" or "approved")))
                return "A domain is not in a valid state.";
            var currentContent = await PlanWorkflowSnapshots.ContentAsync(db, plan, ct);
            if (component.ValidatedAt is null || component.ContentJson != currentContent || component.ProfileContextJson != currentContext)
                return "Validated domain content is missing or stale.";
            if (!requireApprovals) continue;
            var approval = await db.PlanReviewDecisions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == component.ApprovalId, ct);
            if (!PlanWorkflowPolicy.IsCurrentApproval(component, approval,
                    currentContent, currentContext) || plan.ReviewedBy != approval!.SpecialistId)
                return "Content, validation, or approval is stale.";
            var reviewerRole = PlanWorkflowPolicy.Role(component.Domain);
            if (!await db.Users.AnyAsync(x => x.Id == approval!.SpecialistId && x.Role == reviewerRole, ct) ||
                !await db.SpecialistAssignments.AnyAsync(x => x.ClientId == request.ClientId && x.SpecialistId == approval!.SpecialistId &&
                    x.SpecialistRole == reviewerRole && x.AssignedAt <= approval.DecidedAt &&
                    (x.EndedAt == null || x.EndedAt >= approval.DecidedAt), ct))
                return "Approval has no matching specialist assignment history.";
            // Historical reviewer identity is retained, even if the current assignment changes.
            // Access.GetAsync has already ensured a currently active specialist for every domain.
        }
        return null;
    }
}
