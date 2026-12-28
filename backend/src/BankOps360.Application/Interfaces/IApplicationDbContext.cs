using BankOps360.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace BankOps360.Application.Interfaces;

/// <summary>
/// Abstraction over the EF Core context so application services do not depend on Infrastructure.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<ApplicationUser> Users { get; }
    DbSet<Transaction> Transactions { get; }
    DbSet<TransactionStatusHistory> TransactionStatusHistory { get; }
    DbSet<PaymentException> PaymentExceptions { get; }
    DbSet<ExceptionNote> ExceptionNotes { get; }
    DbSet<PaymentRetryAttempt> PaymentRetryAttempts { get; }
    DbSet<SettlementRecord> SettlementRecords { get; }
    DbSet<ReconciliationResult> ReconciliationResults { get; }
    DbSet<AuditLog> AuditLogs { get; }

    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Discards tracked changes after a failed database transaction.</summary>
    void ClearChangeTracker();
}
