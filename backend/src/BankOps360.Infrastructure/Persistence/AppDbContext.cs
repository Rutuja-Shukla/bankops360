using BankOps360.Application.Interfaces;
using BankOps360.Domain.Entities;
using BankOps360.Domain.Enums;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BankOps360.Infrastructure.Persistence;

/// <summary>
/// EF Core context for both Identity (users, roles) and the BankOps 360 operational data.
/// Enum values are stored as strings and monetary values use decimal(18,2).
/// </summary>
public class AppDbContext : IdentityDbContext<ApplicationUser>, IApplicationDbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<TransactionStatusHistory> TransactionStatusHistory => Set<TransactionStatusHistory>();
    public DbSet<PaymentException> PaymentExceptions => Set<PaymentException>();
    public DbSet<ExceptionNote> ExceptionNotes => Set<ExceptionNote>();
    public DbSet<PaymentRetryAttempt> PaymentRetryAttempts => Set<PaymentRetryAttempt>();
    public DbSet<SettlementRecord> SettlementRecords => Set<SettlementRecord>();
    public DbSet<ReconciliationResult> ReconciliationResults => Set<ReconciliationResult>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public void ClearChangeTracker() => ChangeTracker.Clear();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.FullName).IsRequired().HasMaxLength(150);
        });

        builder.Entity<Transaction>(e =>
        {
            e.ToTable("Transactions");
            e.HasKey(t => t.Id);
            e.Property(t => t.TransactionId).IsRequired().HasMaxLength(40);
            e.Property(t => t.ReferenceNumber).IsRequired().HasMaxLength(60);
            e.Property(t => t.CustomerReference).IsRequired().HasMaxLength(40);
            e.Property(t => t.SourceAccountReference).IsRequired().HasMaxLength(40);
            e.Property(t => t.DestinationAccountReference).IsRequired().HasMaxLength(40);
            e.Property(t => t.Amount).HasPrecision(18, 2).IsRequired();
            e.Property(t => t.Currency).IsRequired().HasMaxLength(3);
            e.Property(t => t.FailureReason).HasMaxLength(500);
            e.Property(t => t.ProcessingReference).HasMaxLength(120);
            e.Property(t => t.PaymentType).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(t => t.PaymentChannel).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(t => t.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(t => t.CreatedAtUtc).IsRequired();
            e.Property(t => t.UpdatedAtUtc).IsRequired();
            e.Property(t => t.TransactionDateUtc).IsRequired();

            e.HasIndex(t => t.TransactionId).IsUnique();
            e.HasIndex(t => t.ReferenceNumber).IsUnique();
            e.HasIndex(t => t.Status);
            e.HasIndex(t => t.TransactionDateUtc);
            e.HasIndex(t => t.Currency);
        });

        builder.Entity<TransactionStatusHistory>(e =>
        {
            e.ToTable("TransactionStatusHistory");
            e.HasKey(h => h.Id);
            e.Property(h => h.FromStatus).HasConversion<string>().HasMaxLength(30);
            e.Property(h => h.ToStatus).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(h => h.Reason).IsRequired().HasMaxLength(500);
            e.Property(h => h.ChangedBy).IsRequired().HasMaxLength(150);
            e.HasOne(h => h.Transaction)
                .WithMany(t => t.StatusHistory)
                .HasForeignKey(h => h.TransactionId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(h => new { h.TransactionId, h.ChangedAtUtc });
        });

        builder.Entity<PaymentException>(e =>
        {
            e.ToTable("PaymentExceptions");
            e.HasKey(x => x.Id);
            e.Property(x => x.ExceptionCode).IsRequired().HasMaxLength(30);
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.Severity).HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(x => x.Description).IsRequired().HasMaxLength(1000);
            e.Property(x => x.RootCause).HasMaxLength(1000);
            e.Property(x => x.ResolutionReason).HasMaxLength(200);
            e.Property(x => x.ResolutionNotes).HasMaxLength(2000);

            e.HasIndex(x => x.ExceptionCode).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Severity);
            e.HasIndex(x => x.AssignedAnalystId);
            e.HasIndex(x => x.CreatedAtUtc);

            e.HasOne(x => x.Transaction)
                .WithMany(t => t.Exceptions)
                .HasForeignKey(x => x.TransactionId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.AssignedAnalyst)
                .WithMany()
                .HasForeignKey(x => x.AssignedAnalystId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ExceptionNote>(e =>
        {
            e.ToTable("ExceptionNotes");
            e.HasKey(n => n.Id);
            e.Property(n => n.AuthorId).IsRequired().HasMaxLength(450);
            e.Property(n => n.AuthorName).IsRequired().HasMaxLength(150);
            e.Property(n => n.Note).IsRequired().HasMaxLength(2000);
            e.HasOne(n => n.PaymentException)
                .WithMany(x => x.Notes)
                .HasForeignKey(n => n.PaymentExceptionId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(n => new { n.PaymentExceptionId, n.CreatedAtUtc });
        });

        builder.Entity<PaymentRetryAttempt>(e =>
        {
            e.ToTable("PaymentRetryAttempts");
            e.HasKey(a => a.Id);
            e.Property(a => a.IdempotencyKey).IsRequired().HasMaxLength(100);
            e.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(a => a.OutcomeMessage).IsRequired().HasMaxLength(500);
            e.Property(a => a.RequestedBy).IsRequired().HasMaxLength(150);

            // Idempotency: the same key can be stored only once per transaction.
            e.HasIndex(a => new { a.TransactionId, a.IdempotencyKey }).IsUnique();
            // Only one attempt with a given number per transaction (also blocks concurrent retries).
            e.HasIndex(a => new { a.TransactionId, a.AttemptNumber }).IsUnique();

            e.HasOne(a => a.Transaction)
                .WithMany(t => t.RetryAttempts)
                .HasForeignKey(a => a.TransactionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<SettlementRecord>(e =>
        {
            e.ToTable("SettlementRecords");
            e.HasKey(s => s.Id);
            e.Property(s => s.SettlementId).IsRequired().HasMaxLength(64);
            e.Property(s => s.ExternalReference).IsRequired().HasMaxLength(100);
            e.Property(s => s.TransactionReference).IsRequired().HasMaxLength(100);
            e.Property(s => s.Amount).HasPrecision(18, 2).IsRequired();
            e.Property(s => s.Currency).IsRequired().HasMaxLength(3);
            e.Property(s => s.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(s => s.SourceSystem).IsRequired().HasMaxLength(60);
            // ExternalReference is intentionally NOT unique so duplicate references can be detected and reported.
            e.HasIndex(s => s.ExternalReference);
            e.HasIndex(s => s.TransactionReference);
            e.HasIndex(s => s.ImportBatchId);
        });

        builder.Entity<ReconciliationResult>(e =>
        {
            e.ToTable("ReconciliationResults");
            e.HasKey(r => r.Id);
            e.Property(r => r.TransactionReference).IsRequired().HasMaxLength(100);
            e.Property(r => r.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(r => r.InternalAmount).HasPrecision(18, 2);
            e.Property(r => r.SettlementAmount).HasPrecision(18, 2);
            e.Property(r => r.AmountDifference).HasPrecision(18, 2);
            e.Property(r => r.Currency).IsRequired().HasMaxLength(3);
            e.Property(r => r.Description).IsRequired().HasMaxLength(1000);
            e.Property(r => r.ResolutionNotes).HasMaxLength(2000);
            e.Property(r => r.ResolvedBy).HasMaxLength(150);

            e.HasOne(r => r.SettlementRecord)
                .WithMany(s => s.ReconciliationResults)
                .HasForeignKey(r => r.SettlementRecordId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(r => r.Transaction)
                .WithMany(t => t.ReconciliationResults)
                .HasForeignKey(r => r.TransactionId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(r => r.Status);
            e.HasIndex(r => r.IsResolved);
            e.HasIndex(r => r.ImportBatchId);
            e.HasIndex(r => r.TransactionId);
        });

        builder.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLogs");
            e.HasKey(a => a.Id);
            e.Property(a => a.EntityType).IsRequired().HasMaxLength(60);
            e.Property(a => a.EntityId).IsRequired().HasMaxLength(100);
            e.Property(a => a.Action).IsRequired().HasMaxLength(80);
            e.Property(a => a.PreviousValue).HasMaxLength(500);
            e.Property(a => a.NewValue).HasMaxLength(500);
            e.Property(a => a.PerformedBy).IsRequired().HasMaxLength(150);
            e.Property(a => a.Description).IsRequired().HasMaxLength(1000);
            e.HasIndex(a => a.TimestampUtc);
            e.HasIndex(a => new { a.EntityType, a.EntityId });
            e.HasIndex(a => a.Action);
            e.HasIndex(a => a.EntityType);
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // Audit records are append-only: once written they can never be changed or removed.
        foreach (var entry in ChangeTracker.Entries<AuditLog>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException("Audit records are append-only and cannot be modified or deleted.");
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
