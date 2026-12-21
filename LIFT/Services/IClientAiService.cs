using LIFT.Models;

namespace LIFT.Services;

public interface IClientAiService
{
    Task<ClientAiResult> CancelPlanRequestAsync(Guid clientId, ClientPlanCancelForm form, CancellationToken ct);
    Task<ClientAiVm> GetAsync(Guid clientId, CancellationToken ct, Guid? conversationId = null, bool newChat = false);
    Task<ClientAiResult> ChatAsync(Guid clientId, ClientAiChatForm form, CancellationToken ct, Func<string, Task>? onDelta = null);
    Task<ClientAiResult> ConfirmWorkflowAsync(Guid clientId, ClientAiConfirmForm form, CancellationToken ct);
    Task<ClientAiResult> AnalyzeAsync(Guid clientId, CancellationToken ct, string? context = null);
    Task<ClientAiResult> GeneratePlanAsync(Guid clientId, ClientAiPlanForm form, CancellationToken ct);
}
