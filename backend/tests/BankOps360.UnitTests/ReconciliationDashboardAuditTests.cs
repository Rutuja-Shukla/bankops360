using System.Text;
using BankOps360.Application.DTOs.Audit;
using BankOps360.Application.DTOs.Reconciliation;
using BankOps360.Application.Interfaces;
using BankOps360.Application.Services;
using BankOps360.Application.Validators;
using BankOps360.Domain.Entities;
using BankOps360.Domain.Enums;
using BankOps360.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace BankOps360.UnitTests;

public class ReconciliationServiceTests
{
    private static ReconciliationService CreateService(SqliteTestDatabase db)
        => new(db.Context, new AuditService(db.Context), new FakeCurrentUser(), new ResolveReconciliationRequestValidator());

    private static Stream Csv(string content) => new MemoryStream(Encoding.UTF8.GetBytes(content));

    private const string Header = "SettlementId,ExternalReference,TransactionReference,Amount,Currency,SettlementDate,Status,SourceSystem";

    [Fact]
    public async Task Matching_reference_amount_and_currency_produces_a_matched_result()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Completed, "PAY-MATCH-0001", 1250.50m, "USD", date: new DateTime(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc));
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var csv = $"{Header}\nSTL-001,EXT-001,PAY-MATCH-0001,1250.50,USD,2026-12-20,Settled,SyntheticClearing";
        var result = await service.ImportAsync(Csv(csv), "settlement.csv");

        Assert.Equal(1, result.TotalSettlementRecords);
        Assert.Equal(1, result.Matched);
        Assert.Equal(0, result.TotalDiscrepancies);
        Assert.Equal(ReconciliationStatus.Matched, result.Results.Single().Status);
        Assert.Equal(1250.50m, result.Results.Single().InternalAmount);
        Assert.Equal(0m, result.Results.Single().AmountDifference);

        Assert.Equal(1, await db.Context.SettlementRecords.CountAsync());
        Assert.Equal(1, await db.Context.ReconciliationResults.CountAsync());
        Assert.True(await db.Context.AuditLogs.AnyAsync(a => a.Action == AuditActions.SettlementImport));
        Assert.True(await db.Context.AuditLogs.AnyAsync(a => a.Action == AuditActions.ReconciliationCompleted));
    }

    [Fact]
    public async Task Amount_mismatch_is_detected_with_the_difference()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Completed, "PAY-MISMATCH-0001", 1000.00m, "USD", date: new DateTime(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc));
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var csv = $"{Header}\nSTL-002,EXT-002,PAY-MISMATCH-0001,1125.50,USD,2026-12-20,Settled,SyntheticClearing";
        var result = await service.ImportAsync(Csv(csv), "mismatch.csv");

        var item = result.Results.Single();
        Assert.Equal(ReconciliationStatus.AmountMismatch, item.Status);
        Assert.Equal(125.50m, item.AmountDifference);
        Assert.Equal(1, result.AmountMismatch);
        Assert.Contains("Amount mismatch", item.Description);
    }

    [Fact]
    public async Task Settlement_record_without_a_transaction_is_reported_as_missing_internal_transaction()
    {
        using var db = new SqliteTestDatabase();
        var service = CreateService(db);
        var csv = $"{Header}\nSTL-003,EXT-003,PAY-UNKNOWN-9999,420.00,USD,2026-12-20,Settled,SyntheticClearing";
        var result = await service.ImportAsync(Csv(csv), "missing-internal.csv");

        Assert.Equal(ReconciliationStatus.MissingInternalTransaction, result.Results.Single().Status);
        Assert.Equal(1, result.MissingInternalTransaction);
        Assert.Null(result.Results.Single().TransactionId);
    }

    [Fact]
    public async Task Duplicate_settlement_reference_is_flagged_for_pending_review()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Completed, "PAY-DUP-0001", 750.00m, "USD", date: new DateTime(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc));
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var csv = $"{Header}\n" +
                  "STL-004,EXT-SAME-001,PAY-DUP-0001,750.00,USD,2026-12-20,Settled,SyntheticClearing\n" +
                  "STL-005,EXT-SAME-001,PAY-DUP-0001,750.00,USD,2026-12-20,Settled,SyntheticClearing";
        var result = await service.ImportAsync(Csv(csv), "duplicate.csv");

        Assert.Equal(2, result.PendingReview);
        Assert.All(result.Results, r =>
        {
            Assert.Equal(ReconciliationStatus.PendingReview, r.Status);
            Assert.Contains("Duplicate settlement reference", r.Description);
        });
    }

    [Fact]
    public async Task Completed_transaction_inside_the_settlement_window_without_a_record_is_reported_as_missing_settlement()
    {
        using var db = new SqliteTestDatabase();
        var settled = TestData.NewTransaction(PaymentStatus.Completed, "PAY-IN-FILE-0001", 500.00m, "USD", date: new DateTime(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc));
        var missing = TestData.NewTransaction(PaymentStatus.Completed, "PAY-NO-SETTLEMENT-0001", 640.00m, "USD", date: new DateTime(2026, 12, 20, 11, 0, 0, DateTimeKind.Utc));
        var failed = TestData.NewTransaction(PaymentStatus.Failed, "PAY-FAILED-0001", 99.00m, "USD", date: new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc));
        var outsideWindow = TestData.NewTransaction(PaymentStatus.Completed, "PAY-OLD-0001", 300.00m, "USD", date: new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc));
        db.Context.Transactions.AddRange(settled, missing, failed, outsideWindow);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var csv = $"{Header}\nSTL-006,EXT-006,PAY-IN-FILE-0001,500.00,USD,2026-12-20,Settled,SyntheticClearing";
        var result = await service.ImportAsync(Csv(csv), "missing-settlement.csv");

        var missingResult = result.Results.Single(r => r.Status == ReconciliationStatus.MissingSettlementRecord);
        Assert.Equal("PAY-NO-SETTLEMENT-0001", missingResult.TransactionReference);
        Assert.Equal(640.00m, missingResult.InternalAmount);
        Assert.Null(missingResult.SettlementAmount);
        Assert.Equal(1, result.MissingSettlementRecord);
        Assert.DoesNotContain(result.Results, r => r.TransactionReference == "PAY-OLD-0001");
        Assert.DoesNotContain(result.Results, r => r.TransactionReference == "PAY-FAILED-0001");
    }

    [Fact]
    public async Task Invalid_csv_rows_are_rejected_and_nothing_is_stored()
    {
        using var db = new SqliteTestDatabase();
        var service = CreateService(db);
        var csv = $"{Header}\nSTL-007,EXT-007,PAY-X,not-a-number,US,20-12-2026,Unknown,Clearing";

        var ex = await Assert.ThrowsAsync<Domain.Exceptions.ValidationException>(() => service.ImportAsync(Csv(csv), "invalid.csv"));
        Assert.Contains("Amount", ex.Message);
        Assert.Contains("Currency", ex.Message);
        Assert.Equal(0, await db.Context.SettlementRecords.CountAsync());
        Assert.Equal(0, await db.Context.ReconciliationResults.CountAsync());
    }

    [Fact]
    public async Task Csv_with_a_missing_required_column_is_rejected()
    {
        using var db = new SqliteTestDatabase();
        var service = CreateService(db);

        var ex = await Assert.ThrowsAsync<Domain.Exceptions.ValidationException>(
            () => service.ImportAsync(Csv("SettlementId,Amount\nSTL-1,10.00"), "bad-header.csv"));
        Assert.Contains("missing the required column", ex.Message);
    }

    [Fact]
    public async Task Csv_parser_supports_quoted_values_and_escaped_quotes()
    {
        var rows = ReconciliationService.ParseCsv("A,B,C\r\n\"hello, world\",\"say \"\"hi\"\"\",plain\n");

        Assert.Equal(2, rows.Count);
        Assert.Equal("hello, world", rows[1][0]);
        Assert.Equal("say \"hi\"", rows[1][1]);
        Assert.Equal("plain", rows[1][2]);
    }

    [Fact]
    public async Task Discrepancy_can_be_resolved_with_notes_and_matched_results_cannot()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Completed, "PAY-RES-0001", 800.00m, "USD", date: new DateTime(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc));
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var csv = $"{Header}\n" +
                  "STL-008,EXT-008,PAY-RES-0001,850.00,USD,2026-12-20,Settled,SyntheticClearing\n" +
                  "STL-009,EXT-009,PAY-UNKNOWN-2,100.00,USD,2026-12-20,Settled,SyntheticClearing";
        var import = await service.ImportAsync(Csv(csv), "resolve.csv");

        var mismatch = import.Results.Single(r => r.Status == ReconciliationStatus.AmountMismatch);
        var resolved = await service.ResolveAsync(mismatch.Id, new ResolveReconciliationRequest { ResolutionNotes = "Confirmed with clearing desk: fee difference." });

        Assert.True(resolved.IsResolved);
        Assert.Equal("Priya Sharma", resolved.ResolvedBy);
        Assert.NotNull(resolved.ResolvedAtUtc);
        Assert.True(await db.Context.AuditLogs.AnyAsync(a => a.Action == AuditActions.ReconciliationResolved));

        await Assert.ThrowsAsync<ConflictException>(() => service.ResolveAsync(mismatch.Id, new ResolveReconciliationRequest { ResolutionNotes = "Trying again." }));
    }

    [Fact]
    public async Task Sample_csv_can_be_generated_from_stored_transactions()
    {
        using var db = new SqliteTestDatabase();
        db.Context.Transactions.AddRange(
            TestData.NewTransaction(PaymentStatus.Completed, "PAY-SAMPLE-0001", 1100.00m, "USD", date: new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc)),
            TestData.NewTransaction(PaymentStatus.Completed, "PAY-SAMPLE-0002", 2200.00m, "USD", date: new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc)));
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var csv = await service.GenerateSampleCsvAsync();

        Assert.StartsWith("SettlementId,ExternalReference,TransactionReference,Amount,Currency,SettlementDate,Status,SourceSystem", csv);
        Assert.Contains("PAY-SAMPLE-0001", csv);
        Assert.Contains("PAY-DOES-NOT-EXIST-0001", csv);
        Assert.Contains("2325.50", csv); // amount mismatch row for the newest 2200.00 transaction (+125.50)
    }
}

