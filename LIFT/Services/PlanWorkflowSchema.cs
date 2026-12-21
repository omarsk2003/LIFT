using LIFT.Data;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

// Explicit deployment entry point, deliberately not invoked by existing requests/startup.
public sealed class PlanWorkflowSchema(IWebHostEnvironment environment)
{
    public static async Task<bool> IsManagedPlanAsync(LiftDbContext db, Guid planId)
    {
        var installed = await db.Database.SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID('dbo.PlanRequestComponents','U') IS NOT NULL THEN 1 ELSE 0 END AS [Value]").SingleAsync() == 1;
        return installed && await db.PlanRequestComponents.AnyAsync(x => x.PlanVersionId == planId &&
            db.PlanRequests.Any(r => r.Id == x.RequestId && !r.IsLegacy));
    }
    public async Task<bool> IsInstalledAsync(LiftDbContext db, CancellationToken ct = default) =>
        await db.Database.SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID('dbo.PlanRequests','U') IS NOT NULL AND OBJECT_ID('dbo.PlanProfileConfirmations','U') IS NOT NULL AND OBJECT_ID('dbo.PlanWorkflowEvents','U') IS NOT NULL THEN 1 ELSE 0 END AS [Value]")
            .SingleAsync(ct) == 1;
    public Task ApplyAsync(LiftDbContext db, CancellationToken ct = default) => db.Database.ExecuteSqlRawAsync(
        File.ReadAllText(Path.Combine(environment.ContentRootPath, "Data", "Sql", "2026-12-21-PlanWorkflowFoundation.sql")), ct);
}
