using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LIFT.Models;
using Microsoft.AspNetCore.DataProtection;

namespace LIFT.Services;

public sealed class PasswordResetTokens(IDataProtectionProvider protection, TimeProvider clock)
{
    private readonly IDataProtector protector = protection.CreateProtector("LIFT.PasswordReset.v1");
    public string Create(LiftUser user) => protector.Protect(JsonSerializer.Serialize(new ResetTicket(
        user.Id, Stamp(user), clock.GetUtcNow().AddMinutes(30))));

    public ResetTicket? Read(string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 4096) return null;
        try
        {
            var ticket = JsonSerializer.Deserialize<ResetTicket>(protector.Unprotect(token));
            return ticket is not null && ticket.ExpiresAt > clock.GetUtcNow() ? ticket : null;
        }
        catch (Exception error) when (error is CryptographicException or JsonException or FormatException) { return null; }
    }

    public bool Matches(ResetTicket ticket, LiftUser user) => ticket.UserId == user.Id && user.Status == "active"
        && !string.IsNullOrEmpty(user.PasswordHash) && ticket.ExpiresAt > clock.GetUtcNow()
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(ticket.Stamp), Encoding.UTF8.GetBytes(Stamp(user)));

    private static string Stamp(LiftUser user) => Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes($"{user.AuthVersion}:{user.PasswordHash}")));
}

public sealed record ResetTicket(Guid UserId, string Stamp, DateTimeOffset ExpiresAt);
