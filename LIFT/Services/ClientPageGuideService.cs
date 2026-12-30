using LIFT.Data;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class ClientPageGuideSchema(IWebHostEnvironment environment)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private bool ready;
    public async Task EnsureAsync(LiftDbContext db, CancellationToken ct)
    {
        if (ready) return;
        await gate.WaitAsync(ct);
        try
        {
            if (ready) return;
            await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(Path.Combine(environment.ContentRootPath,
                "Data", "Sql", "2026-12-24-ClientPageGuides.sql"), ct), ct);
            ready = true;
        }
        finally { gate.Release(); }
    }
}

public sealed class ClientPageGuideService(LiftDbContext db, ClientPageGuideSchema schema, TimeProvider clock)
{
    public static bool IsImportantPage(string? page) => page is
        "index" or "workout" or "nutrition" or "foodhistory" or "progress" or "aiassistant" or "subscription" or "billing";

    public async Task<bool> TryShowFirstVisitAsync(Guid clientId, string page, CancellationToken ct)
    {
        if (!IsImportantPage(page)) return false;
        await schema.EnsureAsync(db, ct);
        var now = clock.GetUtcNow();
        // The key-range lock prevents simultaneous visits from both claiming the first display.
        return await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO dbo.ClientPageGuideVisits (ClientId, PageKey, FirstShownAt)
            SELECT {clientId}, {page}, {now}
            WHERE NOT EXISTS (SELECT 1 FROM dbo.ClientPageGuideVisits WITH (UPDLOCK, HOLDLOCK)
                WHERE ClientId = {clientId} AND PageKey = {page})
            """, ct) == 1;
    }
}
