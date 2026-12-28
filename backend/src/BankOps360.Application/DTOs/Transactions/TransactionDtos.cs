using BankOps360.Application.Common;
using BankOps360.Domain.Enums;

namespace BankOps360.Application.DTOs.Transactions;

/// <summary>Transaction row used in lists.</summary>
public class TransactionDto
{
    public Guid Id { get; set; }
    public string TransactionId { get; set; } = string.Empty;
    public string ReferenceNumber { get; set; } = string.Empty;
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
    public int OpenExceptionCount { get; set; }
    public int RetryAttemptCount { get; set; }
}

/// <summary>One step in a transaction's lifecycle timeline.</summary>
public class TransactionHistoryDto
{
    public Guid Id { get; set; }
    public PaymentStatus? FromStatus { get; set; }
    public PaymentStatus ToStatus { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string ChangedBy { get; set; } = string.Empty;
    public DateTime ChangedAtUtc { get; set; }
}

/// <summary>Full transaction detail, including lifecycle history, exceptions and retry attempts.</summary>
public class TransactionDetailDto
{
    public TransactionDto Transaction { get; set; } = new();
    public IReadOnlyList<TransactionHistoryDto> History { get; set; } = Array.Empty<TransactionHistoryDto>();
    public IReadOnlyList<ExceptionSummaryDto> Exceptions { get; set; } = Array.Empty<ExceptionSummaryDto>();
    public IReadOnlyList<RetryAttemptDto> RetryAttempts { get; set; } = Array.Empty<RetryAttemptDto>();
    public bool IsRetryEligible { get; set; }
    public int RetriesRemaining { get; set; }
}

/// <summary>Compact exception information embedded in transaction and retry responses.</summary>
public class ExceptionSummaryDto
{
    public Guid Id { get; set; }
    public string ExceptionCode { get; set; } = string.Empty;
    public ExceptionCategory Category { get; set; }
    public ExceptionSeverity Severity { get; set; }
    public ExceptionStatus Status { get; set; }
    public string? AssignedAnalystName { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Query parameters for GET /api/v1/transactions.</summary>
public class TransactionQuery : PagedQuery
{
    public string? Search { get; set; }
    public PaymentStatus? Status { get; set; }
    public PaymentType? PaymentType { get; set; }
    public string? Currency { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
}

/// <summary>A recorded simulated retry attempt.</summary>
public class RetryAttemptDto
{
    public Guid Id { get; set; }
    public Guid TransactionId { get; set; }
    public string TransactionReference { get; set; } = string.Empty;
    public int AttemptNumber { get; set; }
    public RetryStatus Status { get; set; }
    public string OutcomeMessage { get; set; } = string.Empty;
    public bool IsSimulated { get; set; }
    public string RequestedBy { get; set; } = string.Empty;
    public DateTime RequestedAtUtc { get; set; }
    public DateTime CompletedAtUtc { get; set; }
}

/// <summary>Result of a retry request.</summary>
public class RetryResultDto
{
    public Guid TransactionId { get; set; }
    public string TransactionReference { get; set; } = string.Empty;
    public RetryAttemptDto Attempt { get; set; } = new();
    public PaymentStatus TransactionStatus { get; set; }
    public bool Succeeded { get; set; }
    public bool IdempotentReplay { get; set; }
    public int RetriesRemaining { get; set; }
    public string Message { get; set; } = string.Empty;
}

/// <summary>Query parameters for GET /api/v1/payment-retries.</summary>
public class RetryQuery : PagedQuery
{
    public RetryStatus? Status { get; set; }
    public string? Search { get; set; }
}
