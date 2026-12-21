using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed record PlanWorkflowEntitlement(Guid SubscriptionId, string PlanCode, string[] Domains);

public sealed class PlanWorkflowAccess(LiftDbContext db, TimeProvider clock)
{
    public async Task<PlanWorkflowEntitlement?> GetAsync(Guid clientId, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var subscription = await (from s in db.Subscriptions.AsNoTracking()
            join p in db.SubscriptionPlans.AsNoTracking() on s.PlanId equals p.Id
            join u in db.Users.AsNoTracking() on s.ClientId equals u.Id
            where s.ClientId == clientId && s.Status == "active" && (s.EndsAt == null || s.EndsAt > now) &&
                u.Role == "client" && u.Status == "active"
            orderby s.StartsAt descending, s.Id descending
            select new { s.Id, p.Code }).FirstOrDefaultAsync(ct);
        if (subscription is null || PlanWorkflowPolicy.Domains(subscription.Code).Length == 0) return null;
        foreach (var domain in PlanWorkflowPolicy.Domains(subscription.Code))
            if (!await AssignedAsync(clientId, subscription.Id, domain, null, ct)) return null;
        return new(subscription.Id, subscription.Code, PlanWorkflowPolicy.Domains(subscription.Code));
    }

    public Task<bool> AssignedAsync(Guid clientId, Guid subscriptionId, string domain, Guid? specialistId,
        CancellationToken ct = default)
    {
        var role = PlanWorkflowPolicy.Role(domain);
        return (from a in db.SpecialistAssignments.AsNoTracking()
            join u in db.Users.AsNoTracking() on a.SpecialistId equals u.Id
            where a.ClientId == clientId && a.SubscriptionId == subscriptionId && a.SpecialistRole == role &&
                a.Status == "active" && u.Role == role && u.Status == "active" &&
                (specialistId == null || a.SpecialistId == specialistId)
            select a.Id).AnyAsync(ct);
    }
}
