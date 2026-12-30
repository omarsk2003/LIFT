using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.EntityFrameworkCore;

/// <summary>A client can write first to every assigned specialist, not only to one who already opened a conversation.</summary>
internal static class ClientMessageChecks
{
    public static async Task RunAsync(LiftDbContext db, Guid client, Guid coach, Guid nutritionist, Action<bool, string> check)
    {
        var messages = new ClientInteractionService(db, null!);
        var before = await messages.GetMessagesAsync(client, null);
        check(before.Threads.Count == 0 && before.NotStarted.Select(x => x.SpecialistId).ToHashSet().SetEquals([coach, nutritionist]), "a client sees both assigned specialists before any conversation");
        var coachThread = await messages.OpenSpecialistThreadAsync(client, coach);
        var one = await messages.GetMessagesAsync(client, coachThread);
        check(one.Selected?.Kind == "coach" && one.NotStarted.Single() is { Role: "nutritionist" } left && left.SpecialistId == nutritionist, "a coach conversation leaves the nutritionist available to message");
        var foodThread = await messages.OpenSpecialistThreadAsync(client, nutritionist);
        check(foodThread is not null && await messages.OpenSpecialistThreadAsync(client, nutritionist) == foodThread, "opening the nutritionist conversation twice keeps one conversation");
        check(await messages.SendMessageAsync(client, new ClientMessageForm { ConversationId = foodThread!.Value, Body = "Hello" }), "the client can message the nutritionist");
        var both = await messages.GetMessagesAsync(client, foodThread);
        check(both.Threads.Count == 2 && both.NotStarted.Count == 0 && both.Messages.Single() is { IsMine: true, Body: "Hello" }, "both conversations are listed and the message is shown");
        var inbox = await new NutritionistWorkspaceService(db).GetMessagesAsync(nutritionist, foodThread);
        check(inbox.Selected?.Id == foodThread && inbox.Messages.Single().Body == "Hello" && await db.Notifications.AnyAsync(x => x.UserId == nutritionist && x.TargetUrl == "/Nutritionist/Messages"), "the nutritionist receives the message and a notification");
        check(await messages.OpenSpecialistThreadAsync(client, Guid.NewGuid()) is null, "a client cannot message a specialist who is not assigned");
        // Weekly progress never touches the daily water total.
        var service = new ClientService(db, TimeProvider.System);
        check(await service.LogWaterAsync(client, 250) && await service.LogWaterAsync(client, 500) && !await service.LogWaterAsync(client, 5000), "water is added in daily amounts");
        await service.SaveProgressAsync(client, new ClientProgressForm { WeightKg = 78, Notes = "Good week" });
        var progress = await service.GetProgressAsync(client);
        check(progress.Activities.Count(x => x.Label!.StartsWith("Weekly progress (") && x.Label.EndsWith("Good week")) == 1 && progress.Measurements.Single().WeightKg == 78, "progress is saved as one weekly review");
        check((await service.GetPlansAsync(client)).WaterMlToday == 750, "saving weekly progress keeps the daily water total");
        await service.ResetWaterAsync(client);
        check((await service.GetPlansAsync(client)).WaterMlToday == 0 && (await service.GetProgressAsync(client)).Measurements.Count == 1, "clearing water leaves the weekly review");
        db.Notifications.AddRange(Enumerable.Range(0, 2).Select(_ => new LiftNotification { Id = Guid.NewGuid(), UserId = client, Type = "message", Title = "Test", Body = "Test", CreatedAt = DateTimeOffset.UtcNow })); await db.SaveChangesAsync();
        var others = await db.Notifications.CountAsync(x => x.UserId != client && x.ReadAt == null);
        await service.MarkAllNotificationsReadAsync(client);
        check(!await db.Notifications.AnyAsync(x => x.UserId == client && x.ReadAt == null) && await db.Notifications.CountAsync(x => x.UserId != client && x.ReadAt == null) == others, "marking all as read changes only the client's notifications");
        db.ChangeTracker.Clear();
    }
}
