using BankOps360.Domain.Enums;

namespace BankOps360.Domain.Entities;

/// <summary>An operational exception raised against a failed or suspicious payment.</summary>
public class PaymentException
{
    public Guid Id { get; set; }

    /// <summary>Human-readable exception identifier (for example EXC-2026-0042).</summary>
    public string ExceptionCode { get; set; } = string.Empty;

    public Guid TransactionId { get; set; }

    public Transaction? Transaction { get; set; }

    public ExceptionCategory Category { get; set; }

    public ExceptionSeverity Severity { get; set; }

    public string Description { get; set; } = string.Empty;

    public string? RootCause { get; set; }

    public string? AssignedAnalystId { get; set; }

    public ApplicationUser? AssignedAnalyst { get; set; }

    public ExceptionStatus Status { get; set; }

    public string? ResolutionReason { get; set; }

    public string? ResolutionNotes { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public DateTime? ResolvedAtUtc { get; set; }

    public ICollection<ExceptionNote> Notes { get; set; } = new List<ExceptionNote>();
}
