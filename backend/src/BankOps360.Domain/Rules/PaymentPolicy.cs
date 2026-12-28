using BankOps360.Domain.Enums;

namespace BankOps360.Domain.Rules;

/// <summary>Payment lifecycle rules shared by application services and tests.</summary>
public static class PaymentPolicy
{
    /// <summary>Maximum number of simulated retries allowed for one failed payment.</summary>
    public const int MaxRetryAttempts = 3;

    private static readonly Dictionary<PaymentStatus, PaymentStatus[]> AllowedTransitions = new()
    {
        [PaymentStatus.Pending] = new[] { PaymentStatus.Completed, PaymentStatus.Failed, PaymentStatus.UnderReview, PaymentStatus.Reversed },
        [PaymentStatus.Failed] = new[] { PaymentStatus.Pending, PaymentStatus.UnderReview, PaymentStatus.Reversed },
        [PaymentStatus.UnderReview] = new[] { PaymentStatus.Completed, PaymentStatus.Failed, PaymentStatus.Reversed },
        [PaymentStatus.Completed] = new[] { PaymentStatus.Reversed },
        [PaymentStatus.Reversed] = Array.Empty<PaymentStatus>()
    };

    public static bool CanTransition(PaymentStatus from, PaymentStatus to)
        => AllowedTransitions.TryGetValue(from, out var targets) && targets.Contains(to);

    /// <summary>
    /// A payment can be retried only when it is Failed, it was not reversed and the
    /// configured retry limit has not been reached.
    /// </summary>
    public static bool IsRetryEligible(PaymentStatus status, int existingAttempts)
        => status == PaymentStatus.Failed && existingAttempts < MaxRetryAttempts;
}
