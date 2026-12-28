using BankOps360.Application.DTOs.Transactions;
using BankOps360.Application.Services;
using BankOps360.Domain.Enums;
using BankOps360.Domain.Exceptions;
using BankOps360.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace BankOps360.UnitTests;

public class PaymentAndExceptionPolicyTests
{
    [Fact]
    public void Completed_transaction_cannot_move_back_to_pending()
    {
        Assert.False(PaymentPolicy.CanTransition(PaymentStatus.Completed, PaymentStatus.Pending));
    }

    [Theory]
    [InlineData(PaymentStatus.Pending, PaymentStatus.Completed)]
    [InlineData(PaymentStatus.Pending, PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Failed, PaymentStatus.Pending)]
    [InlineData(PaymentStatus.Completed, PaymentStatus.Reversed)]
    public void Valid_payment_transitions_are_allowed(PaymentStatus from, PaymentStatus to)
    {
        Assert.True(PaymentPolicy.CanTransition(from, to));
    }

    [Fact]
    public void Reversed_transaction_is_terminal()
    {
        foreach (var target in Enum.GetValues<PaymentStatus>())
        {
            Assert.False(PaymentPolicy.CanTransition(PaymentStatus.Reversed, target));
        }
    }

    [Fact]
    public void Retry_eligibility_requires_failed_status_and_remaining_attempts()
    {
        Assert.True(PaymentPolicy.IsRetryEligible(PaymentStatus.Failed, 0));
        Assert.True(PaymentPolicy.IsRetryEligible(PaymentStatus.Failed, PaymentPolicy.MaxRetryAttempts - 1));
        Assert.False(PaymentPolicy.IsRetryEligible(PaymentStatus.Failed, PaymentPolicy.MaxRetryAttempts));
        Assert.False(PaymentPolicy.IsRetryEligible(PaymentStatus.Completed, 0));
        Assert.False(PaymentPolicy.IsRetryEligible(PaymentStatus.Pending, 0));
        Assert.False(PaymentPolicy.IsRetryEligible(PaymentStatus.Reversed, 0));
    }

    [Theory]
    [InlineData(ExceptionStatus.Open, ExceptionStatus.Assigned, true)]
    [InlineData(ExceptionStatus.Assigned, ExceptionStatus.Investigating, true)]
    [InlineData(ExceptionStatus.Investigating, ExceptionStatus.PendingApproval, true)]
    [InlineData(ExceptionStatus.PendingApproval, ExceptionStatus.Resolved, true)]
    [InlineData(ExceptionStatus.Investigating, ExceptionStatus.Resolved, true)]
    [InlineData(ExceptionStatus.Open, ExceptionStatus.PendingApproval, false)]
    [InlineData(ExceptionStatus.Assigned, ExceptionStatus.PendingApproval, false)]
    [InlineData(ExceptionStatus.Resolved, ExceptionStatus.Open, false)]
    [InlineData(ExceptionStatus.Assigned, ExceptionStatus.Assigned, false)]
    public void Exception_workflow_transitions_follow_the_defined_rules(ExceptionStatus from, ExceptionStatus to, bool expected)
    {
        Assert.Equal(expected, ExceptionPolicy.CanTransition(from, to));
    }

    [Fact]
    public void Failure_reason_maps_to_the_expected_exception_category()
    {
        Assert.Equal(ExceptionCategory.InsufficientFunds, ExceptionPolicy.CategoryForFailure("Insufficient funds in source account"));
        Assert.Equal(ExceptionCategory.ProcessingTimeout, ExceptionPolicy.CategoryForFailure("Processing timeout at payment processor"));
        Assert.Equal(ExceptionCategory.ComplianceReview, ExceptionPolicy.CategoryForFailure("Compliance review required"));
        Assert.Equal(ExceptionCategory.TechnicalFailure, ExceptionPolicy.CategoryForFailure("Gateway socket closed"));
        Assert.Equal(ExceptionCategory.TechnicalFailure, ExceptionPolicy.CategoryForFailure(null));
    }
}

public class TransactionServiceTests
{
    [Fact]
    public async Task List_filters_by_status_search_and_currency()
    {
        using var db = new SqliteTestDatabase();
        db.Context.Transactions.AddRange(
            TestData.NewTransaction(PaymentStatus.Completed, "PAY-A-0001", 500m, "USD"),
            TestData.NewTransaction(PaymentStatus.Failed, "PAY-B-0002", 900m, "EUR"),
            TestData.NewTransaction(PaymentStatus.Failed, "PAY-C-0003", 1500m, "USD"));
        await db.Context.SaveChangesAsync();

        var service = new TransactionService(db.Context);

        var failed = await service.GetTransactionsAsync(new TransactionQuery { Status = PaymentStatus.Failed });
        Assert.Equal(2, failed.TotalCount);
        Assert.All(failed.Items, t => Assert.Equal(PaymentStatus.Failed, t.Status));

        var search = await service.GetTransactionsAsync(new TransactionQuery { Search = "PAY-B" });
        Assert.Single(search.Items);
        Assert.Equal("PAY-B-0002", search.Items[0].ReferenceNumber);

        var currency = await service.GetTransactionsAsync(new TransactionQuery { Currency = "eur" });
        Assert.Single(currency.Items);
        Assert.Equal("EUR", currency.Items[0].Currency);
    }

    [Fact]
    public async Task List_sorts_by_amount_descending_and_paginates_on_the_server()
    {
        using var db = new SqliteTestDatabase();
        for (var i = 1; i <= 25; i++)
        {
            db.Context.Transactions.Add(TestData.NewTransaction(PaymentStatus.Completed, $"PAY-P-{i:D4}", 100m * i));
        }
        await db.Context.SaveChangesAsync();

        var service = new TransactionService(db.Context);
        var page = await service.GetTransactionsAsync(new TransactionQuery { Page = 1, PageSize = 10, SortBy = "amount", SortOrder = "desc" });

        Assert.Equal(25, page.TotalCount);
        Assert.Equal(3, page.TotalPages);
        Assert.Equal(10, page.Items.Count);
        Assert.Equal(2500m, page.Items[0].Amount);
        Assert.Equal(1600m, page.Items[9].Amount);
    }

    [Fact]
    public async Task GetById_returns_lifecycle_history_and_retry_eligibility()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = new TransactionService(db.Context);
        var detail = await service.GetByIdAsync(tx.Id);

        Assert.Equal(tx.ReferenceNumber, detail.Transaction.ReferenceNumber);
        Assert.Equal(2, detail.History.Count);
        Assert.True(detail.IsRetryEligible);
        Assert.Equal(PaymentPolicy.MaxRetryAttempts, detail.RetriesRemaining);
    }

    [Fact]
    public async Task GetById_throws_not_found_for_unknown_id()
    {
        using var db = new SqliteTestDatabase();
        var service = new TransactionService(db.Context);

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Completed_transaction_reports_no_retry_eligibility()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Completed);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = new TransactionService(db.Context);
        var detail = await service.GetByIdAsync(tx.Id);

        Assert.False(detail.IsRetryEligible);
    }
}
