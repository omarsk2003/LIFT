using LIFT.Data;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class MeetingWorkflowSchema(IWebHostEnvironment environment)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private bool ready;
    public async Task EnsureAsync(LiftDbContext db)
    {
        if (ready) return;
        await gate.WaitAsync();
        try
        {
            if (ready) return;
            await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(Path.Combine(environment.ContentRootPath,
                "Data", "Sql", "2026-12-02-MeetingTimeRequests.sql")));
            ready = true;
        }
        finally { gate.Release(); }
    }
}
