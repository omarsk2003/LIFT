using System.Security.Claims;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace LIFT.Controllers;

[Authorize(Roles = "nutritionist")]
public sealed class NutritionistController(INutritionistService service, INutritionistWorkspaceService workspace, INutritionVideoService videos) : SpecialistControllerBase("nutritionist")
{
    public async Task<IActionResult> Index() => View(await service.GetDashboardAsync(CurrentId));

    [HttpGet]
    public async Task<IActionResult> Earnings([FromServices] BillingService billing, int page = 1,
        string? month = null, CancellationToken cancellationToken = default)
        => View("Earnings", await billing.GetEarningsAsync(CurrentId, page, cancellationToken, month));

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DownloadEarnings([FromServices] FinancePdfService pdf, string? month,
        CancellationToken cancellationToken)
    {
        var selectedMonth = FinancePeriod.Normalize(month);
        if (selectedMonth is null) return BadRequest("Choose a valid month (YYYY-MM).");
        return File(await pdf.SpecialistAsync(CurrentId, selectedMonth, cancellationToken),
            "application/pdf", $"LIFT-nutritionist-earnings-{selectedMonth}.pdf");
    }
    public async Task<IActionResult> MyClients(string? search, string? planStatus)
    {
        var model = await service.GetDashboardAsync(CurrentId);
        ViewData["Search"] = search;
        ViewData["PlanStatus"] = planStatus;
        if (!string.IsNullOrWhiteSpace(search)) model.Clients = model.Clients.Where(x =>
            x.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ||
            x.Email.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ||
            (x.Goal?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        if (planStatus is "approved" or "needs_plan") model.Clients = model.Clients.Where(x =>
            planStatus == "approved" ? x.PlanStatus == "approved" : x.PlanStatus != "approved").ToList();
        return View(model);
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ClientPhoto(Guid id, [FromServices] ClientAccountService account, CancellationToken ct) =>
        await account.IsAssignedAsync(CurrentId, "nutritionist", id, ct) && account.FindPhoto(id) is { } photo ? PhysicalFile(photo.Path, photo.ContentType) : NotFound();

    [HttpGet]
    public async Task<IActionResult> Client(Guid id, DateOnly? day, [FromServices] ClientAiWorkflow workflow, [FromServices] ClientAccountService account, CancellationToken ct)
    {
        // GetClientAsync returns null unless this nutritionist is assigned, so the record is read only after that check.
        var result = await service.GetClientAsync(CurrentId, id);
        if (result is null) return NotFound();
        ViewData["ClientHasPhoto"] = account.FindPhoto(id) is not null;
        ViewData["ClientLogId"] = id; ViewData["ClientLogKind"] = "food";
        ViewData["ClientLog"] = await workflow.SpecialistRecordAsync(CurrentId, "nutritionist", id, day, ct);
        ViewData["ClientWeek"] = await workflow.SpecialistWeekAsync(CurrentId, "nutritionist", id, day, ct);
        return View(result);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePlan(NutritionPlanForm form)
    {
        if (!ModelState.IsValid)
        {
            var detail = await service.GetClientAsync(CurrentId, form.ClientId);
            if (detail is null) return NotFound();
            detail.Form = form;
            return View("Client", detail);
        }
        if (!await service.SavePlanAsync(CurrentId, form)) return NotFound();
        TempData["Success"] = form.Publish ? "New version saved for review; the current client plan is unchanged." : "Draft saved.";
        return RedirectToAction(nameof(Client), new { id = form.ClientId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewAiPlan(NutritionAiReviewForm form)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        if (!await service.ReviewAiPlanAsync(CurrentId, form)) { TempData["Error"] = "The review could not be saved. Reload the client page, check the version and enter a reason when required."; return RedirectToAction(nameof(MyClients)); }
        TempData["Success"] = form.Decision == "approve" ? "Review saved. The plan requires client acceptance before activation." : "Review decision saved.";
        return RedirectToAction(nameof(MyClients));
    }

    [HttpGet]
    public async Task<IActionResult> Profile() => View(await workspace.GetProfileAsync(CurrentId));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(NutritionistProfileForm form, string? section = null)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        await workspace.UpdateProfileAsync(CurrentId, form);
        await RefreshSignInAsync(ClaimTypes.Name, form.Name.Trim());
        TempData["Success"] = "Profile updated.";
        return RedirectToAction(nameof(Profile), null, null, section == "client-availability" ? section : "public-profile");
    }

    [HttpGet]
    public async Task<IActionResult> Guidance()
    {
        var model = new NutritionGuidancePageVm {
            Clients = (await service.GetDashboardAsync(CurrentId)).Clients,
            Notes = await workspace.GetGuidanceAsync(CurrentId)
        };
        try { model.Videos = await videos.ForNutritionistAsync(CurrentId); }
        catch (SqlException error) when (error.Number is 208 or 229 or 2627 or 2714) { ViewData["VideoUnavailable"] = true; }
        return View(model);
    }
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(85_000_000)]
    public async Task<IActionResult> UploadVideo(NutritionVideoUploadForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) { TempData["Error"] = "Complete all video guide fields."; return RedirectToAction(nameof(Guidance)); }
        string? error;
        try { error = await videos.SaveAsync(CurrentId, form, cancellationToken); }
        catch (SqlException exception) when (exception.Number is 208 or 229 or 2627 or 2714)
        { error = "Video storage is not ready. Apply the nutrition video database script."; }
        TempData[error is null ? "Success" : "Error"] = error ?? "Preparation video saved.";
        return RedirectToAction(nameof(Guidance));
    }
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(85_000_000)]
    public async Task<IActionResult> ChangeVideo(SpecialistVideoChangeForm form, CancellationToken cancellationToken)
    {
        var error = ModelState.IsValid ? await videos.ChangeVideoAsync(CurrentId, form, cancellationToken) : "Use a valid YouTube video link.";
        TempData[error is null ? "Success" : "Error"] = error ?? "Video changed.";
        return RedirectToAction(nameof(Guidance));
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignVideo(SpecialistVideoAssignForm form, CancellationToken cancellationToken)
    {
        var error = ModelState.IsValid ? await videos.AssignAsync(CurrentId, form, cancellationToken) : "Choose between 1 and 100 assigned clients.";
        TempData[error is null ? "Success" : "Error"] = error ?? "Clients updated for this video.";
        return RedirectToAction(nameof(Guidance));
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteVideo(Guid id, CancellationToken cancellationToken)
    {
        if (!await videos.DeleteAsync(CurrentId, id, cancellationToken)) return NotFound();
        TempData["Success"] = "Preparation video removed.";
        return RedirectToAction(nameof(Guidance));
    }
    [HttpGet]
    public async Task<IActionResult> Video(Guid id, CancellationToken cancellationToken)
    {
        var result = await videos.OpenForNutritionistAsync(CurrentId, id, cancellationToken);
        return result is null ? NotFound() : File(result.Value.Stream, result.Value.ContentType, enableRangeProcessing: true);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddGuidance(NutritionGuidanceForm form)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        if (!await workspace.AddGuidanceAsync(CurrentId, form)) return NotFound();
        TempData["Success"] = "Guidance saved.";
        return RedirectToAction(nameof(Guidance));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteGuidance(Guid id)
    {
        if (!await workspace.DeleteGuidanceAsync(CurrentId, id)) return NotFound();
        return RedirectToAction(nameof(Guidance));
    }

    [HttpGet]
    public async Task<IActionResult> Messages(Guid? id) => View(await workspace.GetMessagesAsync(CurrentId, id));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> OpenClientThread(Guid clientId)
    {
        var id = await workspace.OpenClientThreadAsync(CurrentId, clientId);
        return id is null ? NotFound() : RedirectToAction(nameof(Messages), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> OpenAdminThread()
    {
        var id = await workspace.OpenAdminThreadAsync(CurrentId);
        return id is null ? NotFound() : RedirectToAction(nameof(Messages), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SendMessage(NutritionMessageForm form)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        if (!await workspace.SendMessageAsync(CurrentId, form)) return NotFound();
        return RedirectToAction(nameof(Messages), new { id = form.ConversationId });
    }

    [HttpGet]
    public async Task<IActionResult> Meetings() => View(new NutritionMeetingPageVm
    {
        Clients = (await service.GetDashboardAsync(CurrentId)).Clients,
        Meetings = await workspace.GetMeetingsAsync(CurrentId)
    });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateMeeting(NutritionMeetingForm form)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        var error = await workspace.CreateMeetingAsync(CurrentId, form);
        TempData[error is null ? "Success" : "Error"] = error ?? "Meeting proposed.";
        return RedirectToAction(nameof(Meetings));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelMeeting(Guid id)
    {
        if (!await workspace.CancelMeetingAsync(CurrentId, id)) return NotFound();
        return RedirectToAction(nameof(Meetings));
    }
}
