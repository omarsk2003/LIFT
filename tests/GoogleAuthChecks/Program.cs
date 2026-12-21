using System.Net;
using System.Security.Claims;
using System.Text;
using LIFT.Controllers;
using LIFT.Data;
using LIFT.Infrastructure;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Data.Sqlite;

var checkedCount = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
    Console.WriteLine($"PASS: {message}");
    checkedCount++;
}

ClaimsPrincipal Identity(string? verified = "true", string email = "Client@Example.com", string subject = "google-123")
{
    var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, subject), new(ClaimTypes.Email, email) };
    if (verified is not null) claims.Add(new(GoogleAuthentication.VerifiedEmailClaim, verified));
    return new(new ClaimsIdentity(claims, "Google"));
}
Check(GoogleAuthentication.TryGetIdentity(Identity(), out var subject, out var email)
    && subject == "google-123" && email == "client@example.com", "Verified Google identity normalizes email");
Check(!GoogleAuthentication.TryGetIdentity(Identity("false"), out _, out _), "Unverified email is rejected");
Check(!GoogleAuthentication.TryGetIdentity(Identity(null), out _, out _), "Missing verification is rejected");
Check(!GoogleAuthentication.TryGetIdentity(Identity(email: "invalid"), out _, out _), "Invalid email is rejected");
Check(!GoogleAuthentication.TryGetIdentity(Identity(subject: ""), out _, out _), "Missing stable Google ID is rejected");
Check(!GoogleAuthentication.TryGetIdentity(new ClaimsPrincipal(new ClaimsIdentity()), out _, out _), "Anonymous identity is rejected");

async Task<WebApplication> Start(bool configured)
{
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
    builder.WebHost.UseTestServer();
    builder.Logging.ClearProviders();
    builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
    if (configured) builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Authentication:Google:ClientId"] = "test-client",
        ["Authentication:Google:ClientSecret"] = "test-secret"
    });
    builder.Services.AddControllersWithViews().AddApplicationPart(typeof(AccountController).Assembly);
    builder.Services.AddDbContext<LiftDbContext>(o => o.UseSqlServer("Server=unused;Database=unused;Integrated Security=true"));
    builder.Services.AddScoped<IPasswordHasher<LiftUser>, PasswordHasher<LiftUser>>();
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddMemoryCache();
    builder.Services.AddSingleton<PasswordRecoveryThrottle>();
    builder.Services.AddSingleton<PasswordResetTokens>();
    builder.Services.AddScoped<IEmailSender, GmailEmailSender>();
    builder.Services.AddScoped<PasswordRecoveryService>();
    builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
        .AddCookie().AddLiftGoogle(builder.Configuration);
    builder.Services.PostConfigure<GoogleOptions>(GoogleDefaults.AuthenticationScheme, options =>
        options.Backchannel = new HttpClient(new GoogleBackchannel()));
    var app = builder.Build();
    app.UseRouting();
    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();
    app.MapControllerRoute("default", "{controller=Public}/{action=Landing}/{id?}");
    app.MapGet("/challenge", () => Results.Challenge(new AuthenticationProperties { RedirectUri = "/external-result" }, ["Google"]));
    app.MapGet("/external-result", async (Microsoft.AspNetCore.Http.HttpContext context) =>
    {
        var external = await context.AuthenticateAsync(GoogleAuthentication.ExternalScheme);
        var local = await context.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Json(new { external = external.Succeeded, local = local.Succeeded,
            verified = GoogleAuthentication.TryGetIdentity(external.Principal, out _, out _) });
    });
    await app.StartAsync();
    return app;
}

