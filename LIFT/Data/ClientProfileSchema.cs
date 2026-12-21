using Microsoft.EntityFrameworkCore;

namespace LIFT.Data;

public static class ClientProfileSchema
{
    public static async Task ApplyAsync(IServiceProvider services, string contentRoot)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LiftDbContext>();
        var sql = await File.ReadAllTextAsync(Path.Combine(contentRoot, "Data", "Sql",
            "2026-11-26-ClientProfileContext.sql"));
        await db.Database.ExecuteSqlRawAsync(sql);
        Console.WriteLine("Client profile context schema is ready.");
    }
}