public class DashboardServiceTests
{
    [Fact]
    public async Task Summary_is_calculated_from_database_records()
    {
        using var db = new SqliteTestDatabase();
        var completed = TestData.NewTransaction(PaymentStatus.Completed, "PAY-D1", 1000.00m, date: DateTime.UtcNow.AddDays(-1));
        var failed = TestData.NewTransaction(PaymentStatus.Failed, "PAY-D2", 500.00m, date: DateTime.UtcNow.AddHours(-2));
        var pending = TestData.NewTransaction(PaymentStatus.Pending, "PAY-D3", 250.00m, date: DateTime.UtcNow.AddHours(-1));
        db.Context.Transactions.AddRange(completed, failed, pending);
        db.Context.PaymentExceptions.AddRange(
            TestData.NewException(failed, status: ExceptionStatus.Open, code: "EXC-2026-0001"),
            TestData.NewException(pending, status: ExceptionStatus.Resolved, code: "EXC-2026-0002"));
        db.Context.ReconciliationResults.AddRange(
            new ReconciliationResult { Id = Guid.NewGuid(), ImportBatchId = Guid.NewGuid(), TransactionReference = "PAY-D2", Status = ReconciliationStatus.AmountMismatch, Currency = "USD", Description = "Mismatch", CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow },
            new ReconciliationResult { Id = Guid.NewGuid(), ImportBatchId = Guid.NewGuid(), TransactionReference = "PAY-D1", Status = ReconciliationStatus.Matched, Currency = "USD", Description = "Matched", CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow });
        await db.Context.SaveChangesAsync();

        var service = new DashboardService(db.Context);
        var summary = await service.GetSummaryAsync();

        Assert.Equal(3, summary.TotalTransactions);
        Assert.Equal(1750.00m, summary.TotalTransactionValue);
        Assert.Equal(1, summary.CompletedTransactions);
        Assert.Equal(1, summary.FailedTransactions);
        Assert.Equal(1, summary.PendingTransactions);
        Assert.Equal(1, summary.OpenExceptions);
        Assert.Equal(1, summary.ResolvedExceptions);
        Assert.Equal(1, summary.ReconciliationDiscrepancies);
        Assert.Equal(1, summary.UnresolvedReconciliationDiscrepancies);
        Assert.Equal(33.3m, summary.PaymentSuccessRate);
        Assert.Single(summary.RecentFailedPayments);
        Assert.Equal("PAY-D2", summary.RecentFailedPayments[0].ReferenceNumber);
        Assert.Equal(1, summary.Reconciliation.Matched);
        Assert.Equal(1, summary.Reconciliation.AmountMismatch);
    }

