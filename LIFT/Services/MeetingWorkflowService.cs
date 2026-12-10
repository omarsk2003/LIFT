using System.Data;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class MeetingWorkflowService(LiftDbContext db, MeetingWorkflowSchema schema)
{
    public static bool CanJoin(LiftMeeting meeting, Guid userId, DateTimeOffset now) =>
        (meeting.ClientId == userId || meeting.SpecialistId == userId) && meeting.Status == "accepted" &&
        meeting.StartsAt.AddMinutes(meeting.DurationMinutes) > now;

    public static string RoomName(Guid meetingId) => $"lift-{meetingId:N}";

    public async Task<LiftMeeting?> GetJoinableAsync(Guid id, Guid userId)
    {
        var meeting = await db.Meetings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id &&
            (x.ClientId == userId || x.SpecialistId == userId));
        return meeting is not null && CanJoin(meeting, userId, DateTimeOffset.UtcNow) ? meeting : null;
    }

    public async Task<MeetingTimeRequest?> GetRequestAsync(Guid id, Guid userId)
    {
        await schema.EnsureAsync(db);
        return await db.MeetingTimeRequests.AsNoTracking().SingleOrDefaultAsync(x => x.MeetingId == id &&
            db.Meetings.Any(m => m.Id == id && (m.ClientId == userId || m.SpecialistId == userId)));
    }

    public async Task<string?> RequestAsync(Guid clientId, MeetingTimeRequestForm form)
    {
        if (form.ProposedStartsAt is null || form.ProposedStartsAt <= DateTimeOffset.UtcNow.AddMinutes(5))
            return "Choose a new time at least five minutes in the future.";
        if (string.IsNullOrWhiteSpace(form.Note) || form.Note.Length > 1000) return "Add a note of up to 1,000 characters.";
        await schema.EnsureAsync(db);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var meeting = await db.Meetings.SingleOrDefaultAsync(x => x.Id == form.MeetingId && x.ClientId == clientId);
        if (meeting is null || meeting.Status is not ("pending" or "accepted") || meeting.StartsAt <= DateTimeOffset.UtcNow)
            return "This meeting cannot be rescheduled.";
        if (form.ProposedStartsAt == meeting.StartsAt) return "Choose a time different from the current meeting time.";
        var request = await db.MeetingTimeRequests.SingleOrDefaultAsync(x => x.MeetingId == meeting.Id);
        if (request?.Status == "pending") return "Your time change request is already waiting for a response.";
        request ??= new MeetingTimeRequest { MeetingId = meeting.Id };
        if (db.Entry(request).State == EntityState.Detached) db.MeetingTimeRequests.Add(request);
        request.ProposedStartsAt = form.ProposedStartsAt.Value;
        request.Note = form.Note.Trim();
        request.Status = "pending";
        var role = await db.Users.Where(x => x.Id == meeting.SpecialistId).Select(x => x.Role).SingleAsync();
        Notify(meeting.SpecialistId, "Meeting time change requested", $"A client requested a new time for {meeting.Topic}. Review their note in Meetings.",
            role == "coach" ? "/Coach/Meetings" : "/Nutritionist/Meetings");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return null;
    }

    public async Task<string?> DecideAsync(Guid specialistId, Guid meetingId, bool approve)
    {
        await schema.EnsureAsync(db);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var meeting = await db.Meetings.SingleOrDefaultAsync(x => x.Id == meetingId && x.SpecialistId == specialistId);
        var request = await db.MeetingTimeRequests.SingleOrDefaultAsync(x => x.MeetingId == meetingId);
        if (meeting is null || request?.Status != "pending" || meeting.Status is not ("pending" or "accepted") || meeting.StartsAt <= DateTimeOffset.UtcNow)
            return "This request is no longer available.";
        if (approve)
        {
            if (request.ProposedStartsAt <= DateTimeOffset.UtcNow.AddMinutes(5)) return "The requested time has passed. Ask the client to submit a new request.";
            var end = request.ProposedStartsAt.AddMinutes(meeting.DurationMinutes);
            var conflicts = await db.Meetings.AsNoTracking().Where(x => x.Id != meeting.Id && x.Status == "accepted" &&
                (x.ClientId == meeting.ClientId || x.SpecialistId == specialistId) && x.StartsAt < end)
                .Select(x => new { x.StartsAt, x.DurationMinutes }).ToListAsync();
            if (conflicts.Any(x => x.StartsAt.AddMinutes(x.DurationMinutes) > request.ProposedStartsAt))
                return "The requested time overlaps an accepted meeting. Decline this request or choose another time with the client.";
            meeting.StartsAt = request.ProposedStartsAt;
            meeting.Status = "accepted";
        }
        request.Status = approve ? "approved" : "declined";
        Notify(meeting.ClientId, approve ? "Meeting time change approved" : "Meeting time change declined",
            approve ? "Your requested meeting time was approved. Check Meetings for the updated time." : "Your specialist declined the time change. The original meeting time is unchanged.", "/Client/Meetings");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return null;
    }

    private void Notify(Guid userId, string title, string body, string target) => db.Notifications.Add(new LiftNotification
    { Id = Guid.NewGuid(), UserId = userId, Type = "meeting", Title = title, Body = body, TargetUrl = target, CreatedAt = DateTimeOffset.UtcNow });
}
