using System.Text.Json;
using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

// The supplied JoPACC example exposes initiation/status only, not verified settlement.
public sealed class CliqCheckoutService(LiftDbContext db, JoPaccPaymentService gateway,
    IConfiguration configuration, IWebHostEnvironment environment, ILogger<CliqCheckoutService> logger)
{
    public bool IsConfigured => environment.IsDevelopment() &&
        configuration["JoPacc:Environment"] == "Sandbox" &&
        !string.IsNullOrWhiteSpace(configuration["JoPacc:InitiationPath"]) &&
        configuration.GetValue<decimal>("JoPacc:SandboxUsdToJodRate") > 0;

    public async Task<CheckoutStartResult> StartAsync(Guid clientId, int planId, decimal usdAmount,
        Dictionary<string, Guid> choices, CancellationToken ct)
    {
        if (!IsConfigured) return new(false, "CliQ Sandbox is unavailable.", null);
        var amount = decimal.Round(usdAmount * configuration.GetValue<decimal>("JoPacc:SandboxUsdToJodRate"), 3,
            MidpointRounding.AwayFromZero);
        if (amount <= 0) return new(false, "The CliQ amount is too small.", null);
        var now = DateTimeOffset.UtcNow;
        var subscription = new Subscription { Id = Guid.NewGuid(), ClientId = clientId, PlanId = planId,
            Status = "pending", PriceAtStart = amount, Currency = "JOD", StartsAt = now };
        var payment = new LiftPayment { Id = Guid.NewGuid(), SubscriptionId = subscription.Id,
            Provider = "cliq", Amount = amount, Currency = "JOD", Status = "pending", CreatedAt = now };
        db.Subscriptions.Add(subscription);
        db.Payments.Add(payment);
        foreach (var (role, id) in choices) db.SubscriptionSpecialistSelections.Add(new()
        { SubscriptionId = subscription.Id, SpecialistRole = role, SpecialistId = id, SelectedAt = now });
        await db.SaveChangesAsync(ct);
        try
        {
            using var result = await gateway.InitiatePaymentAsync(new
            {
                groupHeader = new { batchBooking = "true", numberOfTrx = "1", paymentMethod = "DOMESTIC.CLIQ",
                    totalTrxAmount = new { amount, currency = "JOD" }, batchPurpose = "PIS.IPS.Initiation.ecom" },
                instructionsInfo = new[] { new { trxAmount = new { amount, currency = "JOD" },
                    identifications = new { endToEnd = "LIFT-" + payment.Id.ToString("N") },
                    remittanceInformation = new { unstructured = new[] { "LIFT sandbox subscription" } } } }
            }, ct, payment.Id.ToString());
            var root = result.RootElement;
            if (!root.TryGetProperty("messageId", out var message) || message.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(message.GetString()) || message.GetString()!.Length > 200)
                throw new InvalidDataException("Missing JoPACC message ID.");
            payment.ProviderPaymentId = message.GetString();
            subscription.ExternalBillingId = payment.ProviderPaymentId;
            await db.SaveChangesAsync(ct);
            return new(true, null, "/Cliq/Payment/" + payment.Id);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidDataException or TaskCanceledException)
        {
            logger.LogWarning("CliQ initiation could not be confirmed for {PaymentId} ({ErrorType})", payment.Id, ex.GetType().Name);
            // An interrupted request may have reached the provider. Never retry it automatically.
            return new(false, "CliQ initiation could not be confirmed. Contact support before retrying. Reference: " + payment.Id, null);
        }
    }

    public async Task<CliqPaymentVm?> GetAsync(Guid clientId, Guid id, bool refresh, CancellationToken ct)
    {
        var payment = await (from p in db.Payments join s in db.Subscriptions on p.SubscriptionId equals s.Id
            where p.Id == id && s.ClientId == clientId && p.Provider == "cliq" select p).AsNoTracking().SingleOrDefaultAsync(ct);
        if (payment is null) return null;
        var status = "Request submitted; settlement is not verified.";
        if (refresh && IsConfigured && payment.ProviderPaymentId is not null)
        {
            try
            {
                using var result = await gateway.GetPaymentStatusAsync(payment.ProviderPaymentId, ct);
                if (result.RootElement.TryGetProperty("totalResult", out var value) && value.ValueKind == JsonValueKind.String)
                    status = value.GetString() ?? "Unknown";
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
            { status = "Status is temporarily unavailable. Settlement is not verified."; }
        }
        return new(payment.Id, payment.Amount, payment.Currency, payment.ProviderPaymentId, status);
    }
}
