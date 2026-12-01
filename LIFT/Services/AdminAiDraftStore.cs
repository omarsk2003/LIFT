using System.Collections.Concurrent;
using LIFT.Models;

namespace LIFT.Services;

// Server-side, single-use drafts prevent replaying a previously issued confirmation cookie.
public sealed class AdminAiDraftStore
{
    private sealed record Pending(Guid AdminId, AdminAiDraft Draft, DateTimeOffset ExpiresAt);
    private readonly ConcurrentDictionary<string, Pending> pending = new();

    public string Add(Guid adminId, AdminAiDraft draft)
    {
        foreach (var item in pending.Where(x => x.Value.ExpiresAt <= DateTimeOffset.UtcNow))
            pending.TryRemove(item.Key, out _);
        var token = Guid.NewGuid().ToString("N");
        pending[token] = new(adminId, draft, DateTimeOffset.UtcNow.AddMinutes(15));
        return token;
    }

    public AdminAiDraft? Take(Guid adminId, string? token)
    {
        if (token is null || !pending.TryGetValue(token, out var value) || value.AdminId != adminId) return null;
        if (!pending.TryRemove(token, out value) || value.ExpiresAt <= DateTimeOffset.UtcNow) return null;
        return value.Draft;
    }
}