    [Fact]
    public async Task Summary_handles_an_empty_database()
    {
        using var db = new SqliteTestDatabase();
        var service = new DashboardService(db.Context);
        var summary = await service.GetSummaryAsync();

        Assert.Equal(0, summary.TotalTransactions);
        Assert.Equal(0m, summary.TotalTransactionValue);
        Assert.Equal(0m, summary.PaymentSuccessRate);
    }

    [Fact]
    public async Task Trends_include_every_day_in_the_window_and_status_distribution()
    {
        using var db = new SqliteTestDatabase();
        var today = DateTime.UtcNow.Date;
        db.Context.Transactions.AddRange(
            TestData.NewTransaction(PaymentStatus.Completed, "PAY-T1", 100.00m, date: today.AddHours(1)),
            TestData.NewTransaction(PaymentStatus.Failed, "PAY-T2", 50.00m, date: today.AddHours(2)),
            TestData.NewTransaction(PaymentStatus.Pending, "PAY-T3", 25.00m, date: today.AddDays(-2).AddHours(1)));
        await db.Context.SaveChangesAsync();

        var service = new DashboardService(db.Context);
        var trends = await service.GetTransactionTrendsAsync(7);

        Assert.Equal(7, trends.Daily.Count);
        Assert.Equal(today, trends.Daily[^1].Date);
        Assert.Equal(2, trends.Daily[^1].TransactionCount);
        Assert.Equal(150.00m, trends.Daily[^1].TotalValue);
        Assert.Equal(1, trends.Daily[^1].CompletedCount);
        Assert.Equal(1, trends.Daily[^1].FailedCount);
        Assert.Equal(0, trends.Daily[^2].TransactionCount);
        Assert.Equal(1, trends.Daily[^3].PendingCount);
        Assert.Equal(5, trends.StatusDistribution.Count);
        Assert.Equal(1, trends.StatusDistribution.Single(s => s.Label == "Completed").Count);
    }

