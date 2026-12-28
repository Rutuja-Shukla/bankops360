using BankOps360.Application.DTOs.Exceptions;
using BankOps360.Application.Services;
using BankOps360.Application.Validators;
using BankOps360.Domain.Entities;
using BankOps360.Domain.Enums;
using BankOps360.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace BankOps360.UnitTests;

public class ExceptionManagementServiceTests
{
    private static ExceptionManagementService CreateService(SqliteTestDatabase db, FakeCurrentUser? user = null)
    {
        var identity = new FakeIdentityService();
        var currentUser = user ?? new FakeCurrentUser();
        var audit = new AuditService(db.Context);
        return new ExceptionManagementService(
            db.Context,
            audit,
            currentUser,
            identity,
            new CreateExceptionRequestValidator(),
            new AssignExceptionRequestValidator(),
            new UpdateExceptionStatusRequestValidator(),
            new AddExceptionNoteRequestValidator(),
            new ResolveExceptionRequestValidator(),
            new UpdateExceptionSeverityRequestValidator());
    }

    [Fact]
    public async Task Create_creates_open_exception_and_writes_audit_record()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var created = await service.CreateAsync(new CreateExceptionRequest
        {
            TransactionId = tx.Id,
            Category = ExceptionCategory.ComplianceReview,
            Severity = ExceptionSeverity.Critical,
            Description = "Manual compliance exception for the failed payment.",
            RootCause = "Screening alert"
        });

        Assert.Equal(ExceptionStatus.Open, created.Status);
        Assert.Equal("EXC-2026-0001", created.ExceptionCode);
        Assert.Equal(tx.ReferenceNumber, created.TransactionReference);
        Assert.Equal("ComplianceReview", created.Category.ToString());

