using System.Data;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed record PlanWorkflowResult(bool Success, string? Error = null, Guid? RequestId = null);

// Phase 2 foundation. Controllers/generation/review are connected in phases 3–5.
public sealed class PlanWorkflowService(LiftDbContext db, PlanWorkflowGate gate, TimeProvider clock)
{
    internal async Task<PlanWorkflowResult> CompleteGenerationInTransactionAsync(PlanRequest request, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null || request.IsLegacy || request.Status != PlanRequestStatus.Generating)
            return new(false, "Request is not generating in a transaction.");
        if (await gate.ValidateDraftAsync(request, ct) is { } error) return new(false, error);
        Transition(request, PlanRequestStatus.PendingReview, null, "generation-result");
        await db.SaveChangesAsync(ct);
        return new(true, RequestId: request.Id);
    }
    public Task<PlanWorkflowResult> CompleteGenerationAsync(Guid requestId, byte[] expectedVersion, bool succeeded, CancellationToken ct = default)
        => GuardAsync(() => CompleteGenerationCoreAsync(requestId, expectedVersion, succeeded, ct));

    private async Task<PlanWorkflowResult> CompleteGenerationCoreAsync(Guid requestId, byte[] expectedVersion, bool succeeded, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var request = await db.PlanRequests.SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (request is null || request.IsLegacy || request.Status != PlanRequestStatus.Generating || !Matches(request, expectedVersion))
            return new(false, "Request changed or is no longer generating.");
        if (succeeded && await gate.ValidateDraftAsync(request, ct) is { } error) return new(false, error);
        Transition(request, succeeded ? PlanRequestStatus.PendingReview : PlanRequestStatus.GenerationFailed, null, "generation-result");
        return await CommitAsync(tx, request.Id, ct);
    }

    public Task<PlanWorkflowResult> MarkReadyAsync(Guid requestId, byte[] expectedVersion, CancellationToken ct = default)
        => GuardAsync(() => MarkReadyCoreAsync(requestId, expectedVersion, ct));

    private async Task<PlanWorkflowResult> MarkReadyCoreAsync(Guid requestId, byte[] expectedVersion, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var request = await db.PlanRequests.SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (request is null || request.Status != PlanRequestStatus.PendingReview || !Matches(request, expectedVersion))
            return new(false, "Request changed or is not awaiting review.");
        if (await gate.ValidateAsync(request, ct) is { } error) return new(false, error);
        Transition(request, PlanRequestStatus.Ready, null, "ready");
        return await CommitAsync(tx, request.Id, ct);
    }

    public Task<PlanWorkflowResult> AcceptAsync(Guid clientId, Guid requestId, byte[] expectedVersion, CancellationToken ct = default)
        => GuardAsync(() => AcceptCoreAsync(clientId, requestId, expectedVersion, ct));

    private async Task<PlanWorkflowResult> AcceptCoreAsync(Guid clientId, Guid requestId, byte[] expectedVersion, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var request = await db.PlanRequests.SingleOrDefaultAsync(x => x.Id == requestId && x.ClientId == clientId, ct);
        if (request is null) return new(false, "Request not found.");
        var alreadyActive = await db.PlanActivations.AnyAsync(x => x.RequestId == requestId && x.ClientId == clientId &&
            x.ActiveTo == null && !x.IsLegacy && x.AcceptedAt != null, ct);
        if (alreadyActive && request.Status == PlanRequestStatus.Active) return new(true, RequestId: request.Id);
        if (request.Status != PlanRequestStatus.Ready || !Matches(request, expectedVersion))
            return new(false, "Request changed or is not ready for acceptance.");
        if (await db.PlanRequests.AnyAsync(x => x.ClientId == clientId && x.CreatedAt > request.CreatedAt &&
                x.Status != PlanRequestStatus.Cancelled && x.Status != PlanRequestStatus.Rejected &&
                x.Status != PlanRequestStatus.Superseded && x.Status != PlanRequestStatus.GenerationFailed, ct))
            return new(false, "A newer request exists.");
        if (await gate.ValidateAsync(request, ct) is { } error) return new(false, error);
        var now = clock.GetUtcNow();
        var previous = await db.PlanActivations.SingleOrDefaultAsync(x => x.ClientId == clientId && x.ActiveTo == null, ct);
        if (previous is not null)
        {
            previous.ActiveTo = now;
            var oldRequest = await db.PlanRequests.SingleAsync(x => x.Id == previous.RequestId, ct);
            Transition(oldRequest, PlanRequestStatus.Superseded, null, "superseded:" + request.Id);
            // Close the unique filtered slot BEFORE inserting its replacement, within this transaction.
            await db.SaveChangesAsync(ct);
        }
        Transition(request, PlanRequestStatus.Active, clientId, "accept");
        db.PlanActivations.Add(new PlanActivation { Id = Guid.NewGuid(), ClientId = clientId,
            RequestId = request.Id, AcceptedAt = now, ActiveFrom = now });
        // PublishedAt is historical publication metadata; old rows are never cleared or rewritten.
        var planIds = await db.PlanRequestComponents.Where(x => x.RequestId == request.Id).Select(x => x.PlanVersionId).ToArrayAsync(ct);
        foreach (var plan in await db.PlanVersions.Where(x => planIds.Contains(x.Id)).ToListAsync(ct))
            plan.PublishedAt ??= now;
        var recipients = await db.SpecialistAssignments.Where(x => x.ClientId == clientId && x.SubscriptionId == request.SubscriptionId && x.Status == "active")
            .Select(x => x.SpecialistId).ToListAsync(ct);
        recipients.Add(clientId);
        foreach (var recipient in recipients.Distinct()) db.Notifications.Add(new LiftNotification { Id = Guid.NewGuid(), UserId = recipient,
            Type = "plan_activated", Title = "Plan accepted and activated", Body = "The client accepted the approved plan. The new version is now active.",
            TargetUrl = recipient == clientId ? "/Client/AiAssistant#plan-request-" + request.Id :
                "/" + (await db.Users.Where(x => x.Id == recipient).Select(x => x.Role).SingleAsync(ct) == "coach" ? "Coach" : "Nutritionist") + "/Client/" + clientId,
            CreatedAt = now });
        return await CommitAsync(tx, request.Id, ct);
    }

    public Task<PlanWorkflowResult> CancelAsync(Guid clientId, Guid requestId, byte[] expectedVersion, CancellationToken ct = default)
        => GuardAsync(() => CancelCoreAsync(clientId, requestId, expectedVersion, ct));

    private async Task<PlanWorkflowResult> CancelCoreAsync(Guid clientId, Guid requestId, byte[] expectedVersion, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var request = await db.PlanRequests.SingleOrDefaultAsync(x => x.Id == requestId && x.ClientId == clientId, ct);
        if (request is null) return new(false, "Request not found.");
        if (request.IsLegacy || await db.PlanActivations.AnyAsync(x => x.RequestId == requestId, ct))
            return new(false, "An activated request cannot be cancelled.");
        if (request.Status == PlanRequestStatus.Cancelled) return new(true, RequestId: requestId);
        if (!Matches(request, expectedVersion) || !PlanWorkflowPolicy.CanTransition(request.Status, PlanRequestStatus.Cancelled, "client"))
            return new(false, "Request changed or cannot be cancelled.");
        Transition(request, PlanRequestStatus.Cancelled, clientId, "cancel");
        return await CommitAsync(tx, request.Id, ct);
    }

    private static bool Matches(PlanRequest request, byte[] expected) => expected.Length > 0 && request.Version.SequenceEqual(expected);

    private void Transition(PlanRequest request, string to, Guid? actor, string operation)
    {
        var role = actor is null ? "system" : "client";
        if (!PlanWorkflowPolicy.CanTransition(request.Status, to, role)) throw new InvalidOperationException("Invalid workflow transition.");
        db.PlanWorkflowEvents.Add(new PlanWorkflowEvent { Id = Guid.NewGuid(), RequestId = request.Id,
            ActorId = actor, FromStatus = request.Status, ToStatus = to, OperationKey = operation, OccurredAt = clock.GetUtcNow() });
        request.Status = to; request.UpdatedAt = clock.GetUtcNow();
    }

    private async Task<PlanWorkflowResult> CommitAsync(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction tx, Guid id, CancellationToken ct)
    {
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new(true, RequestId: id);
    }

    private async Task<PlanWorkflowResult> GuardAsync(Func<Task<PlanWorkflowResult>> action)
    {
        try { return await action(); }
        catch (Exception error) when (PlanWorkflowConflict.IsConcurrency(error))
        {
            db.ChangeTracker.Clear();
            return new(false, "The request changed concurrently. Reload it before trying again.");
        }
    }
}
