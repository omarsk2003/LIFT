using System.Security.Cryptography;
using System.Text;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

/// <summary>
/// What an admin should know about, read from the records themselves, so nothing can be missed or duplicated.
/// Only "this admin has read it" is stored, as a row in Notifications whose id is derived from the admin and the event.
/// </summary>
public sealed class AdminNotificationService(LiftDbContext db, TimeProvider clock)
{
    public const int WindowDays = 30, PageSize = 15;
    private const string Marker = "admin_";
    public static readonly string[] Groups = ["review", "message", "payment", "account"];

    public async Task<List<AdminNoticeVm>> ListAsync(Guid adminId, CancellationToken ct)
    {
        var since = clock.GetUtcNow().AddDays(-WindowDays);
        var notices = new List<AdminNoticeVm>();
        void Add(string type, Guid source, string group, string title, string name, string text, string url, DateTimeOffset at, bool waiting = false) =>
            notices.Add(new(NoticeId(adminId, type, source), Marker + type, group, title, name, text, url, at, waiting, true));

        // Anything still waiting for a decision stays listed however old it is.
        foreach (var x in await db.Users.AsNoTracking().Where(x => (x.Role == "coach" || x.Role == "nutritionist") && x.Status == "pending")
            .Select(x => new { x.Id, x.FullName, x.Role, x.CreatedAt }).ToListAsync(ct))
            Add("application", x.Id, "review", "New specialist application", x.FullName, x.Role == "coach" ? "applied to join as a coach." : "applied to join as a nutritionist.", "/Admin/Specialists", x.CreatedAt, true);
        foreach (var x in await (from request in db.SpecialistChangeRequests.AsNoTracking() join user in db.Users on request.ClientId equals user.Id
            where request.Status == "pending" select new { request.Id, user.FullName, request.RequestedAt }).ToListAsync(ct))
            Add("change", x.Id, "review", "Specialist change request", x.FullName, "asked for a different specialist.", "/Admin/AdminChanges", x.RequestedAt, true);
        foreach (var x in await db.ContactMessages.AsNoTracking().Where(x => x.Status == "new" || x.CreatedAt >= since)
            .Select(x => new { x.Id, x.FullName, x.Status, x.CreatedAt }).ToListAsync(ct))
            Add("contact", x.Id, "message", "Visitor message", x.FullName, "wrote from the home page.", "/Admin/Support#visitor-messages", x.CreatedAt, x.Status == "new");
        foreach (var x in await (from message in db.Messages.AsNoTracking() join thread in db.Conversations on message.ConversationId equals thread.Id
            join user in db.Users on message.SenderId equals user.Id where thread.Kind == "support" && user.Role != "admin" && message.SentAt >= since
            select new { message.Id, ThreadId = thread.Id, user.FullName, message.SentAt }).ToListAsync(ct))
            Add("support", x.Id, "message", "New support message", x.FullName, "sent you a message.", "/Admin/Support/" + x.ThreadId, x.SentAt);
        foreach (var x in await (from payment in db.Payments.AsNoTracking() join sub in db.Subscriptions on payment.SubscriptionId equals sub.Id
            join user in db.Users on sub.ClientId equals user.Id join plan in db.SubscriptionPlans on sub.PlanId equals plan.Id
            where payment.Status == "succeeded" && payment.CompletedAt >= since
            select new { payment.Id, user.FullName, payment.CompletedAt, payment.Amount, payment.Currency }).ToListAsync(ct))
            Add("payment", x.Id, "payment", "Payment received", x.FullName, FormattableString.Invariant($"made a payment of {x.Amount:0.00} {x.Currency}."), "/Admin/Finance", x.CompletedAt!.Value);
        foreach (var x in await db.ClientFeedback.AsNoTracking().Where(x => x.SubmittedAt >= since).Select(x => new { x.Id, x.DisplayName, x.SubmittedAt }).ToListAsync(ct))
            Add("feedback", x.Id, "message", "New client feedback", x.DisplayName, "shared feedback about LIFT.", "/Admin/Feedback", x.SubmittedAt);
        foreach (var x in await db.Users.AsNoTracking().Where(x => x.Role == "client" && x.Status == "active" && x.CreatedAt >= since)
            .Select(x => new { x.Id, x.FullName, x.Email, x.CreatedAt }).ToListAsync(ct))
            Add("client", x.Id, "account", "New client", x.FullName, "created an account.", "/Admin/Clients?search=" + Uri.EscapeDataString(x.Email), x.CreatedAt);

        var read = (await db.Notifications.AsNoTracking().Where(x => x.UserId == adminId && x.Type.StartsWith(Marker) && x.ReadAt != null)
            .Select(x => x.Id).ToListAsync(ct)).ToHashSet();
        return notices.Select(x => x with { Unread = !read.Contains(x.Id) }).OrderByDescending(x => x.At).ThenBy(x => x.Id).ToList();
    }

    public async Task<AdminNotificationsVm> PageAsync(Guid adminId, string? filter, int page, CancellationToken ct)
    {
        var all = await ListAsync(adminId, ct);
        filter = filter == "unread" || Groups.Contains(filter) ? filter! : "all";
        var shown = filter switch { "all" => all, "unread" => all.Where(x => x.Unread).ToList(), _ => all.Where(x => x.Group == filter).ToList() };
        var pages = Math.Max(1, (shown.Count + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 1, pages);
        return new(shown.Skip((page - 1) * PageSize).Take(PageSize).ToList(), filter, page, pages, all.Count, all.Count(x => x.Unread),
            Groups.ToDictionary(x => x, x => all.Count(n => n.Group == x)));
    }

    /// <summary>Marks one notice, or all of them, as read by this admin. Returns the address of a single notice, or null when it does not exist.</summary>
    public async Task<string?> ReadAsync(Guid adminId, Guid? id, CancellationToken ct)
    {
        var targets = (await ListAsync(adminId, ct)).Where(x => id is null || x.Id == id).ToList();
        var now = clock.GetUtcNow();
        foreach (var x in targets.Where(x => x.Unread))
            db.Notifications.Add(new LiftNotification { Id = x.Id, UserId = adminId, Type = x.Type, Title = x.Title, Body = x.Name + " " + x.Text, TargetUrl = x.Url, CreatedAt = x.At, ReadAt = now });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) when (id is not null)
        {
            // Another tab marked the same notice first; it is read either way.
            db.ChangeTracker.Clear();
        }
        return id is null ? "/Admin/Notifications" : targets.SingleOrDefault()?.Url;
    }

    private static Guid NoticeId(Guid adminId, string type, Guid source) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"{adminId:N}|{type}|{source:N}")).AsSpan(0, 16));
}