await using (var disabled = await Start(false))
{
    var schemes = disabled.Services.GetRequiredService<IAuthenticationSchemeProvider>();
    Check(await schemes.GetSchemeAsync("Google") is null, "Missing credentials do not register a broken Google handler");
    var client = disabled.GetTestClient();
    var loginHtml = await client.GetStringAsync("/Account/Login");
    Check(loginHtml.Contains("Continue with Google") && loginHtml.Contains("href=\"/Account/ForgotPassword\""), "Login renders Google and working password recovery links");
    var forgotHtml = await client.GetStringAsync("/Account/ForgotPassword");
    Check(forgotHtml.Contains("Email recovery is not available yet"), "Missing Gmail credentials show a readable availability message");
    var invalidReset = await client.GetAsync("/Account/ResetPassword?token=tampered");
    Check((await invalidReset.Content.ReadAsStringAsync()).Contains("invalid, expired, or has already been used")
        && invalidReset.Headers.CacheControl?.NoStore == true
        && invalidReset.Headers.GetValues("Referrer-Policy").Single() == "no-referrer", "Invalid reset page renders with caching and referrer protection");
    Check((await client.GetAsync("/Account/Google")).StatusCode == HttpStatusCode.MethodNotAllowed, "Google challenge requires POST");
    Check((await client.PostAsync("/Account/Google", new StringContent(""))).StatusCode == HttpStatusCode.BadRequest, "Google challenge enforces antiforgery");
    Check((await client.PostAsync("/Account/CompleteGoogle", new StringContent(""))).StatusCode == HttpStatusCode.BadRequest, "Google registration enforces antiforgery");
    Check((await client.PostAsync("/Account/ForgotPassword", new StringContent(""))).StatusCode == HttpStatusCode.BadRequest, "Recovery request enforces antiforgery");
    Check((await client.PostAsync("/Account/ResetPassword", new StringContent(""))).StatusCode == HttpStatusCode.BadRequest, "Password reset enforces antiforgery");
    var missingTicket = await client.GetAsync("/Account/GoogleCallback?email=spoof@example.com");
    Check(missingTicket.StatusCode == HttpStatusCode.Redirect && missingTicket.Headers.Location?.OriginalString == "/Account/Login",
        "Callback cannot use query parameters without a protected external ticket");
}

