using LIFT.Models;

namespace LIFT.Services;

public static class PlanWorkflowPolicy
{
    public static string[] Domains(string planCode) => planCode switch
    {
        "ai_coach" => ["workout"], "ai_nutritionist" => ["nutrition"],
        "premium" => ["workout", "nutrition"], _ => []
    };

    public static string Role(string domain) => domain switch
    {
        "workout" => "coach", "nutrition" => "nutritionist", _ => throw new ArgumentException("Unknown plan domain.")
    };

    // Only application use cases invoke system transitions; browser input must never supply an actor role.
    public static bool CanTransition(string from, string to, string actor) => (from, to, actor) switch
    {
        ("generating", "pending_review" or "generation_failed", "system") => true,
        ("pending_review", "ready_for_acceptance", "system") => true,
        ("pending_review", "awaiting_information" or "changes_required" or "rejected", "specialist") => true,
        ("awaiting_information", "pending_review", "client") => true,
        ("awaiting_information" or "changes_required", "pending_review", "specialist") => true,
        ("ready_for_acceptance", "active", "client") => true,
        ("ready_for_acceptance", "changes_required", "client") => true,
        ("active", "superseded", "system") => true,
        ("generating" or "pending_review" or "awaiting_information" or "changes_required" or "ready_for_acceptance" or "active", "needs_review", "system") => true,
        ("generating" or "pending_review" or "awaiting_information" or "changes_required" or "ready_for_acceptance" or "generation_failed" or "needs_review", "cancelled", "client") => true,
        ("generating" or "pending_review" or "awaiting_information" or "changes_required" or "ready_for_acceptance" or "generation_failed" or "needs_review", "superseded", "system") => true,
        _ => false
    };

    public static bool IsCurrentApproval(PlanRequestComponent component, PlanReviewDecision? approval,
        string currentContent, string currentProfileContext) => component.ValidatedAt is not null &&
        component.ContentJson == currentContent && component.ProfileContextJson == currentProfileContext &&
        approval is { Decision: "approve" } && component.ApprovalId == approval.Id &&
        approval.ClientId == component.ClientId && approval.PlanVersionId == component.PlanVersionId &&
        approval.Domain == component.Domain && approval.ContentJson == currentContent &&
        approval.ProfileContextJson == currentProfileContext;
}
