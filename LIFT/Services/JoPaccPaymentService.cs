
using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace LIFT.Services;

public class JoPaccPaymentService
{
    private readonly HttpClient _client;
    private readonly IConfiguration _configuration;

    public JoPaccPaymentService(
        HttpClient client,
        IConfiguration configuration)
    {
        _client = client;
        _configuration = configuration;
    }

    // POST /PIS/initiation
    public async Task<JsonDocument> InitiatePaymentAsync(
        object paymentData,
        CancellationToken cancellationToken = default, string? idempotencyKey = null)
    {
        var path = GetRequiredPath("JoPacc:InitiationPath");

        using var request = new HttpRequestMessage(
            HttpMethod.Post, path);

        AddSandboxHeaders(request, includeIdempotencyKey: true, idempotencyKey);

        request.Content = JsonContent.Create(paymentData);

        return await SendAsync(request, cancellationToken);
    }

    // GET /PIS/initiation/{messageId}
    public async Task<JsonDocument> GetPaymentStatusAsync(
        string messageId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(messageId))
        {
            throw new ArgumentException(
                "Message ID is required.", nameof(messageId));
        }

        var path = GetRequiredPath("JoPacc:InitiationPath");

        var url = $"{path.TrimEnd('/')}/" +
                  Uri.EscapeDataString(messageId);

        using var request = new HttpRequestMessage(
            HttpMethod.Get, url);

        AddSandboxHeaders(request, includeIdempotencyKey: false);

        return await SendAsync(request, cancellationToken);
    }

    // POST /PIS/instruction/confirmation
    public async Task<JsonDocument> ConfirmPaymentAsync(
        object confirmationData,
        CancellationToken cancellationToken = default)
    {
        var path = GetRequiredPath("JoPacc:ConfirmationPath");

        using var request = new HttpRequestMessage(
            HttpMethod.Post, path);

        AddSandboxHeaders(request, includeIdempotencyKey: true);

        request.Content = JsonContent.Create(confirmationData);

        return await SendAsync(request, cancellationToken);
    }

    private string GetRequiredPath(string key)
    {
        return _configuration[key]
            ?? throw new InvalidOperationException(
                $"Missing JoPACC configuration: {key}");
    }

    private static void AddSandboxHeaders(
        HttpRequestMessage request,
        bool includeIdempotencyKey, string? idempotencyKey = null)
    {
        request.Headers.Add(
            "x-interactions-id",
            Guid.NewGuid().ToString());

        if (includeIdempotencyKey)
        {
            request.Headers.Add(
                "x-idempotency-key",
                idempotencyKey ?? Guid.NewGuid().ToString());
        }
    }

    private async Task<JsonDocument> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        using var response = await _client.SendAsync(
            request, cancellationToken);

        var responseBody = await response.Content
            .ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"JoPACC HTTP {(int)response.StatusCode}. " +
                $"Response: {responseBody}",
                null,
                response.StatusCode);
        }

        return JsonDocument.Parse(responseBody);
    }
}
