using LIFT.Services;
using Microsoft.AspNetCore.Mvc;

namespace LIFT.ViewComponents;

public sealed class PublishedFeedbackViewComponent(ClientFeedbackService feedback) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
        => View(new LIFT.Models.HomeFeedbackVm(await feedback.ListAsync(true, HttpContext.RequestAborted),
            await feedback.ExamplesAsync(true, HttpContext.RequestAborted)));
}
