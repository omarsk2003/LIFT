using System.Text.Json;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Data;

public static class AiModelActivator
{
    private const string ModelKey = "qwen3.5:9b";
    private static readonly string[] Purposes = ["chat", "analysis"];

    public static async Task RunAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        using var http = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:11434/"),
            Timeout = TimeSpan.FromSeconds(10) };
        using var response = await http.GetAsync("api/tags");
        response.EnsureSuccessStatusCode();
        using var models = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        if (!models.RootElement.GetProperty("models").EnumerateArray().Any(x =>
            x.GetProperty("name").GetString() == ModelKey))
            throw new InvalidOperationException($"Ollama model {ModelKey} is not installed locally.");

        var db = scope.ServiceProvider.GetRequiredService<LiftDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync();
        var existing = await db.AiModels.Where(x => Purposes.Contains(x.Purpose)).ToListAsync();
        foreach (var purpose in Purposes)
        {
            var match = existing.FirstOrDefault(x => x.Purpose == purpose &&
                x.Provider == "ollama" && x.ModelKey == ModelKey);
            if (match is null)
            {
                match = new AiModel { DisplayName = "Qwen 3.5 9B", Provider = "ollama",
                    ModelKey = ModelKey, Purpose = purpose, CreatedAt = DateTimeOffset.UtcNow };
                db.AiModels.Add(match);
            }
            foreach (var candidate in existing.Where(x => x.Purpose == purpose))
                candidate.IsActive = candidate == match;
            match.IsActive = true;
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        Console.WriteLine($"Activated {ModelKey} for chat and analysis.");
    }
}
