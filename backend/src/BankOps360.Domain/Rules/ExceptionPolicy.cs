using BankOps360.Domain.Enums;

namespace BankOps360.Domain.Rules;

/// <summary>Exception investigation workflow rules.</summary>
public static class ExceptionPolicy
{
    private static readonly Dictionary<ExceptionStatus, ExceptionStatus[]> AllowedTransitions = new()
    {
        [ExceptionStatus.Open] = new[] { ExceptionStatus.Assigned, ExceptionStatus.Investigating, ExceptionStatus.Resolved, ExceptionStatus.Rejected },
        [ExceptionStatus.Assigned] = new[] { ExceptionStatus.Investigating, ExceptionStatus.Resolved, ExceptionStatus.Rejected, ExceptionStatus.Open },
        [ExceptionStatus.Investigating] = new[] { ExceptionStatus.PendingApproval, ExceptionStatus.Resolved, ExceptionStatus.Rejected },
        [ExceptionStatus.PendingApproval] = new[] { ExceptionStatus.Resolved, ExceptionStatus.Rejected, ExceptionStatus.Investigating },
        [ExceptionStatus.Resolved] = Array.Empty<ExceptionStatus>(),
        [ExceptionStatus.Rejected] = new[] { ExceptionStatus.Open }
    };

    public static readonly ExceptionStatus[] TerminalStatuses = { ExceptionStatus.Resolved, ExceptionStatus.Rejected };

    public static bool CanTransition(ExceptionStatus from, ExceptionStatus to)
        => from != to && AllowedTransitions.TryGetValue(from, out var targets) && targets.Contains(to);

    /// <summary>Open exceptions are those that still need operational work.</summary>
    public static bool IsOpen(ExceptionStatus status)
        => status is ExceptionStatus.Open or ExceptionStatus.Assigned or ExceptionStatus.Investigating or ExceptionStatus.PendingApproval;

    /// <summary>Maps a payment failure reason to the default exception category.</summary>
    public static ExceptionCategory CategoryForFailure(string? failureReason)
    {
        var reason = (failureReason ?? string.Empty).ToLowerInvariant();
        if (reason.Contains("insufficient")) return ExceptionCategory.InsufficientFunds;
        if (reason.Contains("beneficiary") || reason.Contains("account") || reason.Contains("iban")) return ExceptionCategory.InvalidBeneficiary;
        if (reason.Contains("timeout") || reason.Contains("timed out")) return ExceptionCategory.ProcessingTimeout;
        if (reason.Contains("duplicate")) return ExceptionCategory.DuplicateTransaction;
        if (reason.Contains("settlement")) return ExceptionCategory.SettlementMismatch;
        if (reason.Contains("compliance") || reason.Contains("sanction") || reason.Contains("review")) return ExceptionCategory.ComplianceReview;
        return ExceptionCategory.TechnicalFailure;
    }

    /// <summary>Default severity for a category. Compliance and settlement issues are treated as high risk.</summary>
    public static ExceptionSeverity SeverityForCategory(ExceptionCategory category) => category switch
    {
        ExceptionCategory.ComplianceReview => ExceptionSeverity.Critical,
        ExceptionCategory.DuplicateTransaction => ExceptionSeverity.High,
        ExceptionCategory.SettlementMismatch => ExceptionSeverity.High,
        ExceptionCategory.TechnicalFailure => ExceptionSeverity.High,
        ExceptionCategory.ProcessingTimeout => ExceptionSeverity.Medium,
        ExceptionCategory.InvalidBeneficiary => ExceptionSeverity.Medium,
        _ => ExceptionSeverity.Low
    };
}
