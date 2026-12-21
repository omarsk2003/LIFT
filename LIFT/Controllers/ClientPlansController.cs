using System.Security.Claims;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIFT.Controllers;

[Authorize(Roles = "client")]
public sealed class ClientPlansController(ClientPlanAcceptance plans, PlanWorkflowService workflow) : Controller
{
    private Guid ClientId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    [HttpGet] public async Task<IActionResult> Preview(Guid id, CancellationToken ct)
    {
        var model = await plans.PreviewAsync(ClientId, id, ct);
        return model is null ? NotFound() : View(model);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept(Guid id, string version, CancellationToken ct)
    {
        byte[] bytes; try { bytes = Convert.FromBase64String(version ?? ""); } catch (FormatException) { return BadRequest(); }
        var result = await workflow.AcceptAsync(ClientId, id, bytes, ct);
        TempData[result.Success ? "Success" : "Error"] = result.Success ? "Plan accepted and activated." : result.Error;
        return RedirectToAction("AiAssistant", "Client");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestChange(Guid id, string version, string scope, string reason, CancellationToken ct)
    {
        byte[] bytes; try { bytes = Convert.FromBase64String(version ?? ""); } catch (FormatException) { return BadRequest(); }
        var result = await plans.ChangeAsync(ClientId, id, bytes, scope, reason ?? "", ct);
        TempData[result.Success ? "Success" : "Error"] = result.Success ? "Change requested. Confirm your current data to prepare a replacement." : result.Error;
        return RedirectToAction("AiAssistant", "Client");
    }
}
