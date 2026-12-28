using BankOps360.Application.Common;
using BankOps360.Application.DTOs.Audit;
using BankOps360.Application.Interfaces;
using BankOps360.Application.Mappings;
using BankOps360.Domain.Entities;
using BankOps360.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace BankOps360.Application.Services;

/// <summary>Append-only audit trail: records actions and provides read-only search.</summary>
public class AuditService : IAuditService
{
    private readonly IApplicationDbContext _db;

    public AuditService(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task LogAsync(string entityType, string entityId, string action, string description, string performedBy,
        string? previousValue = null, string? newValue = null, CancellationToken ct = default)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityType = entityType,
            EntityId = entityId,
            Action = action,
            PreviousValue = previousValue,
            NewValue = newValue,
            PerformedBy = string.IsNullOrWhiteSpace(performedBy) ? "system" : performedBy,
            TimestampUtc = DateTime.UtcNow,
            Description = description
        });
        await _db.SaveChangesAsync(ct);
    }

    public async Task<PagedResult<AuditLogDto>> SearchAsync(AuditQuery query, CancellationToken ct = default)
    {
        var q = _db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(a => a.Description.ToLower().Contains(term)
                             || a.EntityId.ToLower().Contains(term)
                             || a.PerformedBy.ToLower().Contains(term)
                             || a.Action.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            q = q.Where(a => a.EntityType == query.EntityType);
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            q = q.Where(a => a.Action == query.Action);
        }

        if (query.From.HasValue)
        {
            var from = query.From.Value.ToUniversalTime();
            q = q.Where(a => a.TimestampUtc >= from);
        }

        if (query.To.HasValue)
        {
            var to = query.To.Value.ToUniversalTime();
            q = q.Where(a => a.TimestampUtc <= to);
        }

        q = string.Equals(query.SortOrder, "asc", StringComparison.OrdinalIgnoreCase)
            ? q.OrderBy(a => a.TimestampUtc)
            : q.OrderByDescending(a => a.TimestampUtc);

        var total = await q.CountAsync(ct);
        var items = await q.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct);

        return new PagedResult<AuditLogDto>
        {
            Items = items.Select(a => a.ToDto()).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }

    public async Task<AuditLogDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var log = await _db.AuditLogs.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);
        if (log is null)
        {
            throw new NotFoundException($"Audit record '{id}' was not found.");
        }

        return log.ToDto();
    }

    public async Task<IReadOnlyList<AuditLogDto>> GetEntityHistoryAsync(string entityType, string entityId, CancellationToken ct = default)
    {
        var logs = await _db.AuditLogs.AsNoTracking()
            .Where(a => a.EntityType == entityType && a.EntityId == entityId)
            .OrderByDescending(a => a.TimestampUtc)
            .ToListAsync(ct);

        return logs.Select(a => a.ToDto()).ToList();
    }
}
