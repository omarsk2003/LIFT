using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class CurrentPlanReader(LiftDbContext db)
{
    public async Task<string?> GetPeriodAsync(Guid clientId, Guid activePlanVersionId, CancellationToken ct = default)
    {
        if (await db.Database.SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID('dbo.PlanActivations','U') IS NULL THEN 0 ELSE 1 END AS [Value]").SingleAsync(ct) == 0)
            return null;
        // A replacement request can reuse an existing domain verbatim. Its original generation period is retained.
        return await (from component in db.PlanRequestComponents.AsNoTracking()
                      join request in db.PlanRequests.AsNoTracking() on component.RequestId equals request.Id
                      where component.ClientId == clientId && component.PlanVersionId == activePlanVersionId && !request.IsLegacy
                      orderby request.CreatedAt
                      select request.Period).FirstOrDefaultAsync(ct);
    }
    public static async Task<IQueryable<PlanVersion>> QueryAsync(LiftDbContext db, Guid clientId, CancellationToken ct = default)
    {
        var ids = (await new CurrentPlanReader(db).GetAsync(clientId, ct)).Select(x => x.Id).ToArray();
        return db.PlanVersions.AsNoTracking().Where(x => ids.Contains(x.Id));
    }
    public async Task<IReadOnlyList<PlanVersion>> GetAsync(Guid clientId, CancellationToken ct = default)
    {
        if (await db.Database.SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID('dbo.PlanActivations','U') IS NULL THEN 0 ELSE 1 END AS [Value]").SingleAsync(ct) == 0)
            return (await db.PlanVersions.AsNoTracking().Where(x => x.ClientId == clientId && x.Status == "approved" && x.PublishedAt != null)
                .OrderByDescending(x => x.VersionNumber).ToListAsync(ct)).GroupBy(x => x.PlanType).Select(x => x.First()).ToArray();
        var activation = await db.PlanActivations.AsNoTracking().SingleOrDefaultAsync(x => x.ClientId == clientId && x.ActiveTo == null, ct);
        if (activation is null)
        {
            // Never resurrect historic plans after the new workflow has had an activation.
            if (await db.PlanActivations.AnyAsync(x => x.ClientId == clientId, ct)) return [];
            var legacy = await db.PlanVersions.AsNoTracking().Where(x => x.ClientId == clientId &&
                (x.PlanType == "workout" || x.PlanType == "nutrition") &&
                x.Status == "approved" && x.PublishedAt != null && !db.PlanRequestComponents.Any(c =>
                    c.PlanVersionId == x.Id && db.PlanRequests.Any(r => r.Id == c.RequestId && !r.IsLegacy)))
                .OrderByDescending(x => x.VersionNumber).ThenByDescending(x => x.PublishedAt).ToListAsync(ct);
            return legacy.GroupBy(x => x.PlanType).Select(x => x.First()).ToArray();
        }
        var request = await db.PlanRequests.AsNoTracking().SingleAsync(x => x.Id == activation.RequestId && x.ClientId == clientId, ct);
        if (request.Status is not (PlanRequestStatus.Active or PlanRequestStatus.NeedsReview)) return [];
        var components = await db.PlanRequestComponents.AsNoTracking().Where(x => x.RequestId == request.Id).ToListAsync(ct);
        var profile = await db.ClientProfiles.AsNoTracking().SingleAsync(x => x.UserId == clientId, ct);
        var days = await db.ClientTrainingDays.AsNoTracking().Where(x => x.ClientId == clientId).Select(x => x.DayOfWeek).ToArrayAsync(ct);
        var result = new List<PlanVersion>();
        foreach (var component in components)
        {
            var plan = await db.PlanVersions.AsNoTracking().SingleAsync(x => x.Id == component.PlanVersionId && x.ClientId == clientId, ct);
            if (plan.Status != "approved") continue;
            if (activation.IsLegacy)
            {
                var hasItems = component.Domain == "workout"
                    ? await db.WorkoutPlanItems.AnyAsync(x => x.PlanVersionId == plan.Id, ct)
                    : await db.NutritionPlanMeals.AnyAsync(x => x.PlanVersionId == plan.Id, ct);
                if (plan.PublishedAt is not null && plan.ReviewedBy is not null && plan.ApprovedAt is not null && hasItems &&
                    component.ContentJson == await PlanWorkflowSnapshots.ContentAsync(db, plan, ct) &&
                    (plan.ProfileRevision is null || plan.ProfileRevision == profile.ProfileRevision)) result.Add(plan);
                continue;
            }
            var approval = await db.PlanReviewDecisions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == component.ApprovalId, ct);
            if (PlanWorkflowPolicy.IsCurrentApproval(component, approval, await PlanWorkflowSnapshots.ContentAsync(db, plan, ct),
                    PlanWorkflowSnapshots.ProfileContext(profile, days, component.Domain))) result.Add(plan);
        }
        return result;
    }
}
