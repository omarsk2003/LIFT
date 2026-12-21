using System.Data;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class ClientPlanAcceptance(LiftDbContext db, PlanWorkflowGate gate)
{
    public async Task<ClientPlanPreview?> PreviewAsync(Guid clientId, Guid id, CancellationToken ct)
    {
        if (await db.Database.SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID('dbo.PlanRequests','U') IS NULL THEN 0 ELSE 1 END AS [Value]").SingleAsync(ct) == 0) return null;
        var request = await db.PlanRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.ClientId == clientId && !x.IsLegacy, ct);
        if (request is null || request.Status != "ready_for_acceptance" || await gate.ValidateAsync(request, ct) is not null) return null;
        var components = await db.PlanRequestComponents.AsNoTracking().Where(x => x.RequestId == id).ToListAsync(ct);
        var ids = components.Select(x => x.PlanVersionId).ToArray(); var approvals = components.Select(x => x.ApprovalId).ToArray();
        return new() { Request = request, Plans = await db.PlanVersions.AsNoTracking().Where(x => ids.Contains(x.Id)).ToListAsync(ct),
            Exercises = await db.WorkoutPlanItems.AsNoTracking().Where(x => ids.Contains(x.PlanVersionId)).OrderBy(x => x.DayOfWeek).ThenBy(x => x.SortOrder).ToListAsync(ct),
            Meals = await db.NutritionPlanMeals.AsNoTracking().Where(x => ids.Contains(x.PlanVersionId)).OrderBy(x => x.SortOrder).ToListAsync(ct),
            Reviews = await db.PlanReviewDecisions.AsNoTracking().Where(x => approvals.Contains(x.Id)).ToListAsync(ct),
            ReviewerNames = await db.Users.AsNoTracking().Where(x => db.PlanReviewDecisions.Any(r => approvals.Contains(r.Id) && r.SpecialistId == x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.FullName, ct) };
    }

    public async Task<PlanWorkflowResult> ChangeAsync(Guid clientId, Guid id, byte[] version, string scope, string reason, CancellationToken ct)
    {
        if (scope is not ("workout" or "nutrition" or "all") || string.IsNullOrWhiteSpace(reason) || reason.Length > 1000) return new(false, "Choose a domain and provide a reason.");
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var request = await db.PlanRequests.SingleOrDefaultAsync(x => x.Id == id && x.ClientId == clientId && !x.IsLegacy, ct);
            if (request is null || request.Status is not ("ready_for_acceptance" or "active") || !request.Version.SequenceEqual(version) ||
                scope == "workout" && !request.RequiresWorkout || scope == "nutrition" && !request.RequiresNutrition) return new(false, "Request changed. Reload it.");
            if (await db.PlanChangeRequests.AnyAsync(x => x.RequestId == id && x.ReplacementRequestId == null, ct)) return new(false, "A change request is already open.");
            var now = DateTimeOffset.UtcNow; var before = request.Status;
            if (before == "ready_for_acceptance") request.Status = "changes_required";
            request.UpdatedAt = now;
            db.PlanChangeRequests.Add(new() { Id = Guid.NewGuid(), ClientId = clientId, RequestId = id, Scope = scope, Reason = reason.Trim(), RequestedAt = now });
            db.PlanWorkflowEvents.Add(new() { Id = Guid.NewGuid(), RequestId = id, ActorId = clientId, FromStatus = before,
                ToStatus = request.Status, OperationKey = "client-change:" + Guid.NewGuid(), OccurredAt = now });
            var roles = scope == "all" ? new[] { "coach", "nutritionist" } : new[] { PlanWorkflowPolicy.Role(scope) };
            var recipients = await db.SpecialistAssignments.Where(x => x.ClientId == clientId && x.SubscriptionId == request.SubscriptionId &&
                x.Status == "active" && roles.Contains(x.SpecialistRole)).Select(x => x.SpecialistId).Distinct().ToArrayAsync(ct);
            foreach (var recipient in recipients) db.Notifications.Add(new() { Id = Guid.NewGuid(), UserId = recipient, Type = "plan_change",
                Title = "Client requested a plan change", Body = reason.Trim(), TargetUrl = "/" + (scope == "nutrition" ? "Nutritionist" : "Coach") + "/Client/" + clientId, CreatedAt = now });
            foreach (var notice in db.ChangeTracker.Entries<LiftNotification>().Where(x => x.State == EntityState.Added && x.Entity.Type == "plan_change"))
                notice.Entity.TargetUrl = "/" + (await db.Users.Where(x => x.Id == notice.Entity.UserId).Select(x => x.Role).SingleAsync(ct) == "coach" ? "Coach" : "Nutritionist") + "/Client/" + clientId;
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new(true, RequestId: id);
        }
        catch (Exception error) when (PlanWorkflowConflict.IsConcurrency(error)) { db.ChangeTracker.Clear(); return new(false, "Request changed. Reload it."); }
    }
}
