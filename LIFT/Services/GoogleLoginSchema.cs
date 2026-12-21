using LIFT.Data;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class GoogleLoginSchema(IWebHostEnvironment environment)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private bool ready;

    public async Task EnsureAsync(LiftDbContext db)
    {
        await gate.WaitAsync();
        try
        {
            if (ready) return;
            // A DBA may have applied the script when the application has no DDL permission.
            var connection = db.Database.GetDbConnection();
            await db.Database.OpenConnectionAsync();
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT OBJECT_ID(N'dbo.GoogleLogins', N'U')";
                var existing = await command.ExecuteScalarAsync();
                if (existing is null or DBNull)
                {
                    var sql = await File.ReadAllTextAsync(Path.Combine(environment.ContentRootPath, "Data", "Sql", "2026-12-01-GoogleLogins.sql"));
                    await db.Database.ExecuteSqlRawAsync(sql);
                }
                ready = true;
            }
            finally { await db.Database.CloseConnectionAsync(); }
        }
        finally { gate.Release(); }
    }
}
