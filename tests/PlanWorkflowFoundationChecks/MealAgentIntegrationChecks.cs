using System.Text.Json;
using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;

internal static class MealAgentIntegrationChecks
{
    public static async Task Run(LiftDbContext db, Guid client, Action<bool, string> check)
    {
        var fake = new Model();
        var environment = new TestEnvironment();
        var agent = new ClientMealAgent(fake, new ClientKnowledge(Path.Combine(environment.ContentRootPath, "App_Data", "Knowledge")));
        var workflow = new ClientAiWorkflow(db, fake, new ClientAiWorkflowSchema(environment), TimeProvider.System,
            NullLogger<ClientAiWorkflow>.Instance, null!, agent);
        var profile = await db.ClientProfiles.AsNoTracking().SingleAsync(x => x.UserId == client);
        var model = new AiModel { ModelKey = "meal-agent-fixture", DisplayName = "Meal agent fixture", Purpose = "chat", IsActive = false };
        var conversation = new AiConversation { Id = Guid.NewGuid(), ClientId = client, CreatedAt = DateTimeOffset.UtcNow };
        var other = new AiConversation { Id = Guid.NewGuid(), ClientId = client, CreatedAt = DateTimeOffset.UtcNow };
        db.AiModels.Add(model); db.AiConversations.AddRange(conversation, other); await db.SaveChangesAsync();
        ClientAiRoute Route(string intent = "food_log") => new() { Intent = intent, PlanType = "", Period = "", Sex = "",
            HealthyAdult = "", MealText = "", Portion = "", InScope = true, NeedsWeb = false, NeedsLocation = false,
            SearchQuery = "", Context = "nutrition" };
        Task<string?> Chat(string text, string intent = "food_log", Guid? thread = null) => workflow.HandleAsync(client,
            profile, model, text, default, decision: Route(intent), conversationId: thread ?? conversation.Id);
        async Task<ClientAiConfirmForm> Form()
        {
            var state = await workflow.GetAsync(client, default);
            return new() { DraftId = state.DraftId!.Value, ConversationId = conversation.Id };
        }
        async Task Tamper(Action<ClientAiWorkflowState> edit)
        {
            var row = await db.ClientAiSessions.SingleAsync(x => x.ClientId == client);
            var state = await workflow.GetAsync(client, default);
            edit(state); row.StateJson = JsonSerializer.Serialize(state); await db.SaveChangesAsync();
        }
        var initialCount = await db.ClientFoodEntries.CountAsync(x => x.ClientId == client);
        fake.Set("clarify");
        await Chat("I ate chicken");
        var pending = await workflow.GetAsync(client, default);
        check(pending.MealAgentAwaitingDetails && pending.DraftId is null, "meal agent persists clarification without a saveable draft");
        fake.Set("read_day", "prepare_meal");
        await Chat("one piece; log without numbers");
        pending = await workflow.GetAsync(client, default);
        check(pending.Food!.Description.Contains("I ate chicken") && pending.Food.Description.Contains("one piece") &&
            pending.MealAgentConversationId == conversation.Id, "meal agent resumes literal clarification in the same conversation");
        check(await db.ClientFoodEntries.CountAsync(x => x.ClientId == client) == initialCount,
            "meal agent preview creates no food entry before confirmation");
        var form = await Form();
        var choiceBalance = await workflow.DailyNutritionSummaryAsync(client, true, default);
        check(choiceBalance.Contains("المسجل") && (await workflow.GetAsync(client, default)).DraftId == form.DraftId &&
            await db.ClientFoodEntries.CountAsync(x => x.ClientId == client) == initialCount,
            "future-food context reads approved balance without replacing the pending log or recording food");
        var cross = new ClientAiConfirmForm { DraftId = form.DraftId, ConversationId = other.Id };
        check(!(await workflow.ConfirmAsync(client, cross, default)).Success, "meal agent rejects confirmation from another conversation");
        form.Protein = 30; form.Carbs = 50; form.Fat = 10;
        check((await workflow.ConfirmAsync(client, form, default)).Success, "meal agent confirmation reuses existing label validation and saves");
        var saved = await db.ClientFoodEntries.AsNoTracking().SingleAsync(x => x.Id == form.DraftId);
        check(saved.ClientId == client && saved.Calories == 410, "meal agent saved ID is the single-use draft key and label energy uses server math");
        check(!(await workflow.ConfirmAsync(client, form, default)).Success &&
            await db.ClientFoodEntries.CountAsync(x => x.ClientId == client) == initialCount + 1,
            "meal agent confirmation replay cannot duplicate food");
        var reply = await db.AiMessages.Where(x => x.ConversationId == conversation.Id && x.ModelName == "meal_agent_saved")
            .Select(x => x.Body).SingleAsync();
        check(reply.Contains("Meal save verified") && reply.Contains("1840"),
            "meal agent re-reads persisted food and reports remaining against accepted targets");

        fake.Set("read_day", "prepare_meal");
        await Chat("I ate one apple; log without numbers");
        form = await Form();
        var draft = await workflow.GetAsync(client, default);
        check(!draft.Food!.Description.Contains("chicken"), "new eaten-food report does not merge the previous meal");
        fake.Set("read_day", "summary");
        await Chat("How much remains?", "daily_summary", other.Id);
        check((await workflow.GetAsync(client, default)).DraftId == form.DraftId,
            "read-only summary in another conversation preserves pending food draft");
        form.Cancel = true;
        check((await workflow.ConfirmAsync(client, form, default)).Success &&
            !(await workflow.GetAsync(client, default)).MealAgentAwaitingDetails,
            "meal agent cancel clears draft and continuation state without saving food");

        foreach (var change in new Action<ClientAiWorkflowState>[] {
            s => s.Day = s.Day.AddDays(-1), s => s.ProfileRevision--,
            s => s.BasePlanId = Guid.NewGuid(), s => s.UpdatedAt = DateTimeOffset.UtcNow.AddHours(-2) })
        {
            fake.Set("read_day", "prepare_meal");
            await Chat("I ate one apple; log without numbers");
            form = await Form(); await Tamper(change);
            check(!(await workflow.ConfirmAsync(client, form, default)).Success, "meal agent rejects stale day, profile, plan or expired confirmation");
        }
        fake.Set("read_day", "prepare_meal");
        await Chat("I ate one apple; log without numbers");
        check((await workflow.ConfirmAsync(client, await Form(), default)).Success, "meal agent supports saving explicitly unquantified intake");
        fake.Set("read_day", "summary");
        reply = await Chat("remaining?", "daily_summary");
        check(reply!.Contains("incomplete") && !reply.Contains("remaining against recorded"),
            "saved unknown nutrition blocks a misleading remaining allowance");
    }

    private sealed class Model : IOllamaClient
    {
        private Queue<string> actions = new();
        public void Set(params string[] tools) => actions = new(tools);
        public Task<string> ChatAsync(string model, IReadOnlyList<OllamaChatMessage> messages, object? format,
            int maxTokens, CancellationToken cancellationToken, int contextTokens = 4096) =>
            Task.FromResult(JsonSerializer.Serialize(new { tool = actions.Dequeue(), query = "",
                question = "How much did you eat?", items = Array.Empty<object>() }));
    }
    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "LIFT";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = Path.GetFullPath("LIFT");
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
