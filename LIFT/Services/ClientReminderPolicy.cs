using LIFT.Models;

namespace LIFT.Services;

public static class ClientReminderPolicy
{
    public const string NotificationType = "daily_reminder";

    public static IQueryable<LiftUser> DueClients(IQueryable<LiftUser> users,
        IQueryable<LiftNotification> notifications, DateTimeOffset now)
    {
        var cutoff = now.AddHours(-24);
        return users.Where(user => user.Role == "client" && user.Status == "active" &&
            !notifications.Any(notification => notification.UserId == user.Id &&
                notification.Type == NotificationType && notification.CreatedAt > cutoff));
    }
}
