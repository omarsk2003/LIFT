using System.Text.Json;
using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

internal static class PlanGenerationSmoke
{
    // Read-only replay: model outputs stay in memory; no plans, reviews or activations are written.
    public static async Task Run(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var config = new ConfigurationBuilder().SetBasePath(Path.GetFullPath("LIFT"))
            .AddJsonFile("appsettings.json").AddJsonFile("appsettings.Development.json", true)
            .AddUserSecrets("LIFT-local-development-secrets").AddEnvironmentVariables().Build();
        await using var db = new LiftDbContext(new DbContextOptionsBuilder<LiftDbContext>()
            .UseSqlServer(config.GetConnectionString("DefaultConnection")).Options);
        var requestId = Guid.Parse(args[1]);
        var snapshot = await (from r in db.PlanRequests.AsNoTracking() join c in db.PlanProfileConfirmations.AsNoTracking()
            on r.ProfileConfirmationId equals c.Id where r.Id == requestId select c.SnapshotJson).SingleAsync();
        using var document = JsonDocument.Parse(snapshot);
        var input = document.RootElement.GetProperty("GenerationInputs").Deserialize<PlanGenerationInputs>()!;
        if (args.Length > 3) input.Notes = args[3];
        using var http = new HttpClient { BaseAddress = new Uri(config["Ollama:BaseUrl"] ?? "http://127.0.0.1:11434/"), Timeout = TimeSpan.FromMinutes(8) };
        var generator = new PlanGenerationService(null!, new OllamaClient(http), null!, null!, null!, null!, TimeProvider.System,
            NullLogger<PlanGenerationService>.Instance, new ClientKnowledge(Path.GetFullPath("LIFT/App_Data/Knowledge")));
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(15));
        foreach (var domain in args.Length > 2 ? new[] { args[2] } : PlanWorkflowPolicy.Domains(input.PlanCode))
        {
            var purpose = domain == "workout" ? "workout_plan" : "nutrition_plan";
            var model = await db.AiModels.AsNoTracking().Where(x => x.Purpose == purpose && x.IsActive && x.Provider == "ollama").OrderBy(x => x.Id).FirstAsync();
            Console.WriteLine("Generating " + domain + " using the saved request snapshot (no database writes).");
            var draft = await generator.GenerateDraftAsync(domain, input, model, timeout.Token);
            if (!PlanGenerationService.Valid(draft, input)) throw new Exception("Invalid replay result.");
            foreach (var x in draft.Exercises) Console.WriteLine($"  day {x.Day} | {x.Name} | {x.Sets} | {x.Reps} | {x.DurationMinutes} | {x.Instructions}");
            foreach (var x in draft.Meals) Console.WriteLine($"  day {x.Day} | {x.Name} | {x.Description.Replace("\n", " / ")} | {x.Calories} kcal P{x.Protein} C{x.Carbs} F{x.Fat}");
            Console.WriteLine($"PASS {domain}: {draft.Exercises.Count} exercise items, {draft.Meals.Count} meal items; complete schedule and validation.");
        }
    }
}
