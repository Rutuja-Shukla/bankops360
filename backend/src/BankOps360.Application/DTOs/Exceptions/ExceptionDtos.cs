using System.ComponentModel.DataAnnotations;
using BankOps360.Application.Common;
using BankOps360.Application.DTOs.Transactions;
using BankOps360.Domain.Enums;

namespace BankOps360.Application.DTOs.Exceptions;

/// <summary>Exception row used in lists.</summary>
public class ExceptionDto
{
    public Guid Id { get; set; }
    public string ExceptionCode { get; set; } = string.Empty;
    public Guid TransactionId { get; set; }
    public string TransactionReference { get; set; } = string.Empty;
    public PaymentType PaymentType { get; set; }
    public decimal TransactionAmount { get; set; }
    public string TransactionCurrency { get; set; } = "USD";
    public PaymentStatus TransactionStatus { get; set; }
    public ExceptionCategory Category { get; set; }
    public ExceptionSeverity Severity { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? RootCause { get; set; }
    public string? AssignedAnalystId { get; set; }
    public string? AssignedAnalystName { get; set; }
    public ExceptionStatus Status { get; set; }
    public string? ResolutionReason { get; set; }
    public string? ResolutionNotes { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public int NoteCount { get; set; }
}

/// <summary>An investigation note.</summary>
public class ExceptionNoteDto
{
    public Guid Id { get; set; }
    public string AuthorId { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>An audit-log entry shown in the exception history timeline.</summary>
public class ExceptionAuditDto
{
    public Guid Id { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? PreviousValue { get; set; }
    public string? NewValue { get; set; }
    public string PerformedBy { get; set; } = string.Empty;
    public DateTime TimestampUtc { get; set; }
    public string Description { get; set; } = string.Empty;
}

/// <summary>Full exception detail with the related transaction, notes and history.</summary>
public class ExceptionDetailDto
{
    public ExceptionDto Exception { get; set; } = new();
    public TransactionDto Transaction { get; set; } = new();
    public IReadOnlyList<ExceptionNoteDto> Notes { get; set; } = Array.Empty<ExceptionNoteDto>();
    public IReadOnlyList<ExceptionAuditDto> History { get; set; } = Array.Empty<ExceptionAuditDto>();
    public IReadOnlyList<string> AllowedNextStatuses { get; set; } = Array.Empty<string>();
}

/// <summary>Query parameters for GET /api/v1/exceptions.</summary>
public class ExceptionQuery : PagedQuery
{
    public string? Search { get; set; }
    public ExceptionStatus? Status { get; set; }
    public ExceptionCategory? Category { get; set; }
    public ExceptionSeverity? Severity { get; set; }
    public string? AssignedAnalystId { get; set; }
    public bool? OpenOnly { get; set; }
}

/// <summary>Request body for POST /api/v1/exceptions.</summary>
public class CreateExceptionRequest
{
    [Required]
    public Guid TransactionId { get; set; }

    [Required]
    public ExceptionCategory Category { get; set; }

    [Required]
    public ExceptionSeverity Severity { get; set; }

    [Required, MinLength(5), MaxLength(1000)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? RootCause { get; set; }
}

/// <summary>Request body for PUT /api/v1/exceptions/{id}/assign.</summary>
public class AssignExceptionRequest
{
    [Required]
    public string AnalystId { get; set; } = string.Empty;
}

/// <summary>Request body for PUT /api/v1/exceptions/{id}/severity.</summary>
public class UpdateExceptionSeverityRequest
{
    [Required]
    public ExceptionSeverity Severity { get; set; }
}

/// <summary>Request body for PUT /api/v1/exceptions/{id}/status.</summary>
public class UpdateExceptionStatusRequest
{
    [Required]
    public ExceptionStatus Status { get; set; }

    [MaxLength(1000)]
    public string? Note { get; set; }
}

/// <summary>Request body for POST /api/v1/exceptions/{id}/notes.</summary>
public class AddExceptionNoteRequest
{
    [Required, MinLength(2), MaxLength(2000)]
    public string Note { get; set; } = string.Empty;
}

/// <summary>Request body for POST /api/v1/exceptions/{id}/resolve.</summary>
public class ResolveExceptionRequest
{
    [Required, MinLength(3), MaxLength(200)]
    public string ResolutionReason { get; set; } = string.Empty;

    [Required, MinLength(5), MaxLength(2000)]
    public string ResolutionNotes { get; set; } = string.Empty;
}
