using LIFT.Data;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

internal static class SpecialistVideoSchema
{
    private static readonly SemaphoreSlim CoachLock = new(1, 1);
    private static readonly SemaphoreSlim NutritionLock = new(1, 1);
    private static bool coachReady;
    private static bool nutritionReady;

    public static async Task EnsureCoachAsync(LiftDbContext db, IWebHostEnvironment environment, CancellationToken ct = default)
        => await EnsureAsync(db, environment, "2026-11-25-CoachVideoGuides.sql", CoachLock,
            () => coachReady, () => coachReady = true, ct);

    public static async Task EnsureNutritionAsync(LiftDbContext db, IWebHostEnvironment environment, CancellationToken ct = default)
        => await EnsureAsync(db, environment, "2026-11-25-NutritionVideoGuides.sql", NutritionLock,
            () => nutritionReady, () => nutritionReady = true, ct);

    private static async Task EnsureAsync(LiftDbContext db, IWebHostEnvironment environment, string fileName,
        SemaphoreSlim gate, Func<bool> isReady, Action setReady, CancellationToken ct)
    {
        if (isReady()) return;
        await gate.WaitAsync(ct);
        try
        {
            if (isReady()) return;
            var path = Path.Combine(environment.ContentRootPath, "Data", "Sql", fileName);
            var script = await File.ReadAllTextAsync(path, ct);
            await db.Database.ExecuteSqlRawAsync(script, ct);
            setReady();
        }
        finally { gate.Release(); }
    }
}
