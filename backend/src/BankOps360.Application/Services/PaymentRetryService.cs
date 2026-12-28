using BankOps360.Application.Common;
using BankOps360.Application.DTOs.Transactions;
using BankOps360.Application.Interfaces;
using BankOps360.Application.Mappings;
using BankOps360.Domain.Entities;
using BankOps360.Domain.Enums;
using BankOps360.Domain.Exceptions;
using BankOps360.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace BankOps360.Application.Services;

/// <summary>
/// Simulated payment retry workflow with eligibility checks, idempotency keys,
/// attempt limits, transaction safety and audit logging.
/// </summary>
public class PaymentRetryService : IPaymentRetryService
{
    private readonly IApplicationDbContext _db;
    private readonly IPaymentSimulator _simulator;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _currentUser;
    private readonly IExceptionManagementService _exceptions;

    public PaymentRetryService(
        IApplicationDbContext db,
        IPaymentSimulator simulator,
        IAuditService audit,
        ICurrentUser currentUser,
        IExceptionManagementService exceptions)
    {
        _db = db;
        _simulator = simulator;
        _audit = audit;
        _currentUser = currentUser;
        _exceptions = exceptions;
    }

    public async Task<RetryResultDto> RetryAsync(Guid transactionId, string idempotencyKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            throw new ValidationException("The Idempotency-Key header is required for payment retries.");
        }

        idempotencyKey = idempotencyKey.Trim();
        if (idempotencyKey.Length > 100)
        {
            throw new ValidationException("The Idempotency-Key header cannot exceed 100 characters.");
        }

