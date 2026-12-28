using BankOps360.Domain.Entities;
using BankOps360.Domain.Enums;
using BankOps360.Domain.Exceptions;

namespace BankOps360.Domain.Rules;

/// <summary>Applies validated payment status changes and records them in the status history.</summary>
public static class PaymentLifecycle
{
    /// <summary>
    /// Changes the transaction status only when <see cref="PaymentPolicy.CanTransition"/> allows it,
    /// appends a status history row and updates the last-updated timestamp.
    /// </summary>
    /// <returns>The new history row. The caller must add it to the DbContext when the transaction is already tracked.</returns>
    public static TransactionStatusHistory ApplyTransition(Transaction transaction, PaymentStatus toStatus, string reason, string changedBy, DateTime atUtc)
    {
        if (!PaymentPolicy.CanTransition(transaction.Status, toStatus))
        {
            throw new InvalidStateTransitionException(transaction.Status, toStatus);
        }

        var history = new TransactionStatusHistory
        {
            Id = Guid.NewGuid(),
            TransactionId = transaction.Id,
            FromStatus = transaction.Status,
            ToStatus = toStatus,
            Reason = reason,
            ChangedBy = changedBy,
            ChangedAtUtc = atUtc
        };

        transaction.Status = toStatus;
        transaction.UpdatedAtUtc = atUtc;
        if (transaction.StatusHistory is ICollection<TransactionStatusHistory> list)
        {
            list.Add(history);
        }

        return history;
    }
}
