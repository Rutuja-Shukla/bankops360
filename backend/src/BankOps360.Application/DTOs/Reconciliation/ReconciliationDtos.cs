using System.ComponentModel.DataAnnotations;
using BankOps360.Application.Common;
using BankOps360.Application.DTOs.Transactions;
using BankOps360.Domain.Enums;

namespace BankOps360.Application.DTOs.Reconciliation;

/// <summary>A reconciliation result row.</summary>
public class ReconciliationResultDto
{
    public Guid Id { get; set; }
    public Guid ImportBatchId { get; set; }
    public string? ExternalReference { get; set; }
    public string? SettlementId { get; set; }
    public string TransactionReference { get; set; } = string.Empty;
    public Guid? TransactionId { get; set; }
    public Guid? SettlementRecordId { get; set; }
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

/// <summary>Detail view of a reconciliation result with linked settlement record data.</summary>
public class ReconciliationDetailDto
{
    public ReconciliationResultDto Result { get; set; } = new();
    public SettlementRecordDto? SettlementRecord { get; set; }
    public TransactionDto? Transaction { get; set; }
}

/// <summary>Settlement record as stored from a CSV import.</summary>
public class SettlementRecordDto
{
    public Guid Id { get; set; }
    public string SettlementId { get; set; } = string.Empty;
    public string ExternalReference { get; set; } = string.Empty;
    public string TransactionReference { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public DateTime SettlementDateUtc { get; set; }
    public SettlementStatus Status { get; set; }
    public string SourceSystem { get; set; } = string.Empty;
    public int SourceRowNumber { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Query parameters for GET /api/v1/reconciliation.</summary>
public class ReconciliationQuery : PagedQuery
{
    public string? Search { get; set; }
    public ReconciliationStatus? Status { get; set; }
    public bool? IsResolved { get; set; }
    public Guid? ImportBatchId { get; set; }
}

/// <summary>Request body for POST /api/v1/reconciliation/{id}/resolve.</summary>
public class ResolveReconciliationRequest
{
    [Required, MinLength(5), MaxLength(2000)]
    public string ResolutionNotes { get; set; } = string.Empty;
}

/// <summary>Summary returned after a settlement CSV import and matching run.</summary>
public class ImportResultDto
{
    public Guid BatchId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public int TotalSettlementRecords { get; set; }
    public int Matched { get; set; }
    public int AmountMismatch { get; set; }
    public int MissingInternalTransaction { get; set; }
    public int MissingSettlementRecord { get; set; }
    public int PendingReview { get; set; }
    public int TotalDiscrepancies { get; set; }
    public DateTime ImportedAtUtc { get; set; }
    public IReadOnlyList<ReconciliationResultDto> Results { get; set; } = Array.Empty<ReconciliationResultDto>();
}