    [Fact]
    public async Task Exception_breakdown_groups_by_category_severity_and_status()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction();
        db.Context.Transactions.Add(tx);
        db.Context.PaymentExceptions.AddRange(
            TestData.NewException(tx, ExceptionCategory.ComplianceReview, ExceptionSeverity.Critical, ExceptionStatus.Open, "EXC-1"),
            TestData.NewException(tx, ExceptionCategory.ComplianceReview, ExceptionSeverity.Critical, ExceptionStatus.Resolved, "EXC-2"),
            TestData.NewException(tx, ExceptionCategory.InsufficientFunds, ExceptionSeverity.Low, ExceptionStatus.Assigned, "EXC-3"));
        await db.Context.SaveChangesAsync();

        var service = new DashboardService(db.Context);
        var breakdown = await service.GetExceptionBreakdownAsync();

        var compliance = breakdown.ByCategory.Single(c => c.Category == ExceptionCategory.ComplianceReview);
        Assert.Equal(2, compliance.Total);
        Assert.Equal(1, compliance.Open);
        Assert.Equal(1, compliance.Resolved);
        Assert.Equal(1, breakdown.BySeverity.Single(s => s.Severity == ExceptionSeverity.Critical).Open);
        Assert.Equal(1, breakdown.ByStatus.Single(s => s.Status == ExceptionStatus.Assigned).Count);
        Assert.Equal(7, breakdown.ByCategory.Count);
    }
}

public class AuditServiceTests
{
    [Fact]
    public async Task Log_creates_an_append_only_record_that_can_be_searched_and_read()
    {
        using var db = new SqliteTestDatabase();
        var service = new AuditService(db.Context);

        await service.LogAsync("Transaction", "tx-1", "TransactionStatusChanged", "Status changed.", "Priya Sharma", "Pending", "Completed");

        var search = await service.SearchAsync(new AuditQuery { Search = "changed", EntityType = "Transaction", Action = "TransactionStatusChanged" });
        Assert.Equal(1, search.TotalCount);
        var item = search.Items[0];
        Assert.Equal("TransactionStatusChanged", item.Action);
        Assert.Equal("Pending", item.PreviousValue);
        Assert.Equal("Completed", item.NewValue);

        var byId = await service.GetByIdAsync(item.Id);
        Assert.Equal(item.Description, byId.Description);
    }

    [Fact]
    public async Task Search_filters_by_date_range_and_sorts()
    {
        using var db = new SqliteTestDatabase();
        var service = new AuditService(db.Context);
        await service.LogAsync("PaymentException", "e-1", "ExceptionCreated", "Old record.", "system");
        await service.LogAsync("PaymentException", "e-2", "ExceptionResolved", "New record.", "system");

        var future = await service.SearchAsync(new AuditQuery { From = DateTime.UtcNow.AddDays(2) });
        Assert.Equal(0, future.TotalCount);

        var all = await service.SearchAsync(new AuditQuery { EntityType = "PaymentException" });
        Assert.Equal(2, all.TotalCount);
        Assert.Equal("ExceptionResolved", all.Items[0].Action); // newest first
    }

    [Fact]
    public async Task Get_by_id_throws_not_found_for_unknown_record()
    {
        using var db = new SqliteTestDatabase();
        var service = new AuditService(db.Context);
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Audit_records_cannot_be_modified_or_deleted()
    {
        using var db = new SqliteTestDatabase();
        var service = new AuditService(db.Context);
        await service.LogAsync("Transaction", "tx-1", "TransactionStatusChanged", "Original description.", "system");

        var log = await db.Context.AuditLogs.FirstAsync();
        log.Description = "Tampered description.";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Context.SaveChangesAsync());

        db.Context.ChangeTracker.Clear();
        var toDelete = await db.Context.AuditLogs.FirstAsync();
        db.Context.AuditLogs.Remove(toDelete);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Context.SaveChangesAsync());
    }
}