        var log = await db.Context.AuditLogs.SingleAsync(a => a.Action == "ExceptionCreated");
        Assert.Equal("PaymentException", log.EntityType);
        Assert.Equal(created.Id.ToString(), log.EntityId);
        Assert.Equal("Priya Sharma", log.PerformedBy);
    }

    [Fact]
    public async Task Create_rejects_a_second_open_exception_for_the_same_transaction()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        var existing = TestData.NewException(tx);
        tx.Exceptions.Add(existing);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var request = new CreateExceptionRequest
        {
            TransactionId = tx.Id,
            Category = ExceptionCategory.TechnicalFailure,
            Severity = ExceptionSeverity.High,
            Description = "Second open exception attempt."
        };

        await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task Create_validates_the_request()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var request = new CreateExceptionRequest
        {
            TransactionId = tx.Id,
            Category = ExceptionCategory.TechnicalFailure,
            Severity = ExceptionSeverity.High,
            Description = "abc"
        };

        var ex = await Assert.ThrowsAsync<Domain.Exceptions.ValidationException>(() => service.CreateAsync(request));
        Assert.Contains("at least 5 characters", ex.Message);
    }

    [Fact]
    public async Task Assign_moves_open_exception_to_assigned_and_records_history()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        var exception = TestData.NewException(tx);
        tx.Exceptions.Add(exception);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var updated = await service.AssignAsync(exception.Id, new AssignExceptionRequest { AnalystId = "analyst-1" });

        Assert.Equal(ExceptionStatus.Assigned, updated.Status);
        Assert.Equal("analyst-1", updated.AssignedAnalystId);
        Assert.Equal("Priya Sharma", updated.AssignedAnalystName);

        var actions = await db.Context.AuditLogs.Select(a => a.Action).ToListAsync();
        Assert.Contains("ExceptionAssigned", actions);
        Assert.Contains("ExceptionStatusChanged", actions);
    }

    [Fact]
    public async Task Assign_rejects_a_user_who_is_not_an_analyst()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        var exception = TestData.NewException(tx);
        tx.Exceptions.Add(exception);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);

        await Assert.ThrowsAsync<Domain.Exceptions.ValidationException>(
            () => service.AssignAsync(exception.Id, new AssignExceptionRequest { AnalystId = "auditor-1" }));
    }

    [Fact]
    public async Task Status_update_follows_the_workflow_and_rejects_invalid_transitions()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        var exception = TestData.NewException(tx);
        tx.Exceptions.Add(exception);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);

        // Open -> PendingApproval is not allowed
        await Assert.ThrowsAsync<InvalidExceptionTransitionException>(
            () => service.UpdateStatusAsync(exception.Id, new UpdateExceptionStatusRequest { Status = ExceptionStatus.PendingApproval }));

        // Open -> Investigating requires an assignee
        await Assert.ThrowsAsync<Domain.Exceptions.ValidationException>(
            () => service.UpdateStatusAsync(exception.Id, new UpdateExceptionStatusRequest { Status = ExceptionStatus.Investigating }));

        await service.AssignAsync(exception.Id, new AssignExceptionRequest { AnalystId = "analyst-1" });
        var investigating = await service.UpdateStatusAsync(exception.Id, new UpdateExceptionStatusRequest
        {
            Status = ExceptionStatus.Investigating,
            Note = "Checking processor logs."
        });
        Assert.Equal(ExceptionStatus.Investigating, investigating.Status);
        Assert.Equal(1, investigating.NoteCount);

        var pendingApproval = await service.UpdateStatusAsync(exception.Id, new UpdateExceptionStatusRequest { Status = ExceptionStatus.PendingApproval });
        Assert.Equal(ExceptionStatus.PendingApproval, pendingApproval.Status);

        // Resolved must go through the resolve endpoint
        await Assert.ThrowsAsync<Domain.Exceptions.ValidationException>(
            () => service.UpdateStatusAsync(exception.Id, new UpdateExceptionStatusRequest { Status = ExceptionStatus.Resolved }));
    }

    [Fact]
    public async Task Resolve_sets_resolution_fields_and_blocks_a_second_resolution()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        var exception = TestData.NewException(tx);
        tx.Exceptions.Add(exception);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var resolved = await service.ResolveAsync(exception.Id, new ResolveExceptionRequest
        {
            ResolutionReason = "Manual reprocessing completed",
            ResolutionNotes = "Payment was re-submitted and settled."
        });

        Assert.Equal(ExceptionStatus.Resolved, resolved.Status);
        Assert.Equal("Manual reprocessing completed", resolved.ResolutionReason);
        Assert.NotNull(resolved.ResolvedAtUtc);
        Assert.True(await db.Context.AuditLogs.AnyAsync(a => a.Action == "ExceptionResolved"));

        await Assert.ThrowsAsync<ConflictException>(() => service.ResolveAsync(exception.Id, new ResolveExceptionRequest
        {
            ResolutionReason = "Again",
            ResolutionNotes = "Second resolution should fail."
        }));
    }

    [Fact]
    public async Task Add_note_saves_note_with_author_and_audit_record()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        var exception = TestData.NewException(tx);
        tx.Exceptions.Add(exception);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var note = await service.AddNoteAsync(exception.Id, new AddExceptionNoteRequest { Note = "Processor confirmed queue outage." });

        Assert.Equal("Processor confirmed queue outage.", note.Note);
        Assert.Equal("Priya Sharma", note.AuthorName);
        Assert.True(await db.Context.AuditLogs.AnyAsync(a => a.Action == "ExceptionNoteAdded"));
    }

    [Fact]
    public async Task Add_note_is_rejected_for_a_resolved_exception()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        var exception = TestData.NewException(tx, status: ExceptionStatus.Resolved);
        tx.Exceptions.Add(exception);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        await Assert.ThrowsAsync<ConflictException>(
            () => service.AddNoteAsync(exception.Id, new AddExceptionNoteRequest { Note = "Late note." }));
    }

    [Fact]
    public async Task Priority_change_updates_severity_and_writes_audit_record()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        var exception = TestData.NewException(tx, severity: ExceptionSeverity.Low);
        tx.Exceptions.Add(exception);
        db.Context.Transactions.Add(tx);
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var updated = await service.UpdateSeverityAsync(exception.Id, new UpdateExceptionSeverityRequest { Severity = ExceptionSeverity.Critical });

        Assert.Equal(ExceptionSeverity.Critical, updated.Severity);
        var log = await db.Context.AuditLogs.SingleAsync(a => a.Action == "ExceptionPriorityChanged");
        Assert.Equal("Low", log.PreviousValue);
        Assert.Equal("Critical", log.NewValue);
    }

    [Fact]
    public async Task Detail_returns_notes_history_and_allowed_next_statuses()
    {
        using var db = new SqliteTestDatabase();
        var tx = TestData.NewTransaction(PaymentStatus.Failed);
        var exception = TestData.NewException(tx, status: ExceptionStatus.Investigating, assignedAnalystId: "analyst-1");
        tx.Exceptions.Add(exception);
        db.Context.Transactions.Add(tx);
        db.Context.ExceptionNotes.Add(new ExceptionNote
        {
            Id = Guid.NewGuid(),
            PaymentExceptionId = exception.Id,
            AuthorId = "analyst-1",
            AuthorName = "Priya Sharma",
            Note = "Investigation started.",
            CreatedAtUtc = DateTime.UtcNow
        });
        db.Context.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityType = "PaymentException",
            EntityId = exception.Id.ToString(),
            Action = "ExceptionCreated",
            PerformedBy = "system",
            TimestampUtc = DateTime.UtcNow,
            Description = "Created"
        });
        await db.Context.SaveChangesAsync();

        var service = CreateService(db);
        var detail = await service.GetByIdAsync(exception.Id);

        Assert.Single(detail.Notes);
        Assert.Single(detail.History);
        Assert.Contains("PendingApproval", detail.AllowedNextStatuses);
        Assert.DoesNotContain("Assigned", detail.AllowedNextStatuses);
        Assert.Equal(tx.ReferenceNumber, detail.Transaction.ReferenceNumber);
    }
}
