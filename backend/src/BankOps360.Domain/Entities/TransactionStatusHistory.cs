using BankOps360.Domain.Enums;

namespace BankOps360.Domain.Entities;

/// <summary>One immutable step in a payment's lifecycle (status transition).</summary>
public class TransactionStatusHistory
{
    public Guid Id { get; set; }

    public Guid TransactionId { get; set; }

    public Transaction? Transaction { get; set; }

    public PaymentStatus? FromStatus { get; set; }

    public PaymentStatus ToStatus { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string ChangedBy { get; set; } = string.Empty;

    public DateTime ChangedAtUtc { get; set; }
}
