using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LIFT.Controllers;

public sealed partial class AccountController
{
    [HttpGet]
    public IActionResult ForgotPassword([FromServices] PasswordRecoveryService recovery)
    {
        ViewData["EmailAvailable"] = recovery.IsConfigured;
        return View(new ForgotPasswordForm());
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("password-recovery")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordForm form, [FromServices] PasswordRecoveryService recovery)
    {
        ViewData["EmailAvailable"] = recovery.IsConfigured;
        if (!ModelState.IsValid || !recovery.IsConfigured) return View(form);
        await recovery.RequestAsync(form.Email, HttpContext.RequestAborted);
        ViewData["Sent"] = true;
        return View(new ForgotPasswordForm());
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ResetPassword(string? token, [FromServices] PasswordRecoveryService recovery)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        ViewData["ValidToken"] = await recovery.IsValidAsync(token);
        return View(new ResetPasswordForm { Token = token ?? "" });
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("password-recovery")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ResetPassword(ResetPasswordForm form, [FromServices] PasswordRecoveryService recovery)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        ViewData["ValidToken"] = await recovery.IsValidAsync(form.Token);
        if (!ModelState.IsValid || ViewData["ValidToken"] is not true) return View(form);
        if (!await recovery.ResetAsync(form.Token, form.Password))
        {
            ViewData["ValidToken"] = false;
            return View(form);
        }
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignOutAsync(LIFT.Infrastructure.GoogleAuthentication.ExternalScheme);
        TempData["PasswordReset"] = true;
        return RedirectToAction(nameof(Login));
    }
}
