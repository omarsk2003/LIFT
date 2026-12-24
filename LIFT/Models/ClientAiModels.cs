using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

public sealed record ClientAiMessageVm(string Role, string Body, DateTimeOffset CreatedAt, Guid? PdfId = null,
    string? DemonstrationTag = null);
public sealed record ClientAiThreadVm(Guid Id, string Title, DateTimeOffset CreatedAt);
public sealed class ClientAiVm
{
    public List<ClientAiThreadVm> Conversations { get; set; } = [];
    public bool Entitled { get; set; }
    public bool PaidPlan { get; set; }
    public int? ChatMessagesRemaining { get; set; }
    public int FreeReplyLimit { get; set; }
    public bool ProfileReady { get; set; }
    public Guid? ConversationId { get; set; }
    public List<ClientAiMessageVm> Messages { get; set; } = [];
    public List<AiAnalysisRun> Analyses { get; set; } = [];
    public List<AiPlanGeneration> Generations { get; set; } = [];
    public ClientAiWorkflowState Workflow { get; set; } = new();
    public List<ClientFoodEntry> FoodToday { get; set; } = [];
    public List<ClientWorkoutEntry> WorkoutToday { get; set; } = [];
    public List<PlanRequest> PlanRequests { get; set; } = [];
}

public sealed class ClientAiChatForm : IValidatableObject
{
    public Guid? ConversationId { get; set; }
    [StringLength(2000)] public string? Message { get; set; }
    public IFormFile? Attachment { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Message) && Attachment is null)
            yield return new ValidationResult("Write a message or attach a file.", [nameof(Message)]);
    }
}

public class ClientAiContextBase
{
    [StringLength(2000)] public string Context { get; set; } = "";
}

public sealed class ClientAiPlanForm : ClientAiContextBase
{
    [Required, RegularExpression("workout|nutrition")] public string PlanType { get; set; } = "";
}

public sealed record ClientAiResult(bool Success, string? Error, Guid? ConversationId = null);