await using (var configured = await Start(true))
{
    var client = configured.GetTestClient();
    client.BaseAddress = new Uri("https://localhost");
    var challenge = await client.GetAsync("/challenge");
    var location = challenge.Headers.Location!;
    var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(location.Query);
    Check(location.Host == "accounts.google.com" && query["client_id"] == "test-client", "Challenge redirects to Google with configured client ID");
    Check(query["redirect_uri"] == "https://localhost/signin-google" && query.ContainsKey("state")
        && query["code_challenge_method"] == "S256", "Challenge uses exact callback, protected state and PKCE");
    var correlationCookies = challenge.Headers.GetValues("Set-Cookie").Select(value => value.Split(';')[0]);
    client.DefaultRequestHeaders.Add("Cookie", string.Join("; ", correlationCookies));
    var callback = await client.GetAsync("/signin-google?code=test-code&state=" + Uri.EscapeDataString(query["state"].ToString()));
    Check(callback.StatusCode == HttpStatusCode.Redirect && callback.Headers.Location?.OriginalString == "/external-result", "Valid provider response completes OAuth round trip");
    var externalCookie = callback.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("LIFT.Google.External="));
    Check(externalCookie.Contains("secure", StringComparison.OrdinalIgnoreCase)
        && externalCookie.Contains("httponly", StringComparison.OrdinalIgnoreCase), "Temporary external cookie is Secure and HttpOnly");
    client.DefaultRequestHeaders.Remove("Cookie");
    client.DefaultRequestHeaders.Add("Cookie", externalCookie.Split(';')[0]);
    var result = await client.GetStringAsync("/external-result");
    Check(result.Contains("\"external\":true") && result.Contains("\"local\":false") && result.Contains("\"verified\":true"),
        "Google proof maps verification but does not establish a LIFT session before account checks");
    client.DefaultRequestHeaders.Remove("Cookie");
    var forged = await client.GetAsync("/signin-google?code=forged&state=forged");
    Check(forged.StatusCode == HttpStatusCode.Redirect && forged.Headers.Location?.OriginalString == "/Account/GoogleFailed", "Invalid OAuth state returns the friendly failure route");
}
// Real relational updates, without contacting Gmail or using the application's database.
await using (var connection = new SqliteConnection("Data Source=:memory:"))
{
    await connection.OpenAsync();
    await using var db = new LiftDbContext(new DbContextOptionsBuilder<LiftDbContext>().UseSqlite(connection).Options);
    await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE Users (Id TEXT PRIMARY KEY, FullName TEXT NOT NULL, Email TEXT NOT NULL UNIQUE,
            PasswordHash TEXT NOT NULL, AuthVersion INTEGER NOT NULL, Role TEXT NOT NULL,
            Status TEXT NOT NULL, Phone TEXT NULL, PhotoUrl TEXT NULL, CreatedAt TEXT NOT NULL);
        """);
    var hasher = new PasswordHasher<LiftUser>();
    var user = new LiftUser { Id = Guid.NewGuid(), FullName = "Client", Email = "client@example.com", Role = "client", Status = "active", CreatedAt = DateTimeOffset.UtcNow };
    user.PasswordHash = hasher.HashPassword(user, "OldPassword123!");
    var googleOnly = new LiftUser { Id = Guid.NewGuid(), FullName = "Google Client", Email = "google@example.com", Status = "active", CreatedAt = DateTimeOffset.UtcNow };
    db.Users.AddRange(user, googleOnly);
    await db.SaveChangesAsync();
    var clock = new TestClock();
    var protection = new EphemeralDataProtectionProvider();
    var tokens = new PasswordResetTokens(protection, clock);
    var token = tokens.Create(user);
    Check(tokens.Matches(tokens.Read(token)!, user), "Fresh protected reset token matches the account");
    Check(tokens.Read(token + "tampered") is null, "Tampered reset token is rejected");
    clock.Now = clock.Now.AddMinutes(31);
    Check(tokens.Read(token) is null, "Reset link expires after 30 minutes");
    clock.Now = DateTimeOffset.UtcNow;
    var sent = new CaptureEmail();
    using var cache = new MemoryCache(new MemoryCacheOptions());
    var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Email:PublicBaseUrl"] = "https://lift.example"
    }).Build();
    var recovery = new PasswordRecoveryService(db, sent, tokens, hasher, configuration,
        new PasswordRecoveryThrottle(cache), NullLogger<PasswordRecoveryService>.Instance);
    await recovery.RequestAsync(" Client@Example.com ");
    Check(sent.Messages.Count == 1 && sent.Messages[0].Contains("https://lift.example/Account/ResetPassword?token="), "Recovery sends a link using only the configured trusted origin");
    await recovery.RequestAsync("client@example.com");
    Check(sent.Messages.Count == 1, "Per-account cooldown prevents repeated email delivery");
    await recovery.RequestAsync("unknown@example.com");
    await recovery.RequestAsync("google@example.com");
    Check(sent.Messages.Count == 1, "Unknown and Google-only accounts do not get password reset links");
    token = tokens.Create(user);
    Check(await recovery.ResetAsync(token, "NewPassword123!"), "Valid reset atomically changes the password");
    Check(!await recovery.ResetAsync(token, "AnotherPassword123!"), "Used reset link cannot be replayed");
    var updated = await db.Users.AsNoTracking().SingleAsync(x => x.Id == user.Id);
    Check(updated.AuthVersion == 1 && hasher.VerifyHashedPassword(updated, updated.PasswordHash, "NewPassword123!") != PasswordVerificationResult.Failed,
        "Password reset stores a hash and invalidates old authentication versions");
    updated.Status = "blocked";
    Check(!tokens.Matches(tokens.Read(tokens.Create(updated))!, updated), "Inactive account cannot use reset tokens");
    configuration["Email:PublicBaseUrl"] = "http://untrusted.example";
    Check(!recovery.IsConfigured, "Recovery refuses an insecure public URL");
}
Console.WriteLine($"{checkedCount} authentication and password recovery checks passed.");

sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => Now;
}

sealed class CaptureEmail : IEmailSender
{
    public bool IsConfigured => true;
    public List<string> Messages { get; } = [];
    public Task SendAsync(string recipient, string subject, string text, CancellationToken cancellationToken = default)
    {
        Messages.Add(text);
        return Task.CompletedTask;
    }
}

sealed class GoogleBackchannel : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var json = request.RequestUri!.AbsolutePath.Contains("token")
            ? "{\"access_token\":\"test-access\",\"token_type\":\"Bearer\",\"expires_in\":3600}"
            : "{\"sub\":\"google-123\",\"email\":\"client@example.com\",\"email_verified\":true,\"name\":\"Test Client\"}";
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
    }
}
