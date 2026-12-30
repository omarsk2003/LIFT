using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class PlanDescriptionSchema(IWebHostEnvironment environment)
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
            await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(Path.Combine(
                environment.ContentRootPath, "Data", "Sql", "2026-12-29-PlanDescriptions.sql"), ct), ct);
            ready = true;
        }
        finally { gate.Release(); }
    }
}

/// <summary>The short text under each plan. The built-in text is used until an admin writes another one.</summary>
public sealed class PlanDescriptions(LiftDbContext db, PlanDescriptionSchema schema)
{
    public static string BuiltIn(string code) => code switch
    {
        "premium" => "AI guidance, personal coach and nutritionist.",
        "ai_coach" => "AI guidance and a personal coach.",
        "ai_nutritionist" => "AI guidance and a personal nutritionist.",
        "ai" => "AI guidance.",
        _ => "10 AI replies each month."
    };

    /// <summary>Only the texts an admin wrote, by plan code.</summary>
    public async Task<IReadOnlyDictionary<string, string>> WrittenAsync(CancellationToken ct = default)
    {
        await schema.EnsureAsync(db, ct);
        return await (from text in db.PlanDescriptions.AsNoTracking() join plan in db.SubscriptionPlans on text.PlanId equals plan.Id
            select new { plan.Code, text.Text }).ToDictionaryAsync(x => x.Code, x => x.Text, ct);
    }

    public async Task<string?> SaveAsync(int planId, string text, Guid adminId, CancellationToken ct)
    {
        await schema.EnsureAsync(db, ct);
        text = text.Trim();
        if (text.Length is 0 or > 300) return "Write a description of up to 300 characters.";
        var code = await db.SubscriptionPlans.Where(x => x.Id == planId).Select(x => x.Code).SingleOrDefaultAsync(ct);
        if (code is null) return "Plan not found.";
        var saved = await db.PlanDescriptions.SingleOrDefaultAsync(x => x.PlanId == planId, ct);
        // Saving only a new price must not turn the built-in text into a written one.
        if (saved is null && text == BuiltIn(code)) return null;
        if (saved is null) db.PlanDescriptions.Add(saved = new PlanDescription { PlanId = planId });
        saved.Text = text; saved.UpdatedAt = DateTimeOffset.UtcNow; saved.UpdatedBy = adminId;
        await db.SaveChangesAsync(ct);
        return null;
    }
}
