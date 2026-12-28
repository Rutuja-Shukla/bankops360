using BankOps360.Domain.Enums;

namespace BankOps360.Domain.Entities;

/// <summary>
/// Outcome of matching one settlement record (or one internal transaction) against the
/// other side. A result with no settlement record represents a "Missing Settlement Record".
/// </summary>
public class ReconciliationResult
{
    public Guid Id { get; set; }

    public Guid ImportBatchId { get; set; }

    public Guid? SettlementRecordId { get; set; }

    public SettlementRecord? SettlementRecord { get; set; }

    public Guid? TransactionId { get; set; }

    public Transaction? Transaction { get; set; }

    public string TransactionReference { get; set; } = string.Empty;

    public ReconciliationStatus Status { get; set; }

    public decimal? InternalAmount { get; set; }

    public decimal? SettlementAmount { get; set; }

    public decimal? AmountDifference { get; set; }

    public string Currency { get; set; } = "USD";

    public string Description { get; set; } = string.Empty;

    public bool IsResolved { get; set; }

    public string? ResolutionNotes { get; set; }

    public string? ResolvedBy { get; set; }

    public DateTime? ResolvedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
