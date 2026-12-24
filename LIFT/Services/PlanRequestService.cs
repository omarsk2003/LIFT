using System.Data;
using System.Text.Json;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class PlanRequestService(LiftDbContext db, PlanWorkflowAccess access, TimeProvider clock)
{
    // Called only by the future explicit "Confirm data and request plan" action, never by GET/chat rendering.
    public async Task<PlanWorkflowResult> ConfirmAndCreateAsync(Guid clientId, string operationKey,
        Guid? replacesRequestId = null, string period = "weekly", CancellationToken ct = default, PlanGenerationInputs? generationInputs = null)
    {
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                try { return await CreateCoreAsync(clientId, operationKey, replacesRequestId, period, ct, generationInputs); }
                catch (Exception error) when (attempt < 3 && PlanWorkflowConflict.IsDeadlock(error))
                {
                    // Only retry the rolled-back, idempotent creation transaction. No model call happens here.
                    db.ChangeTracker.Clear();
                    await Task.Delay(25 * (attempt + 1) + Random.Shared.Next(25), ct);
                }
            }
        }
        catch (Exception error) when (PlanWorkflowConflict.IsConcurrency(error))
        {
            db.ChangeTracker.Clear();
            return new(false, "The request changed concurrently. Reload before retrying.");
        }
    }

    private async Task<PlanWorkflowResult> CreateCoreAsync(Guid clientId, string operationKey, Guid? replacesRequestId, string period, CancellationToken ct, PlanGenerationInputs? generationInputs)
    {
        if (string.IsNullOrWhiteSpace(operationKey) || operationKey.Length > 100 || operationKey.Any(c => c > 127))
            return new(false, "Invalid operation key.");
        if (period is not ("daily" or "weekly")) return new(false, "Invalid plan period.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        // Acquire an update range lock before reading an absent operation key, avoiding shared-to-exclusive
        // lock conversion deadlocks when independent new clients insert into the same index gap.
        var existing = await db.PlanRequests.FromSqlInterpolated(
                $"SELECT * FROM dbo.PlanRequests WITH (UPDLOCK,HOLDLOCK) WHERE ClientId={clientId} AND OperationKey={operationKey}")
            .AsNoTracking().SingleOrDefaultAsync(ct);
        if (existing is not null) return existing.PreviousRequestId == replacesRequestId && existing.Period == period && !existing.IsLegacy
            ? new(true, RequestId: existing.Id) : new(false, "Operation key was already used for a different request.");
        var entitlement = await access.GetAsync(clientId, ct);
        if (entitlement is null) return new(false, "An active subscription and all required specialist assignments are needed.");
        var profile = await db.ClientProfiles.AsNoTracking().SingleAsync(x => x.UserId == clientId, ct);
        if (profile.ProfileCompletedAt is null || string.IsNullOrWhiteSpace(profile.Goal) ||
            string.IsNullOrWhiteSpace(profile.FitnessLevel) || string.IsNullOrWhiteSpace(profile.ActivityLevel))
            return new(false, "Complete your profile before confirming it.");
        if (entitlement.Domains.Contains("workout") && (profile.HealthLimitationsStatus is not ("none" or "has") ||
                profile.HealthLimitationsStatus == "has" && string.IsNullOrWhiteSpace(profile.InjuryDetails)))
            return new(false, "Clarify movement limitations before confirming your profile.");
        if (entitlement.Domains.Contains("nutrition") && (profile.FoodAllergyStatus is not ("none" or "has") ||
                profile.FoodAllergyStatus == "has" && string.IsNullOrWhiteSpace(profile.FoodAllergies)))
            return new(false, "Clarify food allergies before confirming your profile.");
        var openStatuses = new[] { PlanRequestStatus.Generating, PlanRequestStatus.PendingReview,
            PlanRequestStatus.AwaitingInformation, PlanRequestStatus.ChangesRequired, PlanRequestStatus.Ready };
        var open = await db.PlanRequests.Where(x => x.ClientId == clientId && !x.IsLegacy && openStatuses.Contains(x.Status)).ToListAsync(ct);
        if (open.Any(x => x.Id != replacesRequestId)) return new(false, "An open request must be explicitly replaced first.");
        var previous = replacesRequestId is null ? null : await db.PlanRequests.SingleOrDefaultAsync(x =>
            x.Id == replacesRequestId && x.ClientId == clientId, ct);
        if (replacesRequestId is not null && previous is null) return new(false, "Previous request not found.");
        var previousHasActivation = previous is not null && await db.PlanActivations.AnyAsync(x => x.RequestId == previous.Id && x.ActiveTo == null, ct);
        var days = await db.ClientTrainingDays.AsNoTracking().Where(x => x.ClientId == clientId).Select(x => x.DayOfWeek).ToArrayAsync(ct);
        if (generationInputs is not null && (generationInputs.PlanCode != entitlement.PlanCode || generationInputs.Period != period ||
                !await PlanGenerationInputPolicy.IsCurrentAsync(db, generationInputs, profile, days, clock, ct)))
            return new(false, "Generation inputs changed. Review and confirm your updated data.");
        var now = clock.GetUtcNow();
        var confirmation = new PlanProfileConfirmation { Id = Guid.NewGuid(), ClientId = clientId,
            ProfileRevision = profile.ProfileRevision, ConfirmedAt = now,
            SnapshotJson = JsonSerializer.Serialize(new { SchemaVersion = 2, Profile = profile, TrainingDays = days.Order().ToArray(), GenerationInputs = generationInputs }),
            WorkoutContextJson = PlanWorkflowSnapshots.ProfileContext(profile, days, "workout"),
            NutritionContextJson = PlanWorkflowSnapshots.ProfileContext(profile, days, "nutrition") };
        var request = new PlanRequest { Id = Guid.NewGuid(), ClientId = clientId, ProfileConfirmationId = confirmation.Id,
            SubscriptionId = entitlement.SubscriptionId, PlanCode = entitlement.PlanCode, Period = period, OperationKey = operationKey,
            RequiresWorkout = entitlement.Domains.Contains("workout"), RequiresNutrition = entitlement.Domains.Contains("nutrition"),
            PreviousRequestId = replacesRequestId, CreatedAt = now, UpdatedAt = now };
        db.PlanProfileConfirmations.Add(confirmation); db.PlanRequests.Add(request);
        if (replacesRequestId is not null)
        {
            var change = await db.PlanChangeRequests.Where(x => x.RequestId == replacesRequestId && x.ClientId == clientId && x.ReplacementRequestId == null)
                .OrderByDescending(x => x.RequestedAt).FirstOrDefaultAsync(ct);
            if (change is not null) change.ReplacementRequestId = request.Id;
        }
        db.PlanWorkflowEvents.Add(new PlanWorkflowEvent { Id = Guid.NewGuid(), RequestId = request.Id, ActorId = clientId,
            FromStatus = "", ToStatus = request.Status, OperationKey = "create", OccurredAt = now });
        if (previous is not null && !previousHasActivation &&
            PlanWorkflowPolicy.CanTransition(previous.Status, PlanRequestStatus.Superseded, "system"))
        {
            db.PlanWorkflowEvents.Add(new PlanWorkflowEvent { Id = Guid.NewGuid(), RequestId = previous.Id,
                ActorId = clientId, FromStatus = previous.Status, ToStatus = PlanRequestStatus.Superseded,
                OperationKey = "replace:" + request.Id, OccurredAt = now });
            previous.Status = PlanRequestStatus.Superseded; previous.UpdatedAt = now;
        }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new(true, RequestId: request.Id);
    }
}
