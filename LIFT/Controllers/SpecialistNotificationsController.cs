using System.Security.Claims;
using LIFT.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Controllers;

[Authorize(Roles = "coach,nutritionist")]
public sealed class SpecialistNotificationsController(LiftDbContext db) : Controller
{
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Open(Guid id, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var notification = await db.Notifications.SingleOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);
        if (notification is null) return NotFound();
        notification.ReadAt ??= DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return LocalRedirect(Url.IsLocalUrl(notification.TargetUrl) ? notification.TargetUrl! :
            User.IsInRole("coach") ? "/Coach/MyClients" : "/Nutritionist/MyClients");
    }
}
