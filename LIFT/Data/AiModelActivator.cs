using System.Text.Json;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Data;

public static class AiModelActivator
{
    public static async Task RunAsync(IServiceProvider services, bool gemmaChat = false)
    {
        var modelKey = gemmaChat ? "gemma4:12b" : "qwen3.5:9b";
        var displayName = gemmaChat ? "Gemma 4 12B" : "Qwen 3.5 9B";
        string[] purposes = gemmaChat ? ["chat"] : ["chat", "analysis"];
        using var scope = services.CreateScope();
        using var http = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:11434/"),
            Timeout = TimeSpan.FromSeconds(10) };
        using var response = await http.GetAsync("api/tags");
        response.EnsureSuccessStatusCode();
        using var models = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        if (!models.RootElement.GetProperty("models").EnumerateArray().Any(x =>
            x.GetProperty("name").GetString() == modelKey))
            throw new InvalidOperationException($"Ollama model {modelKey} is not installed locally.");

        var db = scope.ServiceProvider.GetRequiredService<LiftDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync();
        var existing = await db.AiModels.Where(x => purposes.Contains(x.Purpose)).OrderBy(x => x.Id).ToListAsync();
        foreach (var purpose in purposes)
        {
            var match = existing.FirstOrDefault(x => x.Purpose == purpose &&
                x.Provider == "ollama" && x.ModelKey == modelKey);
            if (match is null)
            {
                match = new AiModel { DisplayName = displayName, Provider = "ollama",
                    ModelKey = modelKey, Purpose = purpose, CreatedAt = DateTimeOffset.UtcNow };
                db.AiModels.Add(match);
            }
            foreach (var candidate in existing.Where(x => x.Purpose == purpose))
                candidate.IsActive = candidate == match;
            match.IsActive = true;
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        Console.WriteLine($"Activated {modelKey} for {string.Join(" and ", purposes)}.");
    }
}
