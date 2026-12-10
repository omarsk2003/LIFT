using System.Net;
using System.Text;
using System.Text.Json;
using LIFT.Services;
using Microsoft.Extensions.Configuration;

var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
{ ["JoPacc:InitiationPath"] = "/PIS/initiation" }).Build();
var handler = new FakeGateway();
var gateway = new JoPaccPaymentService(new HttpClient(handler) { BaseAddress = new Uri("https://sandbox.example/") }, config);
using (var result = await gateway.InitiatePaymentAsync(new { amount = 7.09m, currency = "JOD" }, default, "payment-123"))
    Check(result.RootElement.GetProperty("messageId").GetString() == "message-123", "Initiation response");
Check(handler.Method == HttpMethod.Post && handler.Path == "/PIS/initiation", "Initiation route");
Check(handler.Key == "payment-123" && handler.Interaction, "Stable idempotency and interaction headers");
using (var body = JsonDocument.Parse(handler.Body!))
    Check(body.RootElement.GetProperty("currency").GetString() == "JOD", "JSON payload");
using (await gateway.GetPaymentStatusAsync("message-123")) { }
Check(handler.Method == HttpMethod.Get && handler.Path == "/PIS/initiation/message-123", "Status route");
Check(handler.Key is null && handler.Interaction, "Status headers");
handler.Fail = true;
try { using var result = await gateway.GetPaymentStatusAsync("message-123"); throw new Exception("Expected failure"); }
catch (HttpRequestException ex) { Check(ex.StatusCode == HttpStatusCode.BadGateway, "Gateway error propagation"); }
Console.WriteLine("Passed 7 CliQ gateway checks; no external requests or payments made.");
await PayPalChecks.Run();
static void Check(bool condition, string name) { if (!condition) throw new Exception(name); }
sealed class FakeGateway : HttpMessageHandler
{
    public HttpMethod? Method; public string? Path, Key, Body; public bool Interaction, Fail;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Method = request.Method; Path = request.RequestUri!.AbsolutePath;
        Key = request.Headers.TryGetValues("x-idempotency-key", out var keys) ? keys.Single() : null;
        Interaction = request.Headers.Contains("x-interactions-id");
        Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
        return new(Fail ? HttpStatusCode.BadGateway : HttpStatusCode.OK)
        { Content = new StringContent("{\"messageId\":\"message-123\",\"totalResult\":\"ACCEPTED\"}", Encoding.UTF8, "application/json") };
    }
}
