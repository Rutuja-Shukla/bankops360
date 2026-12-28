using BankOps360.Domain.Enums;

namespace BankOps360.Domain.Entities;

/// <summary>
/// A synthetic payment transaction. All account references are fake customer references,
/// never real account numbers.
/// </summary>
public class Transaction
{
    public Guid Id { get; set; }

    /// <summary>Human-readable transaction identifier shown in the UI (for example TXN-2026-000123).</summary>
    public string TransactionId { get; set; } = string.Empty;

    /// <summary>Unique payment reference number used for settlement matching.</summary>
    public string ReferenceNumber { get; set; } = string.Empty;

    /// <summary>Synthetic customer reference (for example CUST-004821).</summary>
    public string CustomerReference { get; set; } = string.Empty;

    public PaymentType PaymentType { get; set; }

    public string SourceAccountReference { get; set; } = string.Empty;

    public string DestinationAccountReference { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public string Currency { get; set; } = "USD";

    public DateTime TransactionDateUtc { get; set; }

    public PaymentChannel PaymentChannel { get; set; }

    public PaymentStatus Status { get; set; }

    public string? FailureReason { get; set; }

    public string? ProcessingReference { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public ICollection<TransactionStatusHistory> StatusHistory { get; set; } = new List<TransactionStatusHistory>();

    public ICollection<PaymentException> Exceptions { get; set; } = new List<PaymentException>();

    public ICollection<PaymentRetryAttempt> RetryAttempts { get; set; } = new List<PaymentRetryAttempt>();

    public ICollection<ReconciliationResult> ReconciliationResults { get; set; } = new List<ReconciliationResult>();
}
