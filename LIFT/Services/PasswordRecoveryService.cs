using System.Security.Cryptography;
using System.Text;
using LIFT.Data;
using LIFT.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace LIFT.Services;

public sealed class PasswordRecoveryThrottle(IMemoryCache cache)
{
    private readonly object gate = new();
    public bool TryReserve(string email)
    {
        var key = "password-recovery:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email)));
        lock (gate)
        {
            if (cache.TryGetValue(key, out _)) return false;
            cache.Set(key, true, TimeSpan.FromMinutes(1));
            return true;
        }
    }
}

public sealed class PasswordRecoveryService(LiftDbContext db, IEmailSender emailSender, PasswordResetTokens tokens,
    IPasswordHasher<LiftUser> hasher, IConfiguration configuration, PasswordRecoveryThrottle throttle,
    ILogger<PasswordRecoveryService> logger)
{
    private Uri? PublicOrigin => Uri.TryCreate(configuration["Email:PublicBaseUrl"], UriKind.Absolute, out var origin)
        && origin.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(origin.UserInfo)
        && origin.AbsolutePath == "/" && string.IsNullOrEmpty(origin.Query) && string.IsNullOrEmpty(origin.Fragment) ? origin : null;
    public bool IsConfigured => emailSender.IsConfigured && PublicOrigin is not null;

    public async Task RequestAsync(string email, CancellationToken cancellationToken = default)
    {
        email = email.Trim().ToLowerInvariant();
        if (!IsConfigured || !throttle.TryReserve(email)) return;
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Email == email && x.Status == "active", cancellationToken);
        if (user is null || string.IsNullOrEmpty(user.PasswordHash)) return;
        var link = new Uri(PublicOrigin!, "Account/ResetPassword?token=" + Uri.EscapeDataString(tokens.Create(user)));
        try
        {
            await emailSender.SendAsync(user.Email, "Reset your LIFT password",
                $"We received a request to reset your LIFT password.\n\nOpen this link to choose a new password:\n{link}\n\nThis link expires in 30 minutes and can be used once. If you did not request this, ignore this email.", cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Do not expose delivery failures, addresses, credentials or reset tokens to the requester.
            logger.LogWarning("Password recovery email delivery failed ({FailureType}).", exception.GetType().Name);
        }
    }

    public async Task<bool> IsValidAsync(string? token)
    {
        var ticket = tokens.Read(token);
        if (ticket is null) return false;
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == ticket.UserId);
        return user is not null && tokens.Matches(ticket, user);
    }

    public async Task<bool> ResetAsync(string token, string password)
    {
        var ticket = tokens.Read(token);
        if (ticket is null) return false;
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == ticket.UserId);
        if (user is null || !tokens.Matches(ticket, user)) return false;
        var hash = hasher.HashPassword(user, password);
        // One atomic update prevents simultaneous submissions from reusing a reset link.
        return await db.Users.Where(x => x.Id == user.Id && x.Status == "active"
                && x.AuthVersion == user.AuthVersion && x.PasswordHash == user.PasswordHash)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.PasswordHash, hash)
                .SetProperty(x => x.AuthVersion, x => x.AuthVersion + 1)) == 1;
    }
}
