using BankOps360.Application.Interfaces;
using BankOps360.Domain.Entities;
using BankOps360.Domain.Enums;

namespace BankOps360.Application.Services;

/// <summary>
/// Deterministic payment simulator used by the retry workflow.
/// It never contacts a bank or payment gateway. The outcome depends only on the failure
/// category and the attempt number, so demos and tests are repeatable.
///
/// Rules:
///  - TechnicalFailure / ProcessingTimeout      -> succeeds on every attempt.
///  - InsufficientFunds / DuplicateTransaction /
///    SettlementMismatch                        -> fails on attempt 1, succeeds from attempt 2.
///  - InvalidBeneficiary / ComplianceReview     -> always fails (needs manual correction).
/// </summary>
public class DeterministicPaymentSimulator : IPaymentSimulator
{
    public RetrySimulationResult SimulateRetry(Transaction transaction, int attemptNumber, ExceptionCategory category)
    {
        return category switch
        {
            ExceptionCategory.InvalidBeneficiary => new RetrySimulationResult(
                false,
                "Simulated processor rejected the payment again: beneficiary details are still invalid. Manual correction is required.",
                "Invalid beneficiary details (simulated)"),

            ExceptionCategory.ComplianceReview => new RetrySimulationResult(
                false,
                "Simulated processor rejected the payment again: the compliance hold is still active.",
                "Compliance hold still active (simulated)"),

            ExceptionCategory.TechnicalFailure => new RetrySimulationResult(
                true,
                $"Simulated processor accepted the payment on retry attempt {attemptNumber} after the technical fault was cleared.",
                null),

            ExceptionCategory.ProcessingTimeout => new RetrySimulationResult(
                true,
                $"Simulated processor responded within the timeout on retry attempt {attemptNumber}.",
                null),

            ExceptionCategory.InsufficientFunds => attemptNumber >= 2
                ? new RetrySimulationResult(true, $"Simulated core banking confirmed sufficient funds on retry attempt {attemptNumber}.", null)
                : new RetrySimulationResult(false, "Simulated core banking still reports insufficient funds on retry attempt 1.", "Insufficient funds (simulated)"),

            ExceptionCategory.DuplicateTransaction => attemptNumber >= 2
                ? new RetrySimulationResult(true, $"Simulated duplicate-check service cleared the payment on retry attempt {attemptNumber}.", null)
                : new RetrySimulationResult(false, "Simulated duplicate-check service still blocks the payment on retry attempt 1.", "Duplicate transaction hold (simulated)"),

            ExceptionCategory.SettlementMismatch => attemptNumber >= 2
                ? new RetrySimulationResult(true, $"Simulated settlement window aligned on retry attempt {attemptNumber}.", null)
                : new RetrySimulationResult(false, "Simulated settlement window is still mismatched on retry attempt 1.", "Settlement mismatch (simulated)"),

            _ => attemptNumber >= 2
                ? new RetrySimulationResult(true, $"Simulated processor accepted the payment on retry attempt {attemptNumber}.", null)
                : new RetrySimulationResult(false, "Simulated processor returned a transient error on retry attempt 1.", "Transient processing error (simulated)")
        };
    }
}
