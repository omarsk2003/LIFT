using System.Data;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class DailyClientReminderService(IServiceScopeFactory scopes, TimeProvider clock,
    ILogger<DailyClientReminderService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        // Check persisted delivery times so restarts do not reset the 24-hour interval.
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), clock);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<LiftDbContext>();
                var now = clock.GetUtcNow();
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                var ids = await ClientReminderPolicy.DueClients(db.Users, db.Notifications, now)
                    .Select(u => u.Id).ToListAsync(ct);
                foreach (var id in ids) db.Notifications.Add(new LiftNotification { Id = Guid.NewGuid(), UserId = id,
                    Type = ClientReminderPolicy.NotificationType, Title = "Keep your journey going today",
                    Body = "A small step today makes a difference. Follow your plan and mark what you complete.",
                    TargetUrl = "/Client/Progress", CreatedAt = now });
                await PlanRenewalReminder.AddDueAsync(db, clock, ct);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Daily client reminders failed"); }
        } while (await timer.WaitForNextTickAsync(ct));
    }
}
