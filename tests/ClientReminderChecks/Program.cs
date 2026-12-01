using LIFT.Models;
using LIFT.Services;
using Microsoft.EntityFrameworkCore;
using LIFT.Data;

var now = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
var client = new LiftUser { Id = Guid.NewGuid(), Role = "client", Status = "active" };
var checks = 0;
void Check(bool condition, string label)
{
    if (!condition) throw new Exception(label);
    Console.WriteLine("PASS " + label);
    checks++;
}
bool Due(IEnumerable<LiftNotification> notifications, DateTimeOffset? at = null, LiftUser? user = null)
    => ClientReminderPolicy.DueClients(new[] { user ?? client }.AsQueryable(), notifications.AsQueryable(), at ?? now).Any();
LiftNotification Reminder(DateTimeOffset time) => new() { UserId = client.Id,
    Type = ClientReminderPolicy.NotificationType, CreatedAt = time };

Check(Due([]), "Active client without reminders receives the first reminder");
Check(!Due([Reminder(now.AddHours(-24).AddTicks(1))]), "No reminder even one tick before 24 hours");
Check(Due([Reminder(now.AddHours(-24))]), "Reminder is due at exactly 24 hours");
Check(Due([Reminder(now.AddHours(-25))]), "Overdue reminder is eligible after downtime");
Check(!Due([Reminder(now.AddHours(-10))], now.AddHours(1)), "A new calendar day does not reset the interval");
Check(!Due([Reminder(now.AddHours(-48)), Reminder(now.AddHours(-2))]), "Latest reminder prevents duplicate delivery");
Check(Due([new() { UserId = Guid.NewGuid(), Type = ClientReminderPolicy.NotificationType, CreatedAt = now }]), "Other clients have independent schedules");
Check(Due([new() { UserId = client.Id, Type = "message", CreatedAt = now }]), "Other notification types do not delay reminders");
Check(!Due([], user: new() { Id = client.Id, Role = "client", Status = "inactive" }), "Inactive clients excluded");
Check(!Due([], user: new() { Id = client.Id, Role = "coach", Status = "active" }), "Specialists excluded");
var persisted = new List<LiftNotification> { Reminder(now) };
Check(!Due(persisted, now.AddHours(23)), "Persisted reminder prevents early delivery after restart");
Check(Due(persisted, now.AddHours(24)), "Persisted schedule becomes due again after 24 hours");

// Verify that the production policy also translates to SQL without connecting to a database.
using var db = new LiftDbContext(new DbContextOptionsBuilder<LiftDbContext>()
    .UseSqlServer("Server=localhost;Database=ReminderQueryChecks;Integrated Security=True;TrustServerCertificate=True").Options);
var sql = ClientReminderPolicy.DueClients(db.Users, db.Notifications, now).Select(user => user.Id).ToQueryString();
Check(sql.Contains("NOT EXISTS") && sql.Contains("daily_reminder"), "Due-client policy translates to a server-side SQL query");
Console.WriteLine($"{checks} reminder checks passed.");
