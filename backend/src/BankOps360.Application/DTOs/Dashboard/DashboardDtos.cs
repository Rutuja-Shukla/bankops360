using BankOps360.Domain.Enums;

namespace BankOps360.Application.DTOs.Dashboard;

/// <summary>Headline metrics and small lists shown on the executive dashboard.</summary>
public class DashboardSummaryDto
{
    public int TotalTransactions { get; set; }
    public decimal TotalTransactionValue { get; set; }
    public int CompletedTransactions { get; set; }
    public int PendingTransactions { get; set; }
    public int FailedTransactions { get; set; }
    public int UnderReviewTransactions { get; set; }
    public int ReversedTransactions { get; set; }
    public int OpenExceptions { get; set; }
    public int ResolvedExceptions { get; set; }
    public int ReconciliationDiscrepancies { get; set; }
    public int UnresolvedReconciliationDiscrepancies { get; set; }
    public decimal PaymentSuccessRate { get; set; }
    public DateTime GeneratedAtUtc { get; set; }
    public IReadOnlyList<RecentFailedPaymentDto> RecentFailedPayments { get; set; } = Array.Empty<RecentFailedPaymentDto>();
    public IReadOnlyList<HighPriorityExceptionDto> HighPriorityExceptions { get; set; } = Array.Empty<HighPriorityExceptionDto>();
    public ReconciliationSummaryDto Reconciliation { get; set; } = new();
}

public class RecentFailedPaymentDto
{
    public Guid Id { get; set; }
    public string TransactionId { get; set; } = string.Empty;
    public string ReferenceNumber { get; set; } = string.Empty;
    public PaymentType PaymentType { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public string? FailureReason { get; set; }
    public DateTime TransactionDateUtc { get; set; }
}

public class HighPriorityExceptionDto
{
    public Guid Id { get; set; }
    public string ExceptionCode { get; set; } = string.Empty;
    public string TransactionReference { get; set; } = string.Empty;
    public ExceptionCategory Category { get; set; }
    public ExceptionSeverity Severity { get; set; }
    public ExceptionStatus Status { get; set; }
    public string? AssignedAnalystName { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class ReconciliationSummaryDto
{
    public int TotalResults { get; set; }
    public int Matched { get; set; }
    public int AmountMismatch { get; set; }
    public int MissingInternalTransaction { get; set; }
    public int MissingSettlementRecord { get; set; }
    public int PendingReview { get; set; }
    public int Resolved { get; set; }
}

/// <summary>One day in the transaction volume / value trend.</summary>
public class TransactionTrendPointDto
{
    public DateTime Date { get; set; }
    public int TransactionCount { get; set; }
    public decimal TotalValue { get; set; }
    public int CompletedCount { get; set; }
    public int FailedCount { get; set; }
    public int PendingCount { get; set; }
}

/// <summary>Status distribution and daily trend data used by dashboard charts.</summary>
public class TransactionTrendsDto
{
    public IReadOnlyList<TransactionTrendPointDto> Daily { get; set; } = Array.Empty<TransactionTrendPointDto>();
    public IReadOnlyList<StatusCountDto> StatusDistribution { get; set; } = Array.Empty<StatusCountDto>();
}

public class StatusCountDto
{
    public string Label { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal TotalValue { get; set; }
}

/// <summary>Exception counts grouped by category, severity and status.</summary>
public class ExceptionBreakdownDto
{
    public IReadOnlyList<ExceptionCategoryCountDto> ByCategory { get; set; } = Array.Empty<ExceptionCategoryCountDto>();
    public IReadOnlyList<ExceptionSeverityCountDto> BySeverity { get; set; } = Array.Empty<ExceptionSeverityCountDto>();
    public IReadOnlyList<ExceptionStatusCountDto> ByStatus { get; set; } = Array.Empty<ExceptionStatusCountDto>();
}

public class ExceptionCategoryCountDto
{
    public ExceptionCategory Category { get; set; }
    public int Total { get; set; }
    public int Open { get; set; }
    public int Resolved { get; set; }
}

public class ExceptionSeverityCountDto
{
    public ExceptionSeverity Severity { get; set; }
    public int Open { get; set; }
}

public class ExceptionStatusCountDto
{
    public ExceptionStatus Status { get; set; }
    public int Count { get; set; }
}
