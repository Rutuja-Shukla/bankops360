using BankOps360.Application.Common;
using BankOps360.Application.DTOs.Exceptions;
using BankOps360.Application.DTOs.Transactions;
using BankOps360.Application.Interfaces;
using BankOps360.Application.Mappings;
using BankOps360.Domain.Entities;
using BankOps360.Domain.Enums;
using BankOps360.Domain.Exceptions;
using BankOps360.Domain.Rules;
using FluentValidation;
using ValidationException = BankOps360.Domain.Exceptions.ValidationException;
using Microsoft.EntityFrameworkCore;

namespace BankOps360.Application.Services;

/// <summary>Exception investigation workflow: create, assign, reprioritise, add notes, change status and resolve.</summary>
public class ExceptionManagementService : IExceptionManagementService
{
    private const string EntityType = "PaymentException";

    private readonly IApplicationDbContext _db;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityService _identity;
    private readonly IValidator<CreateExceptionRequest> _createValidator;
    private readonly IValidator<AssignExceptionRequest> _assignValidator;
    private readonly IValidator<UpdateExceptionStatusRequest> _statusValidator;
    private readonly IValidator<AddExceptionNoteRequest> _noteValidator;
    private readonly IValidator<ResolveExceptionRequest> _resolveValidator;
    private readonly IValidator<UpdateExceptionSeverityRequest> _severityValidator;

    public ExceptionManagementService(
        IApplicationDbContext db,
        IAuditService audit,
        ICurrentUser currentUser,
        IIdentityService identity,
        IValidator<CreateExceptionRequest> createValidator,
        IValidator<AssignExceptionRequest> assignValidator,
        IValidator<UpdateExceptionStatusRequest> statusValidator,
        IValidator<AddExceptionNoteRequest> noteValidator,
        IValidator<ResolveExceptionRequest> resolveValidator,
        IValidator<UpdateExceptionSeverityRequest> severityValidator)
    {
        _db = db;
        _audit = audit;
        _currentUser = currentUser;
        _identity = identity;
        _createValidator = createValidator;
        _assignValidator = assignValidator;
        _statusValidator = statusValidator;
        _noteValidator = noteValidator;
        _resolveValidator = resolveValidator;
        _severityValidator = severityValidator;
    }

    public async Task<PagedResult<ExceptionDto>> GetExceptionsAsync(ExceptionQuery query, CancellationToken ct = default)
    {
        var q = _db.PaymentExceptions.AsNoTracking()
            .Include(e => e.Transaction)
            .Include(e => e.AssignedAnalyst)
            .Include(e => e.Notes)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(e => e.ExceptionCode.ToLower().Contains(term)
                             || e.Description.ToLower().Contains(term)
                             || e.Transaction!.ReferenceNumber.ToLower().Contains(term)
                             || e.Transaction!.TransactionId.ToLower().Contains(term));
        }

        if (query.Status.HasValue)
        {
            q = q.Where(e => e.Status == query.Status.Value);
        }

        if (query.OpenOnly == true)
        {
            q = q.Where(e => e.Status != ExceptionStatus.Resolved && e.Status != ExceptionStatus.Rejected);
        }

        if (query.Category.HasValue)
        {
            q = q.Where(e => e.Category == query.Category.Value);
        }

        if (query.Severity.HasValue)
        {
            q = q.Where(e => e.Severity == query.Severity.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.AssignedAnalystId))
        {
            q = q.Where(e => e.AssignedAnalystId == query.AssignedAnalystId);
        }

