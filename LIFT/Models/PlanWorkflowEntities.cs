namespace LIFT.Models;

public static class PlanRequestStatus
{
    public const string Generating = "generating", GenerationFailed = "generation_failed",
        PendingReview = "pending_review", AwaitingInformation = "awaiting_information",
        ChangesRequired = "changes_required", Ready = "ready_for_acceptance", Active = "active",
        NeedsReview = "needs_review", Rejected = "rejected", Cancelled = "cancelled", Superseded = "superseded";
    public static readonly string[] All = [Generating, GenerationFailed, PendingReview, AwaitingInformation,
        ChangesRequired, Ready, Active, NeedsReview, Rejected, Cancelled, Superseded];
}

public sealed class PlanProfileConfirmation
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public int ProfileRevision { get; set; }
    public string SnapshotJson { get; set; } = "";
    public string WorkoutContextJson { get; set; } = "";
    public string NutritionContextJson { get; set; } = "";
    public DateTimeOffset ConfirmedAt { get; set; }
}

public sealed class PlanRequest
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public Guid? ProfileConfirmationId { get; set; }
    public Guid? SubscriptionId { get; set; }
    public Guid? PreviousRequestId { get; set; }
    public string PlanCode { get; set; } = "";
    public string? Period { get; set; }
    public bool RequiresWorkout { get; set; }
    public bool RequiresNutrition { get; set; }
    public string Status { get; set; } = PlanRequestStatus.Generating;
    public string OperationKey { get; set; } = "";
    public bool IsLegacy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public byte[] Version { get; set; } = [];
}

public sealed class PlanRequestComponent
{
    public Guid RequestId { get; set; }
    public Guid ClientId { get; set; }
    public string Domain { get; set; } = "";
    public Guid PlanVersionId { get; set; }
    // Exact immutable validation inputs. Editing the plan or relevant profile invalidates these.
    public string ContentJson { get; set; } = "";
    public string ProfileContextJson { get; set; } = "";
    public DateTimeOffset? ValidatedAt { get; set; }
    public Guid? ApprovalId { get; set; }
    public byte[] Version { get; set; } = [];
}

public sealed class PlanReviewDecision
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public Guid PlanVersionId { get; set; }
    public string Domain { get; set; } = "";
    public Guid SpecialistId { get; set; }
    public string Decision { get; set; } = "";
    public string Reason { get; set; } = "";
    public string ContentJson { get; set; } = "";
    public string ProfileContextJson { get; set; } = "";
    public DateTimeOffset DecidedAt { get; set; }
}

public sealed class PlanActivation
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public Guid RequestId { get; set; }
    // Legacy import NEVER fabricates customer acceptance.
    public DateTimeOffset? AcceptedAt { get; set; }
    public bool IsLegacy { get; set; }
    public DateTimeOffset ActiveFrom { get; set; }
    public DateTimeOffset? ActiveTo { get; set; }
}

public sealed class PlanChangeRequest
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public Guid RequestId { get; set; }
    public Guid? ReplacementRequestId { get; set; }
    public string Scope { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTimeOffset RequestedAt { get; set; }
}

public sealed class PlanWorkflowEvent
{
    public Guid Id { get; set; }
    public Guid RequestId { get; set; }
    public Guid? ActorId { get; set; }
    public string FromStatus { get; set; } = "";
    public string ToStatus { get; set; } = "";
    public string OperationKey { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
}
