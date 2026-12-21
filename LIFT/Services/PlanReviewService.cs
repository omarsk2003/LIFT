using System.Data;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class PlanReviewService(LiftDbContext db)
{
    public async Task<bool> DecideAsync(Guid specialist, string domain, Guid planId, string decision, string reason, string version)
    {
        if (decision is not ("approve" or "reject" or "request_information" or "request_changes" or "resume_review") || reason.Length > 1000 ||
            decision != "approve" && string.IsNullOrWhiteSpace(reason)) return false;
        byte[] expected;
        try { expected = Convert.FromBase64String(version); } catch (FormatException) { return false; }
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var component = await (from c in db.PlanRequestComponents join r in db.PlanRequests on c.RequestId equals r.Id
                where c.PlanVersionId == planId && c.Domain == domain && !r.IsLegacy && (r.Status == "pending_review" || decision == "resume_review" && r.Status == "awaiting_information") select c).SingleOrDefaultAsync();
            if (component is null || expected.Length == 0 || !component.Version.SequenceEqual(expected)) return false;
            var request = await db.PlanRequests.SingleAsync(x => x.Id == component.RequestId);
            if (decision == "resume_review" && (request.Status != "awaiting_information" || reason.Length > 970)) return false;
            var access = new PlanWorkflowAccess(db, TimeProvider.System);
            var entitlement = await access.GetAsync(request.ClientId);
            if (entitlement is null || entitlement.SubscriptionId != request.SubscriptionId ||
                !await access.AssignedAsync(request.ClientId, entitlement.SubscriptionId, domain, specialist)) return false;
            var gate = new PlanWorkflowGate(db, access);
            if (await gate.ValidateDraftAsync(request) is not null) return false;
            var plan = await db.PlanVersions.SingleAsync(x => x.Id == planId && x.ClientId == request.ClientId && x.PlanType == domain);
            if (plan.Status != "pending_review" || component.ApprovalId is not null) return false;
            var now = DateTimeOffset.UtcNow;
            var review = new PlanReviewDecision { Id = Guid.NewGuid(), ClientId = request.ClientId, PlanVersionId = planId,
                Domain = domain, SpecialistId = specialist, Decision = decision == "resume_review" ? "request_information" : decision,
                Reason = decision == "resume_review" ? "Review resumed: " + reason.Trim() : reason.Trim(), ContentJson = component.ContentJson,
                ProfileContextJson = component.ProfileContextJson, DecidedAt = now };
            db.PlanReviewDecisions.Add(review);
            var before = request.Status;
            if (decision == "approve") { component.ApprovalId = review.Id; plan.Status = "approved"; plan.ReviewedBy = specialist; plan.ApprovedAt = now; }
            else request.Status = decision switch { "reject" => "rejected", "request_information" => "awaiting_information", "resume_review" => "pending_review", _ => "changes_required" };
            request.UpdatedAt = now;
            await db.SaveChangesAsync();
            if (decision == "approve" && await gate.ValidateAsync(request) is null) request.Status = PlanRequestStatus.Ready;
            db.PlanWorkflowEvents.Add(new PlanWorkflowEvent { Id = Guid.NewGuid(), RequestId = request.Id, ActorId = specialist,
                FromStatus = before, ToStatus = request.Status, OperationKey = "review:" + review.Id, OccurredAt = now });
            if (request.Status != before)
                db.Notifications.Add(new LiftNotification { Id = Guid.NewGuid(), UserId = request.ClientId, Type = "plan_review",
                    Title = request.Status == PlanRequestStatus.Ready ? "Your plan is approved and awaiting your acceptance" : "Your specialist reviewed your plan request",
                    Body = decision == "approve" ? "All required reviews are complete. Your current plan remains unchanged." : reason.Trim(),
                    TargetUrl = "/Client/AiAssistant#plan-request-" + request.Id, CreatedAt = now });
            await db.SaveChangesAsync(); await tx.CommitAsync(); return true;
        }
        catch (Exception error) when (PlanWorkflowConflict.IsConcurrency(error)) { db.ChangeTracker.Clear(); return false; }
    }

    // Called inside the manual editor's transaction after saving its new immutable version and items.
    public async Task<bool> AttachManualAsync(PlanVersion plan)
    {
        if (string.IsNullOrWhiteSpace(plan.Title)) return false;
        if (plan.PlanType == "nutrition" && (plan.Calories is null || plan.ProteinGrams is null || plan.CarbsGrams is null || plan.FatGrams is null ||
            !ClientAiNutritionPolicy.ValidTargets(new(plan.Calories.Value, plan.ProteinGrams.Value, plan.CarbsGrams.Value, plan.FatGrams.Value, "Specialist")) ||
            !await db.NutritionPlanMeals.AnyAsync(x => x.PlanVersionId == plan.Id))) return false;
        if (plan.PlanType == "workout" && !await db.WorkoutPlanItems.AnyAsync(x => x.PlanVersionId == plan.Id)) return false;
        var request = await db.PlanRequests.SingleOrDefaultAsync(x => x.ClientId == plan.ClientId && !x.IsLegacy &&
            (x.Status == "pending_review" || x.Status == "changes_required"));
        if (request is null) return false;
        var component = await db.PlanRequestComponents.SingleOrDefaultAsync(x => x.RequestId == request.Id && x.Domain == plan.PlanType);
        if (component is null) return false;
        var access = new PlanWorkflowAccess(db, TimeProvider.System);
        if (request.SubscriptionId is null || !await access.AssignedAsync(plan.ClientId, request.SubscriptionId.Value, plan.PlanType, plan.CreatedBy)) return false;
        var before = request.Status;
        component.PlanVersionId = plan.Id; component.ApprovalId = null;
        component.ContentJson = await PlanWorkflowSnapshots.ContentAsync(db, plan, default);
        component.ValidatedAt = DateTimeOffset.UtcNow;
        request.Status = "pending_review"; request.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
        if (await new PlanWorkflowGate(db, access).ValidateDraftAsync(request) is not null) return false;
        db.PlanWorkflowEvents.Add(new PlanWorkflowEvent { Id = Guid.NewGuid(), RequestId = request.Id, ActorId = plan.CreatedBy,
            FromStatus = before, ToStatus = request.Status, OperationKey = "manual:" + plan.Id, OccurredAt = DateTimeOffset.UtcNow });
        return true;
    }

    public static async Task<Dictionary<Guid, string>> VersionsAsync(LiftDbContext db, Guid clientId)
    {
        if (await db.Database.SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID('dbo.PlanRequestComponents','U') IS NULL THEN 0 ELSE 1 END AS [Value]").SingleAsync() == 0) return [];
        var components = await (from c in db.PlanRequestComponents.AsNoTracking() join r in db.PlanRequests on c.RequestId equals r.Id
            where r.ClientId == clientId && !r.IsLegacy && (r.Status == "pending_review" || r.Status == "awaiting_information") select c).ToListAsync();
        return components.ToDictionary(x => x.PlanVersionId, x => Convert.ToBase64String(x.Version));
    }
}
