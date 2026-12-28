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

/// <summary>Read operations for payment transactions, including lifecycle history.</summary>
public class TransactionService : ITransactionService
{
    private readonly IApplicationDbContext _db;

    public TransactionService(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<PagedResult<TransactionDto>> GetTransactionsAsync(TransactionQuery query, CancellationToken ct = default)
    {
        var q = _db.Transactions.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(t => t.TransactionId.ToLower().Contains(term)
                             || t.ReferenceNumber.ToLower().Contains(term)
                             || t.CustomerReference.ToLower().Contains(term));
        }

        if (query.Status.HasValue)
        {
            q = q.Where(t => t.Status == query.Status.Value);
        }

        if (query.PaymentType.HasValue)
        {
            q = q.Where(t => t.PaymentType == query.PaymentType.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Currency))
        {
            var currency = query.Currency.Trim().ToUpperInvariant();
            q = q.Where(t => t.Currency == currency);
        }

        if (query.DateFrom.HasValue)
        {
            var from = DateTime.SpecifyKind(query.DateFrom.Value.ToUniversalTime(), DateTimeKind.Utc);
            q = q.Where(t => t.TransactionDateUtc >= from);
        }

        if (query.DateTo.HasValue)
        {
            var to = DateTime.SpecifyKind(query.DateTo.Value.ToUniversalTime(), DateTimeKind.Utc);
            q = q.Where(t => t.TransactionDateUtc <= to);
        }

        var ascending = string.Equals(query.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<Transaction> ordered = (query.SortBy?.ToLowerInvariant()) switch
        {
            // Cast to double only for ordering so the query also runs on SQLite test databases.
            "amount" => ascending ? q.OrderBy(t => (double)t.Amount) : q.OrderByDescending(t => (double)t.Amount),
            "transactiondate" => ascending ? q.OrderBy(t => t.TransactionDateUtc) : q.OrderByDescending(t => t.TransactionDateUtc),
            "createdat" => ascending ? q.OrderBy(t => t.CreatedAtUtc) : q.OrderByDescending(t => t.CreatedAtUtc),
            "status" => ascending ? q.OrderBy(t => t.Status) : q.OrderByDescending(t => t.Status),
            _ => q.OrderByDescending(t => t.TransactionDateUtc)
        };

        ordered = ordered.ThenBy(t => t.Id);

        var total = await ordered.CountAsync(ct);
        var items = await ordered
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(t => new TransactionDto
            {
                Id = t.Id,
                TransactionId = t.TransactionId,
                ReferenceNumber = t.ReferenceNumber,
                CustomerReference = t.CustomerReference,
                PaymentType = t.PaymentType,
                SourceAccountReference = t.SourceAccountReference,
                DestinationAccountReference = t.DestinationAccountReference,
                Amount = t.Amount,
                Currency = t.Currency,
                TransactionDateUtc = t.TransactionDateUtc,
                PaymentChannel = t.PaymentChannel,
                Status = t.Status,
                FailureReason = t.FailureReason,
                ProcessingReference = t.ProcessingReference,
                CreatedAtUtc = t.CreatedAtUtc,
                UpdatedAtUtc = t.UpdatedAtUtc,
                OpenExceptionCount = t.Exceptions.Count(e => e.Status != ExceptionStatus.Resolved && e.Status != ExceptionStatus.Rejected),
                RetryAttemptCount = t.RetryAttempts.Count()
            })
            .ToListAsync(ct);

        return new PagedResult<TransactionDto>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }

    public async Task<TransactionDetailDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var t = await _db.Transactions.AsNoTracking()
            .Include(x => x.StatusHistory)
            .Include(x => x.Exceptions).ThenInclude(e => e.AssignedAnalyst)
            .Include(x => x.RetryAttempts)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (t is null)
        {
            throw new NotFoundException($"Transaction '{id}' was not found.");
        }

        var openExceptions = t.Exceptions.Count(e => e.Status != ExceptionStatus.Resolved && e.Status != ExceptionStatus.Rejected);
        var attempts = t.RetryAttempts.Count;

        return new TransactionDetailDto
        {
            Transaction = t.ToDto(openExceptions, attempts),
            History = t.StatusHistory.OrderBy(h => h.ChangedAtUtc).Select(h => h.ToDto()).ToList(),
            Exceptions = t.Exceptions.OrderByDescending(e => e.CreatedAtUtc).Select(e => e.ToSummaryDto()).ToList(),
            RetryAttempts = t.RetryAttempts.OrderBy(a => a.AttemptNumber).Select(a => a.ToDto(t.ReferenceNumber)).ToList(),
            IsRetryEligible = PaymentPolicy.IsRetryEligible(t.Status, attempts),
            RetriesRemaining = Math.Max(0, PaymentPolicy.MaxRetryAttempts - attempts)
        };
    }

    public async Task<IReadOnlyList<TransactionHistoryDto>> GetHistoryAsync(Guid id, CancellationToken ct = default)
    {
        var exists = await _db.Transactions.AnyAsync(t => t.Id == id, ct);
        if (!exists)
        {
            throw new NotFoundException($"Transaction '{id}' was not found.");
        }

        var history = await _db.TransactionStatusHistory.AsNoTracking()
            .Where(h => h.TransactionId == id)
            .OrderBy(h => h.ChangedAtUtc)
            .ToListAsync(ct);

        return history.Select(h => h.ToDto()).ToList();
    }

    public async Task<IReadOnlyList<ExceptionSummaryDto>> GetExceptionsAsync(Guid id, CancellationToken ct = default)
    {
        var exists = await _db.Transactions.AnyAsync(t => t.Id == id, ct);
        if (!exists)
        {
            throw new NotFoundException($"Transaction '{id}' was not found.");
        }

        var exceptions = await _db.PaymentExceptions.AsNoTracking()
            .Include(e => e.AssignedAnalyst)
            .Where(e => e.TransactionId == id)
            .OrderByDescending(e => e.CreatedAtUtc)
            .ToListAsync(ct);

        return exceptions.Select(e => e.ToSummaryDto()).ToList();
    }
}
