namespace LIFT.Models;

public sealed class BillingInvoice
{
    public Guid Id { get; set; }
    public Guid PaymentId { get; set; }
    public Guid ClientId { get; set; }
    public string Number { get; set; } = "";
    public string ClientName { get; set; } = "";
    public string ClientEmail { get; set; } = "";
    public string PlanName { get; set; } = "";
    public string Provider { get; set; } = "";
    public string TransactionReference { get; set; } = "";
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public bool IsSandbox { get; set; } = true;
    public DateTimeOffset IssuedAt { get; set; }
}

public sealed class BillingEmail
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public Guid? InvoiceId { get; set; }
    public string Recipient { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
    public bool PdfAttached { get; set; }
}

public sealed class BillingInvoicePdf
{
    public Guid InvoiceId { get; set; }
    public byte[] Content { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed record ClientPaymentRow(Guid Id, DateTimeOffset CreatedAt, decimal Amount, string Currency,
    string Provider, string Status, string PlanName, Guid? InvoiceId, string? InvoiceNumber,
    DateTimeOffset? EmailSentAt, string? TransactionReference, DateTimeOffset? CompletedAt);
public sealed record SubscriptionHistoryRow(Guid Id, string PlanName, string PlanCode, string Status,
    DateTimeOffset StartsAt, DateTimeOffset? EndsAt, decimal Price, string Currency);
public sealed record MembershipDuration(int Months, int Days);
public sealed record ClientBillingVm(IReadOnlyList<ClientPaymentRow> Payments, int Page, bool HasMore,
    IReadOnlyList<SubscriptionHistoryRow> Subscriptions, int SubscriptionPage, bool HasMoreSubscriptions,
    int PaidDays, decimal ApproximatePaidMonths, int SuccessfulPayments,
    IReadOnlyDictionary<string, decimal> PaidTotals, DateTimeOffset AsOf);

public sealed class SpecialistEarning
{
    public Guid Id { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid SpecialistId { get; set; }
    public string SpecialistRole { get; set; } = "";
    public decimal SharePercent { get; set; } = 35m;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public DateTimeOffset EarnedAt { get; set; }
}

public sealed record SpecialistEarningRow(string InvoiceNumber, string PlanName, DateTimeOffset EarnedAt,
    decimal PaymentAmount, decimal SharePercent, decimal Amount, string Currency, bool IsSandbox,
    Guid ClientId, string ClientName);
public sealed record EarningsGroup(string Label, string Currency, int Payments, decimal Amount);
public sealed record EarningsClient(Guid Id, string Name);
public sealed record SpecialistEarningsVm(IReadOnlyList<SpecialistEarningRow> Entries,
    IReadOnlyDictionary<string, decimal> Totals, int Page, bool HasMore,
    IReadOnlyList<EarningsGroup> Monthly, IReadOnlyList<EarningsGroup> ByClient,
    IReadOnlyList<EarningsClient> Clients, string? Month, Guid? ClientId);

public sealed record AdminFinanceRow(Guid PaymentId, Guid SubscriptionId, DateTimeOffset PaidAt,
    string ClientName, string PlanName, decimal Amount, string Currency, string Provider,
    string? InvoiceNumber, decimal SpecialistShares, decimal? SiteShare, string AllocationDetails);
public sealed record AdminFinanceTotal(string Currency, int Payments, decimal Collected,
    decimal SpecialistShares, decimal SiteShare, decimal Unallocated);
public sealed record AdminFinanceVm(IReadOnlyList<AdminFinanceRow> Entries,
    IReadOnlyList<AdminFinanceTotal> Totals, IReadOnlyList<AdminFinanceTotal> AllTimeTotals,
    string? Month, int Page, bool HasMore);
