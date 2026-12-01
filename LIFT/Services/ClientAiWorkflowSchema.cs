using LIFT.Data;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class ClientAiWorkflowSchema(IWebHostEnvironment environment)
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
                "Data", "Sql", "2026-12-01-ClientAiWorkflow.sql"), ct), ct);
            ready = true;
        }
        finally { gate.Release(); }
    }
}
