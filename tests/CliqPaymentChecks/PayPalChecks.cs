using System.Net;
using System.Text;
using LIFT.Services;
using Microsoft.Extensions.Configuration;

static class PayPalChecks
{
    public static async Task Run()
    {
        var empty = new ConfigurationBuilder().Build();
        if (new PayPalGateway(new HttpClient(), empty).IsConfigured) throw new Exception("Missing credentials must disable PayPal.");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["PayPal:ClientId"] = "test-client", ["PayPal:ClientSecret"] = "test-secret" }).Build();
        var handler = new PayPalHandler();
        var gateway = new PayPalGateway(new HttpClient(handler) { BaseAddress = new Uri("https://api-m.sandbox.paypal.com/") }, config);
        var id = Guid.NewGuid();
        var order = await gateway.CreateOrderAsync(id, 25m, "USD", new Uri("https://lift.example/Client/PaymentReturn"), new Uri("https://lift.example/Client/PaymentCancelled"), default);
        if (order.Id != "ORDER123" || !order.ApprovalUrl.StartsWith("https://www.sandbox.paypal.com/")) throw new Exception("Approval redirect failed.");
        var captured = await gateway.CaptureOrderAsync(order.Id, id, default);
        if (captured.Amount != 25m || captured.Currency != "USD" || captured.Status != "COMPLETED" || captured.CaptureId != "CAPTURE123") throw new Exception("Capture verification failed.");
        handler.AlreadyCaptured = true;
        captured = await gateway.CaptureOrderAsync(order.Id, id, default);
        if (captured.CaptureId != "CAPTURE123" || !handler.ReadOrder) throw new Exception("Already captured recovery failed.");
        handler.BadApproval = true;
        try { await gateway.CreateOrderAsync(id, 25m, "USD", new Uri("https://lift.example/return"), new Uri("https://lift.example/cancel"), default); throw new Exception("Untrusted URL accepted."); }
        catch (InvalidDataException) { }
        Console.WriteLine("Passed PayPal checks: missing credentials, OAuth, order payload/return URL, full capture response, retry recovery, and redirect validation. No live payments.");
    }
    sealed class PayPalHandler : HttpMessageHandler
    {
        public bool AlreadyCaptured, ReadOrder, BadApproval;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/v1/oauth2/token")
            {
                if (request.Headers.Authorization?.Scheme != "Basic") throw new Exception("OAuth authorization missing.");
                return Response("{\"access_token\":\"test-token\"}");
            }
            if (request.Headers.Authorization?.ToString() != "Bearer test-token" ||
                !request.Headers.TryGetValues("Prefer", out var preferences) || !preferences.Contains("return=representation"))
                throw new Exception("Full PayPal representation or authorization missing.");
            if (path == "/v2/checkout/orders")
            {
                using var json = System.Text.Json.JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
                var root = json.RootElement;
                if (root.GetProperty("purchase_units")[0].GetProperty("amount").GetProperty("value").GetString() != "25.00" ||
                    !root.GetProperty("payment_source").GetProperty("paypal").GetProperty("experience_context").GetProperty("return_url").GetString()!.StartsWith("https://lift.example/"))
                    throw new Exception("Invalid PayPal order payload.");
                var host = BadApproval ? "evil.example" : "www.sandbox.paypal.com";
                return Response($"{{\"id\":\"ORDER123\",\"links\":[{{\"rel\":\"payer-action\",\"href\":\"https://{host}/checkoutnow?token=ORDER123\"}}]}}");
            }
            if (path.EndsWith("/capture") && AlreadyCaptured) return new(HttpStatusCode.UnprocessableEntity);
            if (request.Method == HttpMethod.Get) ReadOrder = true;
            return Response("{\"id\":\"ORDER123\",\"purchase_units\":[{\"payments\":{\"captures\":[{\"id\":\"CAPTURE123\",\"status\":\"COMPLETED\",\"amount\":{\"value\":\"25.00\",\"currency_code\":\"USD\"}}]}}]}");
        }
        static HttpResponseMessage Response(string json) => new(HttpStatusCode.OK)
        { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
