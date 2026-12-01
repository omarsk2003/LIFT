using System.Data.Common;
using System.Security.Claims;
using LIFT.Infrastructure;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Controllers;

public sealed partial class AccountController
{
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Google([FromServices] IAuthenticationSchemeProvider schemes)
    {
        await HttpContext.SignOutAsync(GoogleAuthentication.ExternalScheme);
        if (await schemes.GetSchemeAsync(GoogleDefaults.AuthenticationScheme) is null)
            return GoogleError("Google sign-in is not available yet. Please use email and password.");
        return Challenge(new AuthenticationProperties { RedirectUri = Url.Action(nameof(GoogleCallback)) },
            GoogleDefaults.AuthenticationScheme);
    }

    [HttpGet]
    public async Task<IActionResult> GoogleFailed()
    {
        await HttpContext.SignOutAsync(GoogleAuthentication.ExternalScheme);
        return GoogleError("Google sign-in was cancelled or could not be completed. Please try again.");
    }

    [HttpGet]
    public Task<IActionResult> GoogleCallback() => CompleteGoogleAsync(new GoogleRegistrationForm(), false);

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("password-recovery")]
    public Task<IActionResult> CompleteGoogle(GoogleRegistrationForm form) => CompleteGoogleAsync(form, true);

    private async Task<IActionResult> CompleteGoogleAsync(GoogleRegistrationForm form, bool submitted)
    {
        var ticket = await HttpContext.AuthenticateAsync(GoogleAuthentication.ExternalScheme);
        if (!ticket.Succeeded || !GoogleAuthentication.TryGetIdentity(ticket.Principal, out var subject, out var email))
        {
            await HttpContext.SignOutAsync(GoogleAuthentication.ExternalScheme);
            return GoogleError("Google sign-in expired or Google could not verify your email. Please try again.");
        }

        try
        {
            await HttpContext.RequestServices.GetRequiredService<GoogleLoginSchema>().EnsureAsync(db);
            var linked = await db.GoogleLogins.SingleOrDefaultAsync(x => x.Subject == subject);
            if (linked is not null)
            {
                var linkedUser = await db.Users.SingleAsync(x => x.Id == linked.UserId);
                return await FinishGoogleSignIn(linkedUser);
            }

            var user = await db.Users.SingleOrDefaultAsync(x => x.Email == email);
            if (user is not null && (user.Role != "client" || user.Status != "active"))
                return await RejectGoogleAccount();
            if (user is not null && await db.GoogleLogins.AnyAsync(x => x.UserId == user.Id))
                return await RejectGoogleAccount();

            // The email alone never authorizes linking an existing local account.
            form.Email = email;
            form.ExistingAccount = user is not null;
            if (!submitted)
            {
                ModelState.Clear();
                var name = ticket.Principal?.FindFirstValue(ClaimTypes.Name) ?? "";
                form.FullName = user?.FullName ?? (name.Length <= 120 ? name : name[..120]);
                return View("CompleteGoogle", form);
            }
            if (user is not null)
            {
                ModelState.Remove(nameof(form.FullName));
                if (string.IsNullOrEmpty(form.Password) || string.IsNullOrEmpty(user.PasswordHash)
                    || passwordHasher.VerifyHashedPassword(user, user.PasswordHash, form.Password) == PasswordVerificationResult.Failed)
                    ModelState.AddModelError(string.Empty, "Enter your current LIFT password to connect this Google account.");
            }
            else
            {
                form.FullName = form.FullName.Trim();
                if (form.FullName.Length < 2)
                    ModelState.AddModelError(nameof(form.FullName), "Enter your full name.");
                if (!form.Terms)
                    ModelState.AddModelError(nameof(form.Terms), "Review and accept the terms to continue.");
            }
            if (!ModelState.IsValid) return View("CompleteGoogle", form);

            await using (var transaction = await db.Database.BeginTransactionAsync())
            {
                if (user is null)
                {
                    var freePlan = await db.SubscriptionPlans.SingleAsync(x => x.Code == "free");
                    user = new LiftUser
                    {
                        Id = Guid.NewGuid(), FullName = form.FullName.Trim(), Email = email,
                        Role = "client", Status = "active", CreatedAt = DateTimeOffset.UtcNow,
                        // Empty means password sign-in is disabled for Google-only accounts.
                        PasswordHash = ""
                    };
                    db.Users.Add(user);
                    db.ClientProfiles.Add(new ClientProfile { UserId = user.Id });
                    db.Subscriptions.Add(new Subscription
                    {
                        Id = Guid.NewGuid(), ClientId = user.Id, PlanId = freePlan.Id,
                        Status = "active", PriceAtStart = 0, Currency = "USD", StartsAt = DateTimeOffset.UtcNow
                    });
                }
                db.GoogleLogins.Add(new GoogleLogin { Subject = subject, UserId = user.Id });
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            return await FinishGoogleSignIn(user);
        }
        catch (Exception exception) when (exception is DbException or DbUpdateException)
        {
            HttpContext.RequestServices.GetRequiredService<ILogger<AccountController>>()
                .LogError(exception, "Google account registration or linking failed.");
            await HttpContext.SignOutAsync(GoogleAuthentication.ExternalScheme);
            return GoogleError("We couldn't connect your Google account. Please try signing in again or contact support.");
        }
    }

    private async Task<IActionResult> FinishGoogleSignIn(LiftUser user)
    {
        if (user.Role != "client" || user.Status != "active") return await RejectGoogleAccount();
        var plan = await db.Subscriptions.Where(x => x.ClientId == user.Id && x.Status == "active")
            .Join(db.SubscriptionPlans, x => x.PlanId, x => x.Id, (s, p) => p.Code).SingleOrDefaultAsync() ?? "free";
        await HttpContext.SignOutAsync(GoogleAuthentication.ExternalScheme);
        await SignInUser(user, plan);
        return RedirectToAction(nameof(Continue));
    }

    private async Task<IActionResult> RejectGoogleAccount()
    {
        await HttpContext.SignOutAsync(GoogleAuthentication.ExternalScheme);
        return GoogleError("Google sign-in is available for active client accounts. Use your LIFT credentials or contact support.");
    }

    private IActionResult GoogleError(string message)
    {
        TempData["GoogleError"] = message;
        return RedirectToAction(nameof(Login));
    }
}
