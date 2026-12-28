using BankOps360.Application.Interfaces;
using BankOps360.Application.Services;
using BankOps360.Application.Validators;
using BankOps360.Domain.Entities;
using BankOps360.Domain.Enums;
using BankOps360.Domain.Exceptions;
using BankOps360.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace BankOps360.UnitTests;

public class PaymentRetryServiceTests
{
    private static PaymentRetryService CreateService(SqliteTestDatabase db, FakeCurrentUser? user = null)
    {
        var currentUser = user ?? new FakeCurrentUser();
        var audit = new AuditService(db.Context);
        var exceptionService = new ExceptionManagementService(
            db.Context, audit, currentUser, new FakeIdentityService(),
            new CreateExceptionRequestValidator(), new AssignExceptionRequestValidator(),
            new UpdateExceptionStatusRequestValidator(), new AddExceptionNoteRequestValidator(),
            new ResolveExceptionRequestValidator(), new UpdateExceptionSeverityRequestValidator());

        return new PaymentRetryService(db.Context, new DeterministicPaymentSimulator(), audit, currentUser, exceptionService);
    }

    [Fact]
    public void Simulator_is_deterministic_and_follows_the_documented_rules()
    {
        var simulator = new DeterministicPaymentSimulator();
        var tx = TestData.NewTransaction();

        Assert.True(simulator.SimulateRetry(tx, 1, ExceptionCategory.TechnicalFailure).Succeeded);
        Assert.True(simulator.SimulateRetry(tx, 1, ExceptionCategory.ProcessingTimeout).Succeeded);
        Assert.False(simulator.SimulateRetry(tx, 1, ExceptionCategory.InsufficientFunds).Succeeded);
        Assert.True(simulator.SimulateRetry(tx, 2, ExceptionCategory.InsufficientFunds).Succeeded);
        Assert.False(simulator.SimulateRetry(tx, 1, ExceptionCategory.InvalidBeneficiary).Succeeded);
        Assert.False(simulator.SimulateRetry(tx, 3, ExceptionCategory.InvalidBeneficiary).Succeeded);
        Assert.False(simulator.SimulateRetry(tx, 3, ExceptionCategory.ComplianceReview).Succeeded);
    }

    [Fact]
    public async Task Successful_retry_completes_the_payment_resolves_the_exception_and_audits()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        var exception = TestData.NewException(tx, ExceptionCategory.TechnicalFailure);
        tx.Exceptions.Add(exception);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var result = await service.RetryAsync(tx.Id, "retry-key-1");

        Assert.True(result.Succeeded);
        Assert.False(result.IdempotentReplay);
        Assert.Equal(PaymentStatus.Completed, result.TransactionStatus);
        Assert.Equal(1, result.Attempt.AttemptNumber);
        Assert.Equal(RetryStatus.Succeeded, result.Attempt.Status);
        Assert.True(result.Attempt.IsSimulated);
        Assert.Equal(2, result.RetriesRemaining);

        var stored = await db.Context.Transactions.AsNoTracking().Include(t => t.StatusHistory).FirstAsync(t => t.Id == tx.Id);
        Assert.Equal(PaymentStatus.Completed, stored.Status);
        Assert.Null(stored.FailureReason);
        Assert.Contains(stored.StatusHistory, h => h.FromStatus == PaymentStatus.Failed && h.ToStatus == PaymentStatus.Pending);
        Assert.Contains(stored.StatusHistory, h => h.FromStatus == PaymentStatus.Pending && h.ToStatus == PaymentStatus.Completed);

        var storedException = await db.Context.PaymentExceptions.AsNoTracking().FirstAsync(e => e.Id == exception.Id);
        Assert.Equal(ExceptionStatus.Resolved, storedException.Status);
        Assert.Equal("Payment retry succeeded", storedException.ResolutionReason);
        Assert.NotNull(storedException.ResolvedAtUtc);

        var actions = await db.Context.AuditLogs.AsNoTracking().Select(a => a.Action).ToListAsync();
        Assert.Contains(AuditActions.PaymentRetrySucceeded, actions);
        Assert.Contains(AuditActions.TransactionStatusChanged, actions);
        Assert.Contains(AuditActions.ExceptionResolved, actions);

