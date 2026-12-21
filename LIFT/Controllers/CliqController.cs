using System.Security.Claims;
using LIFT.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIFT.Controllers;

[Authorize(Roles = "client")]
public sealed class CliqController(CliqCheckoutService checkout) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Payment(Guid id, CancellationToken cancellationToken)
    {
        var model = await checkout.GetAsync(Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), id, false, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Status(Guid id, CancellationToken cancellationToken)
    {
        var model = await checkout.GetAsync(Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), id, true, cancellationToken);
        return model is null ? NotFound() : View("Payment", model);
    }
}