        var ascending = string.Equals(query.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<PaymentException> ordered = (query.SortBy?.ToLowerInvariant()) switch
        {
            "severity" => ascending ? q.OrderBy(e => e.Severity) : q.OrderByDescending(e => e.Severity),
            "status" => ascending ? q.OrderBy(e => e.Status) : q.OrderByDescending(e => e.Status),
            "createdat" => ascending ? q.OrderBy(e => e.CreatedAtUtc) : q.OrderByDescending(e => e.CreatedAtUtc),
            _ => q.OrderByDescending(e => e.CreatedAtUtc)
        };

        var total = await ordered.CountAsync(ct);
        var items = await ordered.ThenBy(e => e.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResult<ExceptionDto>
        {
            Items = items.Select(e => e.ToDto()).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }

    public async Task<ExceptionDetailDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _db.PaymentExceptions.AsNoTracking()
            .Include(e => e.Transaction)
            .Include(e => e.AssignedAnalyst)
            .Include(e => e.Notes)
            .FirstOrDefaultAsync(e => e.Id == id, ct);

        if (entity is null)
        {
            throw new NotFoundException($"Exception '{id}' was not found.");
        }

        var history = await _audit.GetEntityHistoryAsync(EntityType, id.ToString(), ct);
        var transaction = entity.Transaction!;
        var openExceptionCount = await _db.PaymentExceptions.CountAsync(
            e => e.TransactionId == transaction.Id && e.Status != ExceptionStatus.Resolved && e.Status != ExceptionStatus.Rejected, ct);
        var retryCount = await _db.PaymentRetryAttempts.CountAsync(a => a.TransactionId == transaction.Id, ct);

        var allowedNext = Enum.GetValues<ExceptionStatus>()
            .Where(s => s != ExceptionStatus.Resolved && ExceptionPolicy.CanTransition(entity.Status, s))
            .Select(s => s.ToString())
            .ToList();

        return new ExceptionDetailDto
        {
            Exception = entity.ToDto(),
            Transaction = transaction.ToDto(openExceptionCount, retryCount),
            Notes = entity.Notes.OrderByDescending(n => n.CreatedAtUtc).Select(n => n.ToDto()).ToList(),
            History = history.Select(h => new ExceptionAuditDto
            {
                Id = h.Id,
                Action = h.Action,
                PreviousValue = h.PreviousValue,
                NewValue = h.NewValue,
                PerformedBy = h.PerformedBy,
                TimestampUtc = h.TimestampUtc,
                Description = h.Description
            }).ToList(),
            AllowedNextStatuses = allowedNext
        };
    }

    public async Task<ExceptionDto> CreateAsync(CreateExceptionRequest request, CancellationToken ct = default)
    {
        await _createValidator.ValidateRequestAsync(request, ct);

        var transaction = await _db.Transactions.FirstOrDefaultAsync(t => t.Id == request.TransactionId, ct);
        if (transaction is null)
        {
            throw new NotFoundException($"Transaction '{request.TransactionId}' was not found.");
        }

        var hasOpen = await _db.PaymentExceptions.AnyAsync(
            e => e.TransactionId == transaction.Id && e.Status != ExceptionStatus.Resolved && e.Status != ExceptionStatus.Rejected, ct);
        if (hasOpen)
        {
            throw new ConflictException($"Transaction '{transaction.ReferenceNumber}' already has an open exception.");
        }

        var now = DateTime.UtcNow;
        var entity = new PaymentException
        {
            Id = Guid.NewGuid(),
            ExceptionCode = await GenerateCodeAsync(ct),
            TransactionId = transaction.Id,
            Category = request.Category,
            Severity = request.Severity,
            Description = request.Description.Trim(),
            RootCause = string.IsNullOrWhiteSpace(request.RootCause) ? null : request.RootCause.Trim(),
            Status = ExceptionStatus.Open,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.PaymentExceptions.Add(entity);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(EntityType, entity.Id.ToString(), AuditActions.ExceptionCreated,
            $"Exception {entity.ExceptionCode} created for payment {transaction.ReferenceNumber} ({entity.Category}, {entity.Severity}).",
            _currentUser.DisplayName, null, entity.Status.ToString(), ct);

        return await LoadDtoAsync(entity.Id, ct);
    }

    public async Task<ExceptionDto> CreateAutomaticAsync(Guid transactionId, ExceptionCategory category, ExceptionSeverity severity, string description, CancellationToken ct = default)
    {
        var transaction = await _db.Transactions.FirstOrDefaultAsync(t => t.Id == transactionId, ct);
        if (transaction is null)
        {
            throw new NotFoundException($"Transaction '{transactionId}' was not found.");
        }

        var now = DateTime.UtcNow;
        var entity = new PaymentException
        {
            Id = Guid.NewGuid(),
            ExceptionCode = await GenerateCodeAsync(ct),
            TransactionId = transaction.Id,
            Category = category,
            Severity = severity,
            Description = description,
            RootCause = transaction.FailureReason,
            Status = ExceptionStatus.Open,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.PaymentExceptions.Add(entity);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(EntityType, entity.Id.ToString(), AuditActions.ExceptionCreated,
            $"Exception {entity.ExceptionCode} was created automatically for failed payment {transaction.ReferenceNumber}.",
            "system", null, entity.Status.ToString(), ct);

        return await LoadDtoAsync(entity.Id, ct);
    }

    public async Task<ExceptionDto> AssignAsync(Guid id, AssignExceptionRequest request, CancellationToken ct = default)
    {
        await _assignValidator.ValidateRequestAsync(request, ct);

        var entity = await LoadEntityAsync(id, ct);
        if (ExceptionPolicy.TerminalStatuses.Contains(entity.Status))
        {
            throw new ConflictException($"Exception {entity.ExceptionCode} is {entity.Status} and cannot be reassigned.");
        }

        var isAnalyst = await _identity.UserExistsInRoleAsync(request.AnalystId, Roles.OperationsAnalyst, ct)
                        || await _identity.UserExistsInRoleAsync(request.AnalystId, Roles.Administrator, ct);
        if (!isAnalyst)
        {
            throw new ValidationException("The selected user is not an operations analyst or administrator.");
        }

        var previousAnalyst = entity.AssignedAnalyst?.FullName ?? "Unassigned";
        var previousStatus = entity.Status;
        var newAnalyst = await _identity.GetDisplayNameAsync(request.AnalystId, ct) ?? request.AnalystId;
        var now = DateTime.UtcNow;

        entity.AssignedAnalystId = request.AnalystId;
        if (entity.Status == ExceptionStatus.Open)
        {
            entity.Status = ExceptionStatus.Assigned;
        }
        entity.UpdatedAtUtc = now;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(EntityType, entity.Id.ToString(), AuditActions.ExceptionAssigned,
            $"Exception {entity.ExceptionCode} assigned to {newAnalyst}.",
            _currentUser.DisplayName, previousAnalyst, newAnalyst, ct);

        if (previousStatus != entity.Status)
        {
            await _audit.LogAsync(EntityType, entity.Id.ToString(), AuditActions.ExceptionStatusChanged,
                $"Exception {entity.ExceptionCode} status changed from {previousStatus} to {entity.Status} on assignment.",
                _currentUser.DisplayName, previousStatus.ToString(), entity.Status.ToString(), ct);
        }

        return await LoadDtoAsync(entity.Id, ct);
    }

    public async Task<ExceptionDto> UpdateSeverityAsync(Guid id, UpdateExceptionSeverityRequest request, CancellationToken ct = default)
    {
        await _severityValidator.ValidateRequestAsync(request, ct);

        var entity = await LoadEntityAsync(id, ct);
        if (ExceptionPolicy.TerminalStatuses.Contains(entity.Status))
        {
            throw new ConflictException($"Exception {entity.ExceptionCode} is {entity.Status} and its priority cannot be changed.");
        }

        if (entity.Severity == request.Severity)
        {
            return entity.ToDto();
        }

        var previous = entity.Severity;
        entity.Severity = request.Severity;
        entity.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(EntityType, entity.Id.ToString(), AuditActions.ExceptionPriorityChanged,
            $"Exception {entity.ExceptionCode} priority changed from {previous} to {request.Severity}.",
            _currentUser.DisplayName, previous.ToString(), request.Severity.ToString(), ct);

        return await LoadDtoAsync(entity.Id, ct);
    }

    public async Task<ExceptionDto> UpdateStatusAsync(Guid id, UpdateExceptionStatusRequest request, CancellationToken ct = default)
    {
        await _statusValidator.ValidateRequestAsync(request, ct);

        if (request.Status == ExceptionStatus.Resolved)
        {
            throw new ValidationException("Use the resolve endpoint with a resolution reason and notes to resolve an exception.");
        }

        var entity = await LoadEntityAsync(id, ct);
        if (!ExceptionPolicy.CanTransition(entity.Status, request.Status))
        {
            throw new InvalidExceptionTransitionException(entity.Status, request.Status);
        }

        if (request.Status == ExceptionStatus.Investigating && string.IsNullOrEmpty(entity.AssignedAnalystId))
        {
            throw new ValidationException("Assign the exception to an analyst before moving it to Investigating.");
        }

        var previous = entity.Status;
        var now = DateTime.UtcNow;
        entity.Status = request.Status;
        entity.UpdatedAtUtc = now;

        if (!string.IsNullOrWhiteSpace(request.Note))
        {
            _db.ExceptionNotes.Add(new ExceptionNote
            {
                Id = Guid.NewGuid(),
                PaymentExceptionId = entity.Id,
                AuthorId = _currentUser.UserId ?? "system",
                AuthorName = _currentUser.DisplayName,
                Note = request.Note.Trim(),
                CreatedAtUtc = now
            });
        }

        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(EntityType, entity.Id.ToString(), AuditActions.ExceptionStatusChanged,
            $"Exception {entity.ExceptionCode} status changed from {previous} to {entity.Status}." +
            (string.IsNullOrWhiteSpace(request.Note) ? string.Empty : $" Note: {request.Note.Trim()}"),
            _currentUser.DisplayName, previous.ToString(), entity.Status.ToString(), ct);

        if (!string.IsNullOrWhiteSpace(request.Note))
        {
            await _audit.LogAsync(EntityType, entity.Id.ToString(), AuditActions.ExceptionNoteAdded,
                $"Investigation note added to exception {entity.ExceptionCode} while changing status to {entity.Status}.",
                _currentUser.DisplayName, null, null, ct);
        }

        return await LoadDtoAsync(entity.Id, ct);
    }

    public async Task<ExceptionNoteDto> AddNoteAsync(Guid id, AddExceptionNoteRequest request, CancellationToken ct = default)
    {
        await _noteValidator.ValidateRequestAsync(request, ct);

        var entity = await LoadEntityAsync(id, ct);
        if (ExceptionPolicy.TerminalStatuses.Contains(entity.Status))
        {
            throw new ConflictException($"Exception {entity.ExceptionCode} is {entity.Status}; notes can no longer be added.");
        }

        var note = new ExceptionNote
        {
            Id = Guid.NewGuid(),
            PaymentExceptionId = entity.Id,
            AuthorId = _currentUser.UserId ?? "system",
            AuthorName = _currentUser.DisplayName,
            Note = request.Note.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };

        entity.UpdatedAtUtc = note.CreatedAtUtc;
        _db.ExceptionNotes.Add(note);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(EntityType, entity.Id.ToString(), AuditActions.ExceptionNoteAdded,
            $"Investigation note added to exception {entity.ExceptionCode}.", _currentUser.DisplayName, null, null, ct);

        return note.ToDto();
    }

    public async Task<ExceptionDto> ResolveAsync(Guid id, ResolveExceptionRequest request, CancellationToken ct = default)
    {
        await _resolveValidator.ValidateRequestAsync(request, ct);

        var entity = await LoadEntityAsync(id, ct);
        if (ExceptionPolicy.TerminalStatuses.Contains(entity.Status))
        {
            throw new ConflictException($"Exception {entity.ExceptionCode} is already {entity.Status}.");
        }

        var previous = entity.Status;
        var now = DateTime.UtcNow;
        entity.Status = ExceptionStatus.Resolved;
        entity.ResolutionReason = request.ResolutionReason.Trim();
        entity.ResolutionNotes = request.ResolutionNotes.Trim();
        entity.ResolvedAtUtc = now;
        entity.UpdatedAtUtc = now;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(EntityType, entity.Id.ToString(), AuditActions.ExceptionResolved,
            $"Exception {entity.ExceptionCode} resolved. Reason: {entity.ResolutionReason}.",
            _currentUser.DisplayName, previous.ToString(), ExceptionStatus.Resolved.ToString(), ct);

        return await LoadDtoAsync(entity.Id, ct);
    }

    private async Task<PaymentException> LoadEntityAsync(Guid id, CancellationToken ct)
    {
        var entity = await _db.PaymentExceptions
            .Include(e => e.Transaction)
            .Include(e => e.AssignedAnalyst)
            .Include(e => e.Notes)
            .FirstOrDefaultAsync(e => e.Id == id, ct);

        if (entity is null)
        {
            throw new NotFoundException($"Exception '{id}' was not found.");
        }

        return entity;
    }

    private async Task<ExceptionDto> LoadDtoAsync(Guid id, CancellationToken ct)
    {
        var entity = await _db.PaymentExceptions.AsNoTracking()
            .Include(e => e.Transaction)
            .Include(e => e.AssignedAnalyst)
            .Include(e => e.Notes)
            .FirstOrDefaultAsync(e => e.Id == id, ct);

        if (entity is null)
        {
            throw new NotFoundException($"Exception '{id}' was not found.");
        }

        return entity.ToDto();
    }

    private async Task<string> GenerateCodeAsync(CancellationToken ct)
    {
        // Sequence per calendar year: EXC-2026-0001, EXC-2026-0002, ...
        var year = DateTime.UtcNow.Year;
        var prefix = $"EXC-{year}-";
        var codes = await _db.PaymentExceptions.AsNoTracking()
            .Where(e => e.ExceptionCode.StartsWith(prefix))
            .Select(e => e.ExceptionCode)
            .ToListAsync(ct);

        var max = 0;
        foreach (var code in codes)
        {
            if (int.TryParse(code[prefix.Length..], out var number) && number > max)
            {
                max = number;
            }
        }

        return $"{prefix}{max + 1:D4}";
    }
}
