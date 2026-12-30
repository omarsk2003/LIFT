using System.Security.Claims;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace LIFT.Controllers;

/// <summary>A coach's or nutritionist's own photo and password. Each action works only on the signed-in account.</summary>
public abstract class SpecialistControllerBase(string role) : Controller
{
    protected Guid CurrentId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Photo([FromServices] ClientAccountService account) =>
        account.FindPhoto(CurrentId) is { } photo ? PhysicalFile(photo.Path, photo.ContentType) : NotFound();

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> SavePhoto(IFormFile? photo, [FromServices] ClientAccountService account, CancellationToken ct)
    {
        var error = await account.SavePhotoAsync(CurrentId, photo, ct, role);
        TempData[error is null ? "Success" : "Error"] = error ?? "Profile photo saved.";
        return RedirectToAction("Profile");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemovePhoto([FromServices] ClientAccountService account, CancellationToken ct)
    {
        await account.RemovePhotoAsync(CurrentId, ct, role);
        TempData["Success"] = "Profile photo removed.";
        return RedirectToAction("Profile");
    }

    [HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("password-recovery")]
    public async Task<IActionResult> ChangePassword(ClientPasswordForm form, [FromServices] ClientAccountService account, CancellationToken ct)
    {
        var (error, version) = ModelState.IsValid ? await account.ChangePasswordAsync(CurrentId, form, ct, role)
            : ("Enter your current password and the same new password twice, with at least 8 characters.", 0);
        if (error is not null) TempData["PasswordError"] = error;
        else
        {
            await RefreshSignInAsync("auth_version", version.ToString());
            TempData["Success"] = "Password changed. Other devices were signed out.";
        }
        return RedirectToAction("Profile", null, null, "account-security");
    }

    /// <summary>Replaces one value in the current sign-in cookie without changing how long it lasts.</summary>
    protected async Task RefreshSignInAsync(string type, string value)
    {
        var session = await HttpContext.AuthenticateAsync();
        if (session.Principal?.Identity is not ClaimsIdentity identity) return;
        if (identity.FindFirst(type) is { } old) identity.RemoveClaim(old);
        identity.AddClaim(new Claim(type, value));
        await HttpContext.SignInAsync(session.Principal, session.Properties);
    }
}
