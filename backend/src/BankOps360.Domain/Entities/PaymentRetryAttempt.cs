using BankOps360.Domain.Enums;

namespace BankOps360.Domain.Entities;

/// <summary>
/// A single simulated retry of a failed payment. The combination of TransactionId and
/// IdempotencyKey is unique, which prevents duplicate retry operations.
/// </summary>
public class PaymentRetryAttempt
{
    public Guid Id { get; set; }

    public Guid TransactionId { get; set; }

    public Transaction? Transaction { get; set; }

    public int AttemptNumber { get; set; }

    public string IdempotencyKey { get; set; } = string.Empty;

    public RetryStatus Status { get; set; }

    public string OutcomeMessage { get; set; } = string.Empty;

    public bool IsSimulated { get; set; } = true;

    public string RequestedBy { get; set; } = string.Empty;

    public DateTime RequestedAtUtc { get; set; }

    public DateTime CompletedAtUtc { get; set; }
}
