using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;

namespace LIFT.Infrastructure;

public static class GoogleAuthentication
{
    public const string ExternalScheme = "LIFT.Google.External";
    public const string VerifiedEmailClaim = "google_email_verified";

    public static AuthenticationBuilder AddLiftGoogle(this AuthenticationBuilder authentication, IConfiguration configuration)
    {
        var clientId = configuration["Authentication:Google:ClientId"];
        var clientSecret = configuration["Authentication:Google:ClientSecret"];
        authentication.AddCookie(ExternalScheme, options =>
        {
            options.Cookie.Name = "LIFT.Google.External";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
            options.SlidingExpiration = false;
        });
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret)) return authentication;

        return authentication.AddGoogle(options =>
        {
            options.ClientId = clientId;
            options.ClientSecret = clientSecret;
            options.SignInScheme = ExternalScheme;
            options.CallbackPath = "/signin-google";
            options.UsePkce = true;
            options.SaveTokens = false;
            options.ClaimActions.MapJsonKey(VerifiedEmailClaim, "email_verified", ClaimValueTypes.Boolean);
            options.Events.OnRemoteFailure = context =>
            {
                context.HandleResponse();
                context.Response.Redirect("/Account/GoogleFailed");
                return Task.CompletedTask;
            };
        });
    }

    public static bool TryGetIdentity(ClaimsPrincipal? principal, out string subject, out string email)
    {
        subject = principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        email = (principal?.FindFirstValue(ClaimTypes.Email) ?? "").Trim().ToLowerInvariant();
        return principal?.Identity?.IsAuthenticated == true
            && subject.Length is > 0 and <= 255
            && email.Length <= 256
            && new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email)
            && string.Equals(principal.FindFirstValue(VerifiedEmailClaim), "true", StringComparison.OrdinalIgnoreCase);
    }
}
