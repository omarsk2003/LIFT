using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public static class AiPlanReviewNotification
{
    // The caller saves these notifications in the same transaction as the draft.
    public static async Task AddAsync(LiftDbContext db, PlanVersion draft, DateTimeOffset now, CancellationToken ct, Guid? subscriptionId = null)
    {
        var workout = draft.PlanType == "workout";
        var role = workout ? "coach" : "nutritionist";
        var code = workout ? "ai_coach" : "ai_nutritionist";
        var recipients = await (from assignment in db.SpecialistAssignments
            join subscription in db.Subscriptions on assignment.SubscriptionId equals subscription.Id
            join plan in db.SubscriptionPlans on subscription.PlanId equals plan.Id
            join user in db.Users on assignment.SpecialistId equals user.Id
            where assignment.ClientId == draft.ClientId && assignment.SpecialistRole == role &&
                assignment.Status == "active" && subscription.Status == "active" &&
                (subscription.EndsAt == null || subscription.EndsAt > now) &&
                (plan.Code == code || plan.Code == "premium") && user.Status == "active" && user.Role == role &&
                (subscriptionId == null || subscription.Id == subscriptionId)
            select assignment.SpecialistId).Distinct().ToListAsync(ct);
        var clientName = await db.Users.Where(x => x.Id == draft.ClientId).Select(x => x.FullName).SingleAsync(ct);
        foreach (var recipient in recipients)
            db.Notifications.Add(new LiftNotification
            {
                Id = Guid.NewGuid(), UserId = recipient, Type = "ai_plan_review",
                Title = workout ? "AI workout awaiting review" : "AI nutrition plan awaiting review",
                Body = $"{clientName} requested an AI {(workout ? "workout" : "nutrition")} draft. Review version {draft.VersionNumber}.",
                TargetUrl = $"/{(workout ? "Coach" : "Nutritionist")}/Client/{draft.ClientId}#ai-plan-{draft.Id}",
                CreatedAt = now
            });
    }
}