        await using var dbTransaction = await _db.Database.BeginTransactionAsync(ct);
        try
        {
            var transaction = await _db.Transactions
                .Include(t => t.RetryAttempts)
                .Include(t => t.Exceptions)
                .FirstOrDefaultAsync(t => t.Id == transactionId, ct);

            if (transaction is null)
            {
                throw new NotFoundException($"Transaction '{transactionId}' was not found.");
            }

            // Idempotent replay: the same key returns the original outcome and creates nothing new.
            var existing = transaction.RetryAttempts.FirstOrDefault(a => a.IdempotencyKey == idempotencyKey);
            if (existing is not null)
            {
                await dbTransaction.CommitAsync(ct);
                return BuildResult(transaction, existing, transaction.RetryAttempts.Count, replay: true);
            }

            if (transaction.Status != PaymentStatus.Failed)
            {
                throw new ConflictException($"Only failed payments can be retried. Current payment status is '{transaction.Status}'.");
            }

            var attemptCount = transaction.RetryAttempts.Count;
            if (attemptCount >= PaymentPolicy.MaxRetryAttempts)
            {
                throw new ConflictException($"Retry limit reached. A payment can be retried at most {PaymentPolicy.MaxRetryAttempts} times.");
            }

            var attemptNumber = attemptCount + 1;
            var now = DateTime.UtcNow;
            var performedBy = _currentUser.DisplayName;

            // The failure category drives the deterministic simulator outcome.
            var category = transaction.Exceptions
                .OrderByDescending(e => e.CreatedAtUtc)
                .Select(e => (ExceptionCategory?)e.Category)
                .FirstOrDefault()
                ?? ExceptionPolicy.CategoryForFailure(transaction.FailureReason);

            var simulation = _simulator.SimulateRetry(transaction, attemptNumber, category);

            // Failed -> Pending (processing) -> Completed | Failed.
            // New history rows are added explicitly so EF Core inserts them instead of treating them as existing rows.
            _db.TransactionStatusHistory.Add(PaymentLifecycle.ApplyTransition(transaction, PaymentStatus.Pending,
                $"Simulated retry attempt {attemptNumber} started.", performedBy, now));

            var attempt = new PaymentRetryAttempt
            {
                Id = Guid.NewGuid(),
                TransactionId = transaction.Id,
                AttemptNumber = attemptNumber,
                IdempotencyKey = idempotencyKey,
                Status = simulation.Succeeded ? RetryStatus.Succeeded : RetryStatus.Failed,
                OutcomeMessage = simulation.Message,
                IsSimulated = true,
                RequestedBy = performedBy,
                RequestedAtUtc = now,
                CompletedAtUtc = now
            };
            _db.PaymentRetryAttempts.Add(attempt);

            if (simulation.Succeeded)
            {
                _db.TransactionStatusHistory.Add(PaymentLifecycle.ApplyTransition(transaction, PaymentStatus.Completed,
                    $"Simulated retry attempt {attemptNumber} completed successfully.", performedBy, now));
                transaction.FailureReason = null;
                transaction.ProcessingReference = $"SIM-RETRY-{attemptNumber:D2}-{transaction.ReferenceNumber}";
            }
            else
            {
                _db.TransactionStatusHistory.Add(PaymentLifecycle.ApplyTransition(transaction, PaymentStatus.Failed,
                    $"Simulated retry attempt {attemptNumber} failed: {simulation.Message}", performedBy, now));
                transaction.FailureReason = simulation.FailureReason ?? simulation.Message;
            }

            await _db.SaveChangesAsync(ct);

            // Audit the status change and the retry attempt.
            await _audit.LogAsync("Transaction", transaction.Id.ToString(), AuditActions.TransactionStatusChanged,
                $"Payment {transaction.ReferenceNumber}: Failed -> Pending -> {transaction.Status} during simulated retry attempt {attemptNumber}.",
                performedBy, PaymentStatus.Failed.ToString(), transaction.Status.ToString(), ct);

            await _audit.LogAsync("PaymentRetryAttempt", attempt.Id.ToString(),
                simulation.Succeeded ? AuditActions.PaymentRetrySucceeded : AuditActions.PaymentRetryFailed,
                $"Simulated retry attempt {attemptNumber} for payment {transaction.ReferenceNumber}: {simulation.Message}",
                performedBy, null, transaction.Status.ToString(), ct);

            if (simulation.Succeeded)
            {
                // A successful retry closes any exception that is still open on this payment.
                var openExceptions = transaction.Exceptions
                    .Where(e => !ExceptionPolicy.TerminalStatuses.Contains(e.Status))
                    .ToList();

                foreach (var exception in openExceptions)
                {
                    var previous = exception.Status;
                    exception.Status = ExceptionStatus.Resolved;
                    exception.ResolutionReason = "Payment retry succeeded";
                    exception.ResolutionNotes = $"Resolved automatically after simulated retry attempt {attemptNumber} completed the payment.";
                    exception.ResolvedAtUtc = now;
                    exception.UpdatedAtUtc = now;
                }

                if (openExceptions.Count > 0)
                {
                    await _db.SaveChangesAsync(ct);
                    foreach (var exception in openExceptions)
                    {
                        await _audit.LogAsync("PaymentException", exception.Id.ToString(), AuditActions.ExceptionResolved,
                            $"Exception {exception.ExceptionCode} resolved automatically after simulated retry attempt {attemptNumber} succeeded.",
                            performedBy, previousValue: null, newValue: ExceptionStatus.Resolved.ToString(), ct);
                    }
                }
            }
            else
            {
                // Automatic exception creation: a failed payment must always have an open exception.
                var hasOpen = transaction.Exceptions.Any(e => !ExceptionPolicy.TerminalStatuses.Contains(e.Status));
                if (!hasOpen)
                {
                    await _exceptions.CreateAutomaticAsync(transaction.Id, category,
                        ExceptionPolicy.SeverityForCategory(category),
                        $"Payment {transaction.ReferenceNumber} failed during simulated retry attempt {attemptNumber}: {simulation.Message}",
                        ct);
                }
            }

            await dbTransaction.CommitAsync(ct);

            return BuildResult(transaction, attempt, attemptNumber, replay: false);
        }
        catch (DbUpdateException)
        {
            await dbTransaction.RollbackAsync(ct);
            _db.ClearChangeTracker();

            // Another request may have stored the same idempotency key or the same attempt number.
            var stored = await _db.PaymentRetryAttempts.AsNoTracking()
                .FirstOrDefaultAsync(a => a.TransactionId == transactionId && a.IdempotencyKey == idempotencyKey, ct);
            if (stored is not null)
            {
                var transaction = await _db.Transactions.AsNoTracking()
                    .Include(t => t.RetryAttempts)
                    .FirstOrDefaultAsync(t => t.Id == transactionId, ct);
                if (transaction is not null)
                {
                    return BuildResult(transaction, stored, transaction.RetryAttempts.Count, replay: true);
                }
            }

            throw new ConflictException("Another retry for this payment is being processed. Refresh and try again.");
        }
    }

    public async Task<IReadOnlyList<RetryAttemptDto>> GetRetryHistoryAsync(Guid transactionId, CancellationToken ct = default)
    {
        var exists = await _db.Transactions.AnyAsync(t => t.Id == transactionId, ct);
        if (!exists)
        {
            throw new NotFoundException($"Transaction '{transactionId}' was not found.");
        }

        var attempts = await _db.PaymentRetryAttempts.AsNoTracking()
            .Where(a => a.TransactionId == transactionId)
            .OrderBy(a => a.AttemptNumber)
            .ToListAsync(ct);

        var tx = await _db.Transactions.AsNoTracking().FirstAsync(t => t.Id == transactionId, ct);
        return attempts.Select(a => a.ToDto(tx.ReferenceNumber)).ToList();
    }

    public async Task<PagedResult<RetryAttemptDto>> GetRetriesAsync(RetryQuery query, CancellationToken ct = default)
    {
        var q = _db.PaymentRetryAttempts.AsNoTracking()
            .Include(a => a.Transaction)
            .AsQueryable();

        if (query.Status.HasValue)
        {
            q = q.Where(a => a.Status == query.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(a => a.Transaction!.ReferenceNumber.ToLower().Contains(term)
                             || a.RequestedBy.ToLower().Contains(term)
                             || a.OutcomeMessage.ToLower().Contains(term));
        }

        IOrderedQueryable<PaymentRetryAttempt> ordered = string.Equals(query.SortOrder, "asc", StringComparison.OrdinalIgnoreCase)
            ? q.OrderBy(a => a.RequestedAtUtc)
            : q.OrderByDescending(a => a.RequestedAtUtc);

        var total = await ordered.CountAsync(ct);
        var items = await ordered.ThenBy(a => a.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResult<RetryAttemptDto>
        {
            Items = items.Select(a => a.ToDto(a.Transaction?.ReferenceNumber)).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }

    private static RetryResultDto BuildResult(Transaction transaction, PaymentRetryAttempt attempt, int attemptCount, bool replay)
    {
        var succeeded = attempt.Status == RetryStatus.Succeeded;
        return new RetryResultDto
        {
            TransactionId = transaction.Id,
            TransactionReference = transaction.ReferenceNumber,
            Attempt = attempt.ToDto(transaction.ReferenceNumber),
            TransactionStatus = transaction.Status,
            Succeeded = succeeded,
            IdempotentReplay = replay,
            RetriesRemaining = Math.Max(0, PaymentPolicy.MaxRetryAttempts - attemptCount),
            Message = replay
                ? $"Idempotent replay: retry attempt {attempt.AttemptNumber} was already processed."
                : attempt.OutcomeMessage
        };
    }
}
