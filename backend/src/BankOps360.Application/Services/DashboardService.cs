using BankOps360.Application.DTOs.Audit;
using BankOps360.Application.DTOs.Dashboard;
using BankOps360.Application.Interfaces;
using BankOps360.Application.Mappings;
using BankOps360.Domain.Enums;
using BankOps360.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace BankOps360.Application.Services;

/// <summary>
/// Calculates every dashboard metric from database records. Nothing on the dashboard is hardcoded.
/// </summary>
public class DashboardService : IDashboardService
{
    private readonly IApplicationDbContext _db;

    public DashboardService(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken ct = default)
    {
        // Amounts are aggregated in memory because the dataset is small (portfolio scale)
        // and this avoids provider-specific decimal aggregation behaviour.
        var transactions = await _db.Transactions.AsNoTracking()
            .Select(t => new
            {
                t.Id,
                t.TransactionId,
                t.ReferenceNumber,
                t.PaymentType,
                t.Amount,
                t.Currency,
                t.FailureReason,
                t.TransactionDateUtc,
                t.Status
            })
            .ToListAsync(ct);

        var exceptions = await _db.PaymentExceptions.AsNoTracking()
            .Select(e => new { e.Status })
            .ToListAsync(ct);

        var reconciliation = await _db.ReconciliationResults.AsNoTracking()
            .Select(r => new { r.Status, r.IsResolved })
            .ToListAsync(ct);

        var recentFailed = transactions
            .Where(t => t.Status == PaymentStatus.Failed)
            .OrderByDescending(t => t.TransactionDateUtc)
            .Take(5)
            .Select(t => new RecentFailedPaymentDto
            {
                Id = t.Id,
                TransactionId = t.TransactionId,
                ReferenceNumber = t.ReferenceNumber,
                PaymentType = t.PaymentType,
                Amount = t.Amount,
                Currency = t.Currency,
                FailureReason = t.FailureReason,
                TransactionDateUtc = t.TransactionDateUtc
            })
            .ToList();

        var highPriority = await _db.PaymentExceptions.AsNoTracking()
            .Include(e => e.Transaction)
            .Include(e => e.AssignedAnalyst)
            .Where(e => (e.Severity == ExceptionSeverity.Critical || e.Severity == ExceptionSeverity.High)
                        && e.Status != ExceptionStatus.Resolved && e.Status != ExceptionStatus.Rejected)
            .OrderBy(e => e.Severity)
            .ThenByDescending(e => e.CreatedAtUtc)
            .Take(5)
            .ToListAsync(ct);

        var total = transactions.Count;
        var completed = transactions.Count(t => t.Status == PaymentStatus.Completed);

        var reconciliationSummary = new ReconciliationSummaryDto
        {
            TotalResults = reconciliation.Count,
            Matched = reconciliation.Count(r => r.Status == ReconciliationStatus.Matched),
            AmountMismatch = reconciliation.Count(r => r.Status == ReconciliationStatus.AmountMismatch),
            MissingInternalTransaction = reconciliation.Count(r => r.Status == ReconciliationStatus.MissingInternalTransaction),
            MissingSettlementRecord = reconciliation.Count(r => r.Status == ReconciliationStatus.MissingSettlementRecord),
            PendingReview = reconciliation.Count(r => r.Status == ReconciliationStatus.PendingReview),
            Resolved = reconciliation.Count(r => r.Status != ReconciliationStatus.Matched && r.IsResolved)
        };

        return new DashboardSummaryDto
        {
            TotalTransactions = total,
            TotalTransactionValue = transactions.Sum(t => t.Amount),
            CompletedTransactions = completed,
            PendingTransactions = transactions.Count(t => t.Status == PaymentStatus.Pending),
            FailedTransactions = transactions.Count(t => t.Status == PaymentStatus.Failed),
            UnderReviewTransactions = transactions.Count(t => t.Status == PaymentStatus.UnderReview),
            ReversedTransactions = transactions.Count(t => t.Status == PaymentStatus.Reversed),
            OpenExceptions = exceptions.Count(e => ExceptionPolicy.IsOpen(e.Status)),
            ResolvedExceptions = exceptions.Count(e => e.Status == ExceptionStatus.Resolved),
            ReconciliationDiscrepancies = reconciliation.Count(r => r.Status != ReconciliationStatus.Matched),
            UnresolvedReconciliationDiscrepancies = reconciliation.Count(r => r.Status != ReconciliationStatus.Matched && !r.IsResolved),
            PaymentSuccessRate = total == 0 ? 0m : Math.Round(completed * 100m / total, 1),
            GeneratedAtUtc = DateTime.UtcNow,
            RecentFailedPayments = recentFailed,
            HighPriorityExceptions = highPriority.Select(e => new HighPriorityExceptionDto
            {
                Id = e.Id,
                ExceptionCode = e.ExceptionCode,
                TransactionReference = e.Transaction?.ReferenceNumber ?? string.Empty,
                Category = e.Category,
                Severity = e.Severity,
                Status = e.Status,
                AssignedAnalystName = e.AssignedAnalyst?.FullName,
                CreatedAtUtc = e.CreatedAtUtc
            }).ToList(),
            Reconciliation = reconciliationSummary
        };
    }

