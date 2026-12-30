using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class ClientFeedbackSchema(IWebHostEnvironment environment)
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
            foreach (var script in new[] { "2026-12-27-ClientFeedback.sql", "2026-12-29-ExampleStories.sql", "2026-12-29-ExampleStoryRatings.sql" })
                await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(Path.Combine(
                    environment.ContentRootPath, "Data", "Sql", script), ct), ct);
            ready = true;
        }
        finally { gate.Release(); }
    }
}

public sealed class ClientFeedbackService(LiftDbContext db, ClientFeedbackSchema schema)
{
    public async Task<ClientFeedback?> ForClientAsync(Guid clientId, CancellationToken ct)
    {
        await schema.EnsureAsync(db, ct);
        return await db.ClientFeedback.AsNoTracking().SingleOrDefaultAsync(x => x.ClientId == clientId, ct);
    }

    public async Task SaveAsync(Guid clientId, ClientFeedbackForm form, CancellationToken ct)
    {
        await schema.EnsureAsync(db, ct);
        var user = await db.Users.SingleAsync(x => x.Id == clientId && x.Role == "client", ct);
        var feedback = await db.ClientFeedback.SingleOrDefaultAsync(x => x.ClientId == clientId, ct);
        if (feedback is null)
        {
            feedback = new ClientFeedback { Id = Guid.NewGuid(), ClientId = clientId };
            db.ClientFeedback.Add(feedback);
        }
        feedback.DisplayName = user.FullName;
        feedback.Body = form.Body.Trim();
        feedback.Rating = form.Rating;
        feedback.PublicationConsent = form.PublicationConsent;
        // Every edit needs a new admin decision before it can appear publicly.
        feedback.IsPublished = false;
        feedback.ReviewedAt = null;
        feedback.ReviewedBy = null;
        feedback.SubmittedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<ClientFeedback>> ListAsync(bool publishedOnly, CancellationToken ct)
    {
        await schema.EnsureAsync(db, ct);
        var query = db.ClientFeedback.AsNoTracking();
        if (publishedOnly) query = query.Where(x => x.IsPublished && x.PublicationConsent
            && db.Users.Any(u => u.Id == x.ClientId && u.Role == "client" && u.Status == "active"));
        return await query.OrderByDescending(x => x.SubmittedAt).ToListAsync(ct);
    }

    public async Task<List<ExampleStory>> ExamplesAsync(bool publishedOnly, CancellationToken ct)
    {
        await schema.EnsureAsync(db, ct);
        return await db.ExampleStories.AsNoTracking().Where(x => !publishedOnly || x.IsPublished).OrderBy(x => x.Name).ToListAsync(ct);
    }

    public async Task<bool> ShowExampleAsync(Guid id, Guid adminId, bool publish, CancellationToken ct)
    {
        await schema.EnsureAsync(db, ct);
        return await db.ExampleStories.Where(x => x.Id == id).ExecuteUpdateAsync(update => update.SetProperty(x => x.IsPublished, publish)
            .SetProperty(x => x.ReviewedAt, DateTimeOffset.UtcNow).SetProperty(x => x.ReviewedBy, adminId), ct) == 1;
    }

    public async Task<bool> ModerateAsync(Guid id, Guid adminId, bool publish, DateTimeOffset submittedAt, CancellationToken ct)
    {
        await schema.EnsureAsync(db, ct);
        // Include the reviewed revision in the update so an unseen client edit cannot be published.
        return await db.ClientFeedback.Where(x => x.Id == id && x.SubmittedAt == submittedAt
                && (!publish || x.PublicationConsent))
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.IsPublished, publish)
                .SetProperty(x => x.ReviewedAt, DateTimeOffset.UtcNow)
                .SetProperty(x => x.ReviewedBy, adminId), ct) == 1;
    }
}
