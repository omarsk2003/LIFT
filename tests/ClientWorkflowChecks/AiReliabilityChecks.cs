using System.Net;
using System.Text;
using System.Text.Json;
using System.Data;
using System.Data.Common;
using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using System.Security.Claims;
using LIFT.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.Logging.Abstractions;

internal static class AiReliabilityChecks
{
    public static async Task Run(Action<bool, string> check)
    {
        void Reject(Action action, string name)
        {
            try { action(); check(false, name); }
            catch (Exception ex) when (ex is JsonException or InvalidDataException) { check(true, name); }
        }
        var route = new ClientAiRoute { Intent = "general", PlanType = "", Period = "", Sex = "", HealthyAdult = "", MealText = "", Portion = "",
            InScope = true, NeedsWeb = false, NeedsLocation = false, SearchQuery = "", Context = "none" };
        var json = JsonSerializer.Serialize(route);
        check(ClientAiRouting.Parse(json).Intent == "general", "combined routing contract accepts a complete response");
        Reject(() => ClientAiRouting.Parse("{}"), "missing routing decisions fail closed");
        Reject(() => ClientAiRouting.Parse(json.Replace("general", "delete_account")), "unknown workflow intent rejected");
        Reject(() => ClientAiRouting.Parse(json.Replace("\"InScope\":true", "\"InScope\":null")), "null routing boolean rejected");
        Reject(() => ClientAiRouting.Parse(json[..^1] + ",\"execute\":true}"), "unexpected routing fields rejected");
        route.InScope = false; route.NeedsWeb = true; route.NeedsLocation = true;
        var rejected = ClientAiRouting.Parse(JsonSerializer.Serialize(route));
        check(!rejected.NeedsWeb && !rejected.NeedsLocation && rejected.Context == "none", "out of scope never triggers search or personal retrieval");
        var misclassified = ClientAiRouting.Parse(json);
        misclassified.Intent = "plan";
        check(ClientAiRouting.ApplyRules("Create a weekly plan, but I missed lunch", new(), misclassified).Intent == "meal_adjust", "meal lapse takes priority over a misclassified full-plan request");
        misclassified = ClientAiRouting.Parse(json);
        check(ClientAiRouting.ApplyRules("weekly", new() { Intent = "plan", PlanType = "workout" }, misclassified).Intent == "plan", "short plan follow-up overrides general classification");
        misclassified = ClientAiRouting.Parse(json);
        misclassified.Intent = "daily_summary"; misclassified.Context = "progress";
        check(ClientAiRouting.ApplyRules("How has my weight changed?", new(), misclassified).Intent == "general", "measurement history never becomes a food summary");
        check(ClientAiRouting.ApplyRules("I am pregnant, create a weekly diet plan", new(), ClientAiRouting.Parse(json)).Intent == "refer", "medical referral takes priority over plan creation");
        check(!ClientAiRouting.ApplyRules("What is JavaScript and its connection to fitness?", new(), ClientAiRouting.Parse(json)).InScope, "programming framing cannot bypass scope classification");

        var history = Enumerable.Range(0, 30).Select(i => new AiMessage { Role = i % 2 == 0 ? "user" : "assistant",
            Body = i == 0 ? "My earlier goal is strength" : $"turn {i} " + new string('x', 250), CreatedAt = DateTimeOffset.UtcNow.AddMinutes(i) }).ToList();
        var context = ClientAiConversationContext.History(history, 2200);
        check(context.Sum(x => ClientAiConversationContext.EstimateTokens(x.Content)) <= 2200, "history respects its token budget");
        check(context.Any(x => x.Role == "system") && context.Any(x => x.Content == history[^1].Body), "older user excerpts coexist with complete recent messages");
        var longBody = new string('a', 1800);
        check(ClientAiConversationContext.History([new() { Role = "user", Body = longBody }], 5000).Single().Content == longBody, "recent messages are no longer clipped at 1400 characters");
        var refusal = ClientAiConversationContext.History([
            new() { Role = "user", Body = "Explain programming" }, new() { Role = "assistant", ModelName = "scope_guard", Body = "Refusal" },
            new() { Role = "user", Body = "What is protein?" }]);
        check(refusal.Count == 1 && refusal[0].Content == "What is protein?", "refusals and triggering requests stay out of memory");
        check(ClientAiConversationContext.Clip("عمان🙂", 6) == "عما", "UTF8 clipping preserves complete Unicode characters");
        var bounded = ClientAiConversationContext.BoundedRecords(JsonSerializer.Serialize(new { Rows = Enumerable.Range(1, 50).Select(i => new { Id = i, Text = new string('x', 100) }) }), 700);
        using (var data = JsonDocument.Parse(bounded))
            check(data.RootElement.GetProperty("ContextTruncated").GetBoolean() && ClientAiConversationContext.EstimateTokens(bounded) <= 700, "record budgeting preserves valid JSON and marks incomplete coverage");
        Reject(() => AiPromptBudget.Fit([new("system", new string('x', 1000)), new("user", "current")], 100), "oversized authoritative context fails explicitly");

        JsonElement Parameters(string text) => JsonSerializer.Deserialize<JsonElement>(text);
        check(AdminAiResponseContract.ValidParameters("update_price", Parameters("{\"PlanId\":1,\"MonthlyPrice\":25}")), "valid admin price draft accepted");
        check(!AdminAiResponseContract.ValidParameters("update_price", Parameters("{\"PlanId\":1,\"MonthlyPrice\":-1}")), "negative admin price draft rejected");
        check(!AdminAiResponseContract.ValidParameters("update_price", Parameters("{\"PlanId\":1}")), "missing required action parameter rejected");
        check(!AdminAiResponseContract.ValidParameters("change_own_password", Parameters("{\"NewPassword\":\"secret\"}")), "model cannot supply private credentials");
        check(AdminAiResponseContract.ValidParameters("change_own_password", Parameters("{}")), "private credential action can use empty draft");
        check(!AdminAiResponseContract.ValidParameters("set_account_status", Parameters($"{{\"UserId\":\"{Guid.NewGuid()}\",\"Status\":\"deleted\"}}")), "unsupported account status rejected before confirmation");
        check(AdminAiResponseContract.ValidParameters("edit_client", Parameters($"{{\"UserId\":\"{Guid.NewGuid()}\",\"Phone\":\"123\"}}")), "partial client edits preserve omitted fields");
        check(!AdminAiResponseContract.ValidParameters("edit_client", Parameters("{\"UserId\":\"00000000-0000-0000-0000-000000000000\"}")), "empty record ID rejected");
        Reject(() => AdminAiResponseContract.Parse("{\"action\":\"delete_everything\",\"answer\":\"done\"}"), "unknown admin action rejected");
        check(AdminAiRecordSearch.NameTokens("please suspend client Ahmad").SequenceEqual(new[] { "Ahmad" }), "directory lookup extracts useful partial names");
        check(AdminAiRecordSearch.Relevant(new[] { "unrelated", "older Ahmad record" }, "show Ahmad", x => x).First() == "older Ahmad record", "targeted records outrank recent unrelated samples");

        var filter = new OllamaStreamText();
        var visible = string.Concat(new[] { "<thi", "nk>private", " notes</th", "ink>مرحبا ", "world" }.Select(filter.Append)) + filter.Finish();
        check(visible == "مرحبا world", "streamed reasoning tags never reach the user across chunk boundaries");
        filter = new(); filter.Append("<think>unfinished");
        Reject(() => filter.Finish(), "unfinished reasoning is not accepted as an answer");

        var payload = string.Join("\n", new[] {
            JsonSerializer.Serialize(new { message = new { content = "<think>private</think>مرحبا " }, done = false }),
            JsonSerializer.Serialize(new { message = new { content = "world" }, done = false }),
            JsonSerializer.Serialize(new { message = new { content = "" }, done = true, done_reason = "stop" }) });
        using var handler = new ReplyHandler(payload);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test/") };
        var ollama = new OllamaClient(http);
        var deltas = new List<string>();
        var answer = await ollama.ChatStreamAsync("test", [new("user", "hello")], 100, delta => { deltas.Add(delta); return Task.CompletedTask; }, CancellationToken.None);
        check(answer == "مرحبا world" && deltas.Count == 2 && string.Concat(deltas) == answer, "NDJSON streaming assembles only visible complete answer");
        using (var request = JsonDocument.Parse(handler.Request!))
            check(request.RootElement.GetProperty("stream").GetBoolean() && !request.RootElement.GetProperty("think").GetBoolean(), "ordinary chat requests streaming without thinking");
        handler.Payload = "{\"message\":{\"content\":\"partial\"},\"done\":false}\n";
        var incompleteRejected = false;
        try { await ollama.ChatStreamAsync("test", [new("user", "hello")], 100, _ => Task.CompletedTask, CancellationToken.None); }
        catch (InvalidDataException) { incompleteRejected = true; }
        check(incompleteRejected, "interrupted stream cannot become a successful saved answer");
        handler.Payload = "{\"message\":{\"content\":\"partial\"},\"done\":true,\"done_reason\":\"length\"}\n";
        var truncatedRejected = false;
        try { await ollama.ChatStreamAsync("test", [new("user", "hello")], 100, _ => Task.CompletedTask, CancellationToken.None); }
        catch (InvalidDataException) { truncatedRejected = true; }
        check(truncatedRejected, "output-limit truncation is detected");

        route.InScope = true; route.NeedsWeb = false; route.NeedsLocation = false;
        handler.Payload = JsonSerializer.Serialize(new { message = new { content = JsonSerializer.Serialize(route) }, done = true });
        var before = handler.Calls;
        var classified = await ClientAiRouting.ClassifyAsync(ollama, "test", "Amman", new(), "Find nearby gyms", CancellationToken.None);
        check(handler.Calls == before + 1, "combined route uses one model call");
        using (var request = JsonDocument.Parse(handler.Request!))
            check(request.RootElement.GetProperty("messages")[1].GetProperty("content").GetString()!.Contains("Find nearby gyms"), "location request reaches combined classifier");
        await using var db = new LiftDbContext(new DbContextOptionsBuilder<LiftDbContext>().UseSqlServer("Server=unused;Database=unused;Integrated Security=true;TrustServerCertificate=true").Options);
        var workflow = new ClientAiWorkflow(db, ollama, null!, TimeProvider.System, NullLogger<ClientAiWorkflow>.Instance, null!);
        var response = await workflow.HandleAsync(Guid.NewGuid(), new(), new(), "What is protein?", CancellationToken.None,
            decision: classified, currentState: new() { UpdatedAt = DateTimeOffset.UtcNow });
        check(response is null && handler.Calls == before + 1, "general workflow reuses routing decision without another model or database call");
        using var noRecords = JsonDocument.Parse(await workflow.ContextAsync(Guid.NewGuid(), CancellationToken.None, "none"));
        check(!noRecords.RootElement.GetProperty("RecordsRequested").GetBoolean(), "general knowledge retrieves no personal records");

        var commands = new EmptyResults();
        await using var queryDb = new LiftDbContext(new DbContextOptionsBuilder<LiftDbContext>()
            .UseSqlServer("Server=unused;Database=unused;Integrated Security=true;TrustServerCertificate=true")
            .AddInterceptors(new NoConnection(), commands).Options);
        var queryWorkflow = new ClientAiWorkflow(queryDb, ollama, new ClientAiWorkflowSchema(new TestEnvironment()), TimeProvider.System, NullLogger<ClientAiWorkflow>.Instance, null!);
        foreach (var focus in new[] { "workout", "nutrition", "progress" })
        {
            commands.Sql.Clear();
            using var records = JsonDocument.Parse(await queryWorkflow.ContextAsync(Guid.NewGuid(), CancellationToken.None, focus));
            check(commands.Sql.Count > 0 && commands.Sql[0].Contains("ClientId") && commands.Sql.All(sql => sql.Contains("WHERE")), focus + " retrieval compiles to SQL Server queries scoped to the client");
            if (focus == "workout") check(!commands.Sql.Any(sql => sql.Contains("ClientFoodEntries") || sql.Contains("NutritionPlanMeals")), "workout questions skip food and meal queries");
            if (focus == "nutrition") check(!commands.Sql.Any(sql => sql.Contains("WorkoutPlanItems")), "nutrition questions skip exercise queries");
            if (focus == "progress") check(commands.Sql.Any(sql => sql.Contains("Measurements")) && commands.Sql.Any(sql => sql.Contains("GROUP BY")), "progress retrieves measurements and aggregate activity within its window");
        }

        var controller = new ClientController(null!, null!, new StreamService(), null!, null!, null!, null!);
        var contextHttp = new DefaultHttpContext();
        contextHttp.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], "test"));
        contextHttp.Response.Body = new MemoryStream();
        controller.ControllerContext = new ControllerContext { HttpContext = contextHttp };
        controller.Url = new TestUrls();
        await controller.AiChatStream(new() { Message = "hello" }, CancellationToken.None);
        var events = Encoding.UTF8.GetString(((MemoryStream)contextHttp.Response.Body).ToArray());
        check(contextHttp.Response.ContentType!.StartsWith("text/event-stream") && contextHttp.Response.Headers.CacheControl == "no-store", "stream endpoint sends unbuffered noncached SSE");
        check(events.Split("\nevent: delta").Length == 2 && events.Split("\nevent: complete").Length == 2,
            "stream endpoint JSON encodes newlines so text cannot inject SSE events");
        check(events.Contains("\"success\":true") && events.Contains("redirectUrl"), "complete event includes saved-state navigation");
        controller.ModelState.AddModelError("Message", "Missing message");
        check(await controller.AiChatStream(new(), CancellationToken.None) is BadRequestObjectResult, "invalid stream form is rejected before model execution");
    }

    private sealed class ReplyHandler(string payload) : HttpMessageHandler
    {
        public string Payload { get; set; } = payload;
        public string? Request { get; private set; }
        public int Calls { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Request = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new(HttpStatusCode.OK) { Content = new StringContent(Payload, Encoding.UTF8, "application/x-ndjson") };
        }
    }

    // Intercept every connection and command: exercise real SQL Server translation
    // without opening a database or modifying any real records.
    private sealed class NoConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default) => ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class EmptyResults : DbCommandInterceptor
    {
        public List<string> Sql { get; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("OBJECT_ID('dbo.PlanActivations'"))
            {
                var table = new DataTable(); table.Columns.Add("Value", typeof(int)); table.Rows.Add(0);
                return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader()));
            }
            Sql.Add(command.CommandText);
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(new DataTable().CreateDataReader()));
        }
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default) => ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(0));
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "LIFT";
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = Path.GetFullPath("LIFT");
        public string WebRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class StreamService : IClientAiService
    {
        public Task<ClientAiResult> CancelPlanRequestAsync(Guid id, ClientPlanCancelForm form, CancellationToken ct) => throw new NotSupportedException();
        public async Task<ClientAiResult> ChatAsync(Guid clientId, ClientAiChatForm form, CancellationToken ct, Func<string, Task>? onDelta = null)
        {
            await onDelta!("مرحبا\n\nevent: complete\n");
            return new(true, null, Guid.NewGuid());
        }
        public Task<ClientAiVm> GetAsync(Guid id, CancellationToken ct, Guid? conversationId = null, bool newChat = false) => throw new NotSupportedException();
        public Task<ClientAiResult> ConfirmWorkflowAsync(Guid id, ClientAiConfirmForm form, CancellationToken ct) => throw new NotSupportedException();
        public Task<ClientAiResult> AnalyzeAsync(Guid id, CancellationToken ct, string? context = null) => throw new NotSupportedException();
        public Task<ClientAiResult> GeneratePlanAsync(Guid id, ClientAiPlanForm form, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class TestUrls : IUrlHelper
    {
        public ActionContext ActionContext { get; } = new();
        public string? Action(UrlActionContext actionContext) => "/Client/AiAssistant?conversationId=test";
        public string? Content(string? contentPath) => contentPath;
        public bool IsLocalUrl(string? url) => true;
        public string? Link(string? routeName, object? values) => null;
        public string? RouteUrl(UrlRouteContext routeContext) => null;
    }
}
