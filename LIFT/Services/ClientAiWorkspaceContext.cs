using System.Text.Json;
using LIFT.Data;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public static class ClientAiWorkspaceContext
{
    public static async Task<string> ReadAsync(LiftDbContext db, Guid clientId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var meetings = await db.Meetings.AsNoTracking().Where(x => x.ClientId == clientId && x.StartsAt >= now)
            .OrderBy(x => x.StartsAt).Take(8)
            .Select(x => new { x.Topic, x.StartsAt, x.DurationMinutes, x.Status }).ToListAsync(ct);
        var meetingCount = await db.Meetings.CountAsync(x => x.ClientId == clientId && x.StartsAt >= now, ct);
        var subscriptions = await (from s in db.Subscriptions.AsNoTracking()
            join p in db.SubscriptionPlans on s.PlanId equals p.Id
            where s.ClientId == clientId
            orderby s.StartsAt descending
            select new { Plan = p.Name, s.Status, s.StartsAt, s.EndsAt }).Take(2).ToListAsync(ct);
        var notifications = await db.Notifications.AsNoTracking().Where(x => x.UserId == clientId)
            .OrderByDescending(x => x.CreatedAt).Take(4)
            .Select(x => new { x.Title, x.CreatedAt, Unread = x.ReadAt == null }).ToListAsync(ct);
        var specialists = await (from a in db.SpecialistAssignments.AsNoTracking()
            join u in db.Users on a.SpecialistId equals u.Id
            where a.ClientId == clientId && a.Status == "active"
            select new { Name = u.FullName, Role = a.SpecialistRole, a.AssignedAt }).ToListAsync(ct);
        var progress = await db.Measurements.AsNoTracking().Where(x => x.ClientId == clientId)
            .OrderByDescending(x => x.RecordedAt).Take(6)
            .Select(x => new { x.RecordedAt, x.WeightKg, x.BodyFatPercent, x.MusclePercent }).ToListAsync(ct);
        var activities = await db.ActivityLogs.AsNoTracking().Where(x => x.ClientId == clientId)
            .OrderByDescending(x => x.CompletedAt).Take(8)
            .Select(x => new { x.ActivityDate, x.ActivityType, x.Label }).ToListAsync(ct);
        var payments = await (from p in db.Payments.AsNoTracking()
            join s in db.Subscriptions on p.SubscriptionId equals s.Id
            where s.ClientId == clientId orderby p.CreatedAt descending
            select new { p.Amount, p.Currency, p.Status, p.CreatedAt }).Take(4).ToListAsync(ct);
        var changes = await db.SpecialistChangeRequests.AsNoTracking().Where(x => x.ClientId == clientId)
            .OrderByDescending(x => x.RequestedAt).Take(3)
            .Select(x => new { x.Status, x.RequestedAt, x.AdminNote }).ToListAsync(ct);
        var messages = await (from m in db.Messages.AsNoTracking()
            join participant in db.ConversationParticipants on m.ConversationId equals participant.ConversationId
            join sender in db.Users on m.SenderId equals sender.Id
            where participant.UserId == clientId
            orderby m.SentAt descending
            select new { Sender = sender.FullName, IsMine = m.SenderId == clientId,
                Body = m.Body.Length > 250 ? m.Body.Substring(0, 250) : m.Body,
                m.SentAt, Unread = m.SenderId != clientId && (participant.LastReadAt == null || m.SentAt > participant.LastReadAt) }).Take(6).ToListAsync(ct);
        var plans = await (await CurrentPlanReader.QueryAsync(db, clientId, ct)).Where(x => x.ClientId == clientId && x.Status == "approved" && x.PublishedAt != null)
            .OrderByDescending(x => x.PublishedAt).Take(4)
            .Select(x => new { x.PlanType, x.Title, x.PublishedAt, x.VersionNumber }).ToListAsync(ct);
        return JsonSerializer.Serialize(new { CurrentTimeUtc = now, UpcomingMeetingCount = meetingCount,
            AssignedSpecialists = specialists, RecentMeasurements = progress, RecentActivities = activities, RecentPayments = payments, SpecialistChangeRequests = changes, RecentMessages = messages, PublishedPlans = plans, SamplesAreLimited = true, UpcomingMeetings = meetings, MeetingLimit = 8, Subscriptions = subscriptions, RecentNotifications = notifications,
            Guidance = "Measurements are historical: say latest recorded weight with its date, never current weight. MusclePercent is a percentage, not muscle mass. Meeting timestamps include UTC offsets. Show the offset explicitly. Status matters: pending is not confirmed. No future records means no upcoming meetings recorded, not no past meetings. All lists are recent limited samples, not complete histories. Missing or truncated data must not be treated as proof of absence. For records absent here, direct the client to the relevant page; never invent details. Client pages: Dashboard, Profile, Subscription, Workout, Nutrition, Progress, Messages, Meetings, Notifications, Support. Explain these features and help the client navigate. You cannot submit actions on their behalf." });
    }
}


