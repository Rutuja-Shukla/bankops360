using BankOps360.Domain.Enums;

namespace BankOps360.Domain.Entities;

/// <summary>
/// An external settlement record, normally supplied by a clearing or settlement
/// source system (synthetic data in this portfolio project).
/// </summary>
public class SettlementRecord
{
    public Guid Id { get; set; }

    /// <summary>Settlement identifier from the source file.</summary>
    public string SettlementId { get; set; } = string.Empty;

    /// <summary>External reference supplied by the settlement source.</summary>
    public string ExternalReference { get; set; } = string.Empty;

    /// <summary>Reference number that should match an internal transaction.</summary>
    public string TransactionReference { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public string Currency { get; set; } = "USD";

    public DateTime SettlementDateUtc { get; set; }

    public SettlementStatus Status { get; set; }

    public string SourceSystem { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Groups all records that came from one CSV import.</summary>
    public Guid ImportBatchId { get; set; }

    /// <summary>Row number in the uploaded CSV, for traceability.</summary>
    public int SourceRowNumber { get; set; }

    public ICollection<ReconciliationResult> ReconciliationResults { get; set; } = new List<ReconciliationResult>();
}
