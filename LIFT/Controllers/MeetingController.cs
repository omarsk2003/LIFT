using System.Security.Claims;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIFT.Controllers;

[Authorize(Roles = "client,coach,nutritionist")]
public sealed class MeetingController(MeetingWorkflowService meetings) : Controller
{
    private Guid CurrentId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string BackUrl => User.IsInRole("client") ? "/Client/Meetings" : User.IsInRole("coach") ? "/Coach/Meetings" : "/Nutritionist/Meetings";

    [HttpGet]
    public async Task<IActionResult> Join(Guid id)
    {
        var meeting = await meetings.GetJoinableAsync(id, CurrentId);
        if (meeting is null) return NotFound();
        if (!string.IsNullOrWhiteSpace(meeting.MeetingUrl))
        {
            if (!Uri.TryCreate(meeting.MeetingUrl, UriKind.Absolute, out var url) || url.Scheme != "https")
            {
                TempData["Error"] = "The meeting link is invalid. Ask your specialist to update it.";
                return LocalRedirect(BackUrl);
            }
            return Redirect(url.AbsoluteUri);
        }
        return View(new MeetingRoomVm(MeetingWorkflowService.RoomName(id), meeting.Topic, User.Identity?.Name ?? "LIFT participant", BackUrl));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "client")]
    public async Task<IActionResult> RequestTimeChange(MeetingTimeRequestForm form)
    {
        var error = ModelState.IsValid ? await meetings.RequestAsync(CurrentId, form) : "Choose a new date and time and add a note of up to 1,000 characters.";
        TempData[error is null ? "Success" : "Error"] = error ?? "Time change request sent to your specialist.";
        return LocalRedirect(BackUrl);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "coach,nutritionist")]
    public async Task<IActionResult> DecideTimeChange(Guid meetingId, string decision)
    {
        if (decision is not ("approve" or "decline")) return BadRequest();
        var error = await meetings.DecideAsync(CurrentId, meetingId, decision == "approve");
        TempData[error is null ? "Success" : "Error"] = error ?? (decision == "approve" ? "New meeting time approved." : "Time change request declined.");
        return LocalRedirect(BackUrl);
    }
}
