using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

var count = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception(name);
    count++;
    Console.WriteLine("PASS " + name);
}
var now = DateTimeOffset.UtcNow;
var clientId = Guid.NewGuid();
var specialistId = Guid.NewGuid();
var meeting = new LiftMeeting { Id = Guid.NewGuid(), ClientId = clientId, SpecialistId = specialistId,
    StartsAt = now.AddHours(1), DurationMinutes = 30, Status = "accepted" };
Check(MeetingWorkflowService.CanJoin(meeting, clientId, now), "accepted client can join");
Check(MeetingWorkflowService.CanJoin(meeting, specialistId, now), "accepted specialist can join the same meeting");
Check(!MeetingWorkflowService.CanJoin(meeting, Guid.NewGuid(), now), "unrelated user cannot join");
foreach (var status in new[] { "pending", "declined", "cancelled" })
{
    meeting.Status = status;
    Check(!MeetingWorkflowService.CanJoin(meeting, clientId, now), status + " meeting cannot be joined");
}
meeting.Status = "accepted";
Check(!MeetingWorkflowService.CanJoin(meeting, clientId, now.AddHours(2)), "finished meeting cannot be joined");
Check(MeetingWorkflowService.RoomName(meeting.Id) == MeetingWorkflowService.RoomName(meeting.Id), "room is stable for both participants");
Check(MeetingWorkflowService.RoomName(meeting.Id) != MeetingWorkflowService.RoomName(Guid.NewGuid()), "different meetings have different rooms");

if (args.Contains("--database"))
{
    var root = Path.GetFullPath("LIFT");
    using var settings = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root, "appsettings.json")));
    var connection = settings.RootElement.GetProperty("ConnectionStrings").GetProperty("DefaultConnection").GetString();
    await using var db = new LiftDbContext(new DbContextOptionsBuilder<LiftDbContext>().UseSqlServer(connection).Options);
    var service = new MeetingWorkflowService(db, new MeetingWorkflowSchema(new TestEnvironment { ContentRootPath = root }));
    clientId = await db.ClientProfiles.Select(x => x.UserId).FirstAsync();
    specialistId = await db.SpecialistProfiles.Select(x => x.UserId).FirstAsync();
    var testId = Guid.NewGuid();
    var conflictId = Guid.NewGuid();
    var marker = "Meeting workflow check " + testId;
    var createdNotifications = new HashSet<Guid>();
    var original = now.AddYears(10);
    meeting = new LiftMeeting { Id = testId, ClientId = clientId, SpecialistId = specialistId, Topic = marker,
        StartsAt = original, DurationMinutes = 30, Status = "accepted", CreatedAt = now };
    try
    {
        db.Meetings.Add(meeting);
        await db.SaveChangesAsync();
        var form = new MeetingTimeRequestForm { MeetingId = testId, ProposedStartsAt = original.AddHours(2), Note = "Please move this session." };
        Check(await service.RequestAsync(Guid.NewGuid(), form) is not null, "unrelated client cannot request a time change");
        Check(await service.RequestAsync(clientId, new() { MeetingId = testId, ProposedStartsAt = now.AddDays(-1), Note = "note" }) is not null, "past requested time rejected");
        Check(await service.RequestAsync(clientId, new() { MeetingId = testId, ProposedStartsAt = original.AddHours(2), Note = " " }) is not null, "blank note rejected");
        Check(await service.RequestAsync(clientId, form) is null, "time request saved");
        Check((await service.GetRequestAsync(testId, specialistId))?.Note == form.Note, "specialist can read client note");
        Check(await service.GetRequestAsync(testId, Guid.NewGuid()) is null, "request note hidden from unrelated users");
        Check(meeting.StartsAt == original && meeting.Status == "accepted", "pending request preserves original accepted meeting");
        Check(await service.RequestAsync(clientId, form) is not null, "duplicate pending request rejected");
        Check(await service.DecideAsync(Guid.NewGuid(), testId, true) is not null, "unrelated specialist cannot approve");
        Check(await service.DecideAsync(specialistId, testId, false) is null, "specialist can decline");
        Check(meeting.StartsAt == original, "decline preserves original time");
        Check(await service.RequestAsync(clientId, form) is null, "new request allowed after decline");
        db.Meetings.Add(new LiftMeeting { Id = conflictId, ClientId = clientId, SpecialistId = specialistId,
            Topic = marker, StartsAt = form.ProposedStartsAt!.Value.AddMinutes(10), DurationMinutes = 30, Status = "accepted", CreatedAt = now });
        await db.SaveChangesAsync();
        Check(await service.DecideAsync(specialistId, testId, true) is not null, "overlapping approval rejected");
        await db.Meetings.Where(x => x.Id == conflictId).ExecuteDeleteAsync();
        createdNotifications.UnionWith(db.ChangeTracker.Entries<LiftNotification>().Select(x => x.Entity.Id));
        db.ChangeTracker.Clear();
        Check(await service.DecideAsync(specialistId, testId, true) is null, "non-overlapping requested time approved");
        var updated = await db.Meetings.AsNoTracking().SingleAsync(x => x.Id == testId);
        Check(updated.StartsAt == form.ProposedStartsAt && updated.Status == "accepted", "approved schedule persisted as accepted");
        Check(await service.DecideAsync(specialistId, testId, true) is not null, "request cannot be approved twice");
        Check(await service.GetJoinableAsync(testId, clientId) is not null, "rescheduled accepted meeting remains joinable");
    }
    finally
    {
        // Remove only rows created by this run, including its in-app test notifications.
        createdNotifications.UnionWith(db.ChangeTracker.Entries<LiftNotification>().Select(x => x.Entity.Id));
        var notificationIds = createdNotifications.ToArray();
        await db.Notifications.Where(x => notificationIds.Contains(x.Id)).ExecuteDeleteAsync();
        await db.Notifications.Where(x => x.Body.Contains(marker)).ExecuteDeleteAsync();
        await db.MeetingTimeRequests.Where(x => x.MeetingId == testId).ExecuteDeleteAsync();
        await db.Meetings.Where(x => x.Id == testId || x.Id == conflictId).ExecuteDeleteAsync();
    }
}
Console.WriteLine($"{count} meeting checks passed.");

sealed class TestEnvironment : IWebHostEnvironment
{
    public string ApplicationName { get; set; } = "LIFT";
    public string EnvironmentName { get; set; } = "Development";
    public string ContentRootPath { get; set; } = "";
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    public string WebRootPath { get; set; } = "";
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
}