    public async Task<TransactionTrendsDto> GetTransactionTrendsAsync(int days = 14, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 1, 90);
        var todayUtc = DateTime.UtcNow.Date;
        var fromDate = todayUtc.AddDays(-(days - 1));

        var transactions = await _db.Transactions.AsNoTracking()
            .Select(t => new { t.TransactionDateUtc, t.Amount, t.Status })
            .ToListAsync(ct);

        var byDay = transactions
            .Where(t => t.TransactionDateUtc >= fromDate)
            .GroupBy(t => t.TransactionDateUtc.Date)
            .ToDictionary(g => g.Key, g => g.ToList());

        var daily = new List<TransactionTrendPointDto>();
        for (var date = fromDate; date <= todayUtc; date = date.AddDays(1))
        {
            byDay.TryGetValue(date, out var items);
            items ??= new();
            daily.Add(new TransactionTrendPointDto
            {
                Date = date,
                TransactionCount = items.Count,
                TotalValue = items.Sum(t => t.Amount),
                CompletedCount = items.Count(t => t.Status == PaymentStatus.Completed),
                FailedCount = items.Count(t => t.Status == PaymentStatus.Failed),
                PendingCount = items.Count(t => t.Status == PaymentStatus.Pending || t.Status == PaymentStatus.UnderReview)
            });
        }

        var statusDistribution = transactions
            .GroupBy(t => t.Status)
            .ToDictionary(g => g.Key, g => new { Count = g.Count(), TotalValue = g.Sum(x => x.Amount) });

        return new TransactionTrendsDto
        {
            Daily = daily,
            StatusDistribution = Enum.GetValues<PaymentStatus>().Select(status => new StatusCountDto
            {
                Label = status.ToString(),
                Count = statusDistribution.TryGetValue(status, out var data) ? data.Count : 0,
                TotalValue = statusDistribution.TryGetValue(status, out var data2) ? data2.TotalValue : 0m
            }).ToList()
        };
    }

    public async Task<ExceptionBreakdownDto> GetExceptionBreakdownAsync(CancellationToken ct = default)
    {
        var exceptions = await _db.PaymentExceptions.AsNoTracking()
            .Select(e => new { e.Category, e.Severity, e.Status })
            .ToListAsync(ct);

        var byCategory = Enum.GetValues<ExceptionCategory>().Select(category =>
        {
            var items = exceptions.Where(e => e.Category == category).ToList();
            return new ExceptionCategoryCountDto
            {
                Category = category,
                Total = items.Count,
                Open = items.Count(e => ExceptionPolicy.IsOpen(e.Status)),
                Resolved = items.Count(e => e.Status == ExceptionStatus.Resolved)
            };
        }).ToList();

        var bySeverity = Enum.GetValues<ExceptionSeverity>().Select(severity => new ExceptionSeverityCountDto
        {
            Severity = severity,
            Open = exceptions.Count(e => e.Severity == severity && ExceptionPolicy.IsOpen(e.Status))
        }).ToList();

        var byStatus = Enum.GetValues<ExceptionStatus>().Select(status => new ExceptionStatusCountDto
        {
            Status = status,
            Count = exceptions.Count(e => e.Status == status)
        }).ToList();

        return new ExceptionBreakdownDto
        {
            ByCategory = byCategory,
            BySeverity = bySeverity,
            ByStatus = byStatus
        };
    }

    public async Task<IReadOnlyList<AuditLogDto>> GetRecentActivitiesAsync(int count = 10, CancellationToken ct = default)
    {
        count = Math.Clamp(count, 1, 50);
        var logs = await _db.AuditLogs.AsNoTracking()
            .OrderByDescending(a => a.TimestampUtc)
            .Take(count)
            .ToListAsync(ct);

        return logs.Select(a => a.ToDto()).ToList();
    }
}
