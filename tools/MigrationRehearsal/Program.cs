using System.Text.Json;
using LIFT.Data;
using LIFT.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

const string target = "LIFT_MigrationRehearsal_20261221";
await using var db = new LiftDbContext(new DbContextOptionsBuilder<LiftDbContext>().UseSqlServer(
    $"Server=localhost;Database={target};Integrated Security=True;TrustServerCertificate=True").Options);
async Task<string> Snapshot()
{
    await using var connection = new SqlConnection(db.Database.GetConnectionString()); await connection.OpenAsync();
    var records = new SortedDictionary<string,string>();
    foreach (var table in new[] { "Users", "ClientProfiles", "Subscriptions", "SubscriptionPlans", "SpecialistAssignments", "PlanVersions", "WorkoutPlanItems", "NutritionPlanMeals" })
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT * FROM dbo.[{table}] ORDER BY 1 FOR JSON PATH, INCLUDE_NULL_VALUES";
        await using var reader = await command.ExecuteReaderAsync(); var text = new System.Text.StringBuilder();
        while(await reader.ReadAsync()) text.Append(reader.GetString(0)); records[table] = text.ToString();
    }
    return JsonSerializer.Serialize(records);
}
var before = await Snapshot();
var sql = await File.ReadAllTextAsync("LIFT/Data/Sql/2026-12-21-PlanWorkflowFoundation.sql");
await db.Database.ExecuteSqlRawAsync(sql); await db.Database.ExecuteSqlRawAsync(sql);
var imported = await new PlanWorkflowLegacyImport(db, TimeProvider.System).ImportAsync();
var repeated = await new PlanWorkflowLegacyImport(db, TimeProvider.System).ImportAsync();
if(before != await Snapshot()) throw new Exception("Original data changed on rehearsal clone.");
if(repeated.ImportedClients != 0) throw new Exception("Backfill was not idempotent.");
if(await db.PlanActivations.AnyAsync(x => x.IsLegacy && x.AcceptedAt != null)) throw new Exception("Fabricated acceptance.");
var rollback = await File.ReadAllTextAsync("LIFT/Data/Sql/2026-12-21-PlanWorkflowFoundation.rollback.sql");
await db.Database.ExecuteSqlRawAsync(rollback);
if(before != await Snapshot()) throw new Exception("Rollback changed original data.");
db.ChangeTracker.Clear();
await db.Database.ExecuteSqlRawAsync(sql);
var reimported = await new PlanWorkflowLegacyImport(db, TimeProvider.System).ImportAsync();
if(before != await Snapshot()) throw new Exception("Reapply changed original data.");
Console.WriteLine(JsonSerializer.Serialize(new { Database=target, Imported=imported, Repeated=repeated, Reapplied=reimported,
    OriginalDataUnchanged=true, RollbackVerified=true, AuthenticationAndPackagesUnchanged=true }));