        // Retrying a payment must not create a duplicate transaction record.
        Assert.Equal(1, await db.Context.Transactions.CountAsync());
    }

    [Fact]
    public async Task Completed_transaction_cannot_be_retried()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Completed);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.RetryAsync(tx.Id, "key-completed"));
        Assert.Contains("Only failed payments", ex.Message);
        Assert.Equal(0, await db.Context.PaymentRetryAttempts.CountAsync());
    }

    [Fact]
    public async Task Reversed_transaction_cannot_be_retried()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Reversed);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        await Assert.ThrowsAsync<ConflictException>(() => service.RetryAsync(tx.Id, "key-reversed"));
    }

    [Fact]
    public async Task Retry_beyond_the_maximum_limit_is_rejected()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed, failureReason: "Invalid beneficiary account reference");
        for (var i = 1; i <= PaymentPolicy.MaxRetryAttempts; i++)
        {
            tx.RetryAttempts.Add(new PaymentRetryAttempt
            {
                Id = Guid.NewGuid(),
                TransactionId = tx.Id,
                AttemptNumber = i,
                IdempotencyKey = $"old-key-{i}",
                Status = RetryStatus.Failed,
                OutcomeMessage = "Simulated failure",
                IsSimulated = true,
                RequestedBy = "Priya Sharma",
                RequestedAtUtc = DateTime.UtcNow.AddHours(-i),
                CompletedAtUtc = DateTime.UtcNow.AddHours(-i)
            });
        }
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.RetryAsync(tx.Id, "key-attempt-4"));
        Assert.Contains("Retry limit reached", ex.Message);
        Assert.Equal(PaymentPolicy.MaxRetryAttempts, await db.Context.PaymentRetryAttempts.CountAsync());
    }

    [Fact]
    public async Task Duplicate_retry_request_with_same_idempotency_key_returns_the_original_result()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        tx.Exceptions.Add(TestData.NewException(tx, ExceptionCategory.TechnicalFailure));
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var first = await service.RetryAsync(tx.Id, "same-key");
        var auditCountAfterFirst = await db.Context.AuditLogs.CountAsync();

        var second = await service.RetryAsync(tx.Id, "same-key");

        Assert.True(second.IdempotentReplay);
        Assert.Equal(first.Attempt.Id, second.Attempt.Id);
        Assert.Equal(1, await db.Context.PaymentRetryAttempts.CountAsync());
        Assert.Equal(auditCountAfterFirst, await db.Context.AuditLogs.CountAsync());
    }

    [Fact]
    public async Task A_new_key_after_a_successful_retry_is_rejected_because_the_payment_is_completed()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        tx.Exceptions.Add(TestData.NewException(tx, ExceptionCategory.TechnicalFailure));
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        await service.RetryAsync(tx.Id, "first-key");

        await Assert.ThrowsAsync<ConflictException>(() => service.RetryAsync(tx.Id, "second-key"));
        Assert.Equal(1, await db.Context.PaymentRetryAttempts.CountAsync());
    }

    [Fact]
    public async Task Failed_first_retry_keeps_payment_failed_and_second_attempt_can_succeed()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed, failureReason: "Insufficient funds in source account");
        var exception = TestData.NewException(tx, ExceptionCategory.InsufficientFunds, ExceptionSeverity.Low, ExceptionStatus.Investigating, assignedAnalystId: "analyst-1");
        tx.Exceptions.Add(exception);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var first = await service.RetryAsync(tx.Id, "key-a");
        Assert.False(first.Succeeded);
        Assert.Equal(PaymentStatus.Failed, first.TransactionStatus);
        Assert.Equal(2, first.RetriesRemaining);

        var afterFirst = await db.Context.Transactions.AsNoTracking().FirstAsync(t => t.Id == tx.Id);
        Assert.Equal(PaymentStatus.Failed, afterFirst.Status);
        Assert.Contains("insufficient funds", afterFirst.FailureReason!, StringComparison.OrdinalIgnoreCase);

        var second = await service.RetryAsync(tx.Id, "key-b");
        Assert.True(second.Succeeded);
        Assert.Equal(PaymentStatus.Completed, second.TransactionStatus);
        Assert.Equal(2, second.Attempt.AttemptNumber);
        Assert.Equal(1, second.RetriesRemaining);
        Assert.Equal(2, await db.Context.PaymentRetryAttempts.CountAsync());
    }

    [Fact]
    public async Task Failed_retry_without_an_open_exception_creates_one_automatically()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed, failureReason: "Invalid beneficiary account reference");
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var result = await service.RetryAsync(tx.Id, "key-auto-exception");

        Assert.False(result.Succeeded);
        var created = await db.Context.PaymentExceptions.Include(e => e.Transaction).SingleAsync(e => e.TransactionId == tx.Id);
        Assert.Equal(ExceptionCategory.InvalidBeneficiary, created.Category);
        Assert.Equal(ExceptionStatus.Open, created.Status);
        Assert.True(await db.Context.AuditLogs.AnyAsync(a => a.Action == AuditActions.ExceptionCreated));
    }

    [Fact]
    public async Task Retry_requires_an_idempotency_key()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        await Assert.ThrowsAsync<Domain.Exceptions.ValidationException>(() => service.RetryAsync(tx.Id, "  "));
    }

    [Fact]
    public async Task Retry_for_unknown_transaction_returns_not_found()
    {
        using var db = new SqliteTestDatabase();
        var service = CreateService(db);
        await Assert.ThrowsAsync<NotFoundException>(() => service.RetryAsync(Guid.NewGuid(), "key"));
    }
}
