using BankOps360.Application.DTOs.Users;
using BankOps360.Application.Interfaces;
using BankOps360.Domain.Entities;
using BankOps360.Domain.Enums;
using BankOps360.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BankOps360.UnitTests;

/// <summary>
/// Isolated SQLite in-memory database per test. SQLite is relational, so foreign keys,
/// unique indexes and transactions behave like they do on PostgreSQL.
/// </summary>
public sealed class SqliteTestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;

    public SqliteTestDatabase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;
        Context = new AppDbContext(options);
        Context.Database.EnsureCreated();

        // The same demo users exist in the in-memory directory (FakeIdentityService) and in the database,
        // so foreign keys such as PaymentException.AssignedAnalystId are satisfied.
        Context.Users.AddRange(
            new ApplicationUser { Id = "analyst-1", UserName = "analyst@bankops360.demo", Email = "analyst@bankops360.demo", FullName = "Priya Sharma", CreatedAtUtc = DateTime.UtcNow },
            new ApplicationUser { Id = "analyst-2", UserName = "analyst2@bankops360.demo", Email = "analyst2@bankops360.demo", FullName = "Daniel Okafor", CreatedAtUtc = DateTime.UtcNow },
            new ApplicationUser { Id = "admin-1", UserName = "admin@bankops360.demo", Email = "admin@bankops360.demo", FullName = "Aarav Mehta", CreatedAtUtc = DateTime.UtcNow },
            new ApplicationUser { Id = "auditor-1", UserName = "auditor@bankops360.demo", Email = "auditor@bankops360.demo", FullName = "Sofia Alvarez", CreatedAtUtc = DateTime.UtcNow });
        Context.SaveChanges();
    }

    public AppDbContext Context { get; }

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
    }
}

public sealed class FakeCurrentUser : ICurrentUser
{
    public FakeCurrentUser(string userId = "user-1", string name = "Priya Sharma", params string[] roles)
    {
        UserId = userId;
        DisplayName = name;
        UserName = name;
        Roles = roles.Length == 0 ? new[] { BankOps360.Application.Interfaces.Roles.OperationsAnalyst } : roles.ToList();
    }

    public string? UserId { get; }
    public string UserName { get; }
    public string DisplayName { get; }
    public IReadOnlyCollection<string> Roles { get; }
    public bool IsInRole(string role) => Roles.Contains(role);
}

/// <summary>In-memory user directory used by exception assignment tests.</summary>
public sealed class FakeIdentityService : IIdentityService
{
    private readonly List<UserDto> _users = new()
    {
        new UserDto { Id = "analyst-1", Email = "analyst@bankops360.demo", FullName = "Priya Sharma", Role = Roles.OperationsAnalyst },
        new UserDto { Id = "analyst-2", Email = "analyst2@bankops360.demo", FullName = "Daniel Okafor", Role = Roles.OperationsAnalyst },
        new UserDto { Id = "admin-1", Email = "admin@bankops360.demo", FullName = "Aarav Mehta", Role = Roles.Administrator },
        new UserDto { Id = "auditor-1", Email = "auditor@bankops360.demo", FullName = "Sofia Alvarez", Role = Roles.Auditor }
    };

    public Task<IReadOnlyList<UserDto>> GetUsersAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<UserDto>>(_users);

    public Task<UserDto> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default)
        => throw new NotSupportedException();

    public Task<UserDto> ChangeRoleAsync(string userId, ChangeUserRoleRequest request, CancellationToken ct = default)
        => throw new NotSupportedException();

    public Task<bool> UserExistsInRoleAsync(string userId, string role, CancellationToken ct = default)
        => Task.FromResult(_users.Any(u => u.Id == userId && u.Role == role));

    public Task<string?> GetDisplayNameAsync(string userId, CancellationToken ct = default)
        => Task.FromResult(_users.FirstOrDefault(u => u.Id == userId)?.FullName);
}

public static class TestData
{
    public static Transaction NewTransaction(
        PaymentStatus status = PaymentStatus.Failed,
        string reference = "PAY-20261228-0001",
        decimal amount = 1250.00m,
        string currency = "USD",
        PaymentType type = PaymentType.DomesticTransfer,
        DateTime? date = null,
        string? failureReason = "Technical failure at payment gateway")
    {
        var at = date ?? new DateTime(2026, 12, 28, 9, 0, 0, DateTimeKind.Utc);
        var tx = new Transaction
        {
            Id = Guid.NewGuid(),
            TransactionId = $"TXN-{reference}",
            ReferenceNumber = reference,
            CustomerReference = "CUST-0001",
            PaymentType = type,
            SourceAccountReference = "ACC-SYN-100001",
            DestinationAccountReference = "ACC-SYN-200001",
            Amount = amount,
            Currency = currency,
            TransactionDateUtc = at,
            PaymentChannel = PaymentChannel.InternetBanking,
            Status = status,
            FailureReason = status == PaymentStatus.Failed ? failureReason : null,
            ProcessingReference = "PROC-TEST-0001",
            CreatedAtUtc = at,
            UpdatedAtUtc = at
        };

        tx.StatusHistory.Add(new TransactionStatusHistory
        {
            Id = Guid.NewGuid(),
            TransactionId = tx.Id,
            FromStatus = null,
            ToStatus = PaymentStatus.Pending,
            Reason = "Payment accepted.",
            ChangedBy = "Payment Gateway",
            ChangedAtUtc = at
        });
        tx.StatusHistory.Add(new TransactionStatusHistory
        {
            Id = Guid.NewGuid(),
            TransactionId = tx.Id,
            FromStatus = PaymentStatus.Pending,
            ToStatus = status,
            Reason = "Test setup.",
            ChangedBy = "Payment Processor",
            ChangedAtUtc = at.AddMinutes(1)
        });

        return tx;
    }

    public static PaymentException NewException(
        Transaction tx,
        ExceptionCategory category = ExceptionCategory.TechnicalFailure,
        ExceptionSeverity severity = ExceptionSeverity.High,
        ExceptionStatus status = ExceptionStatus.Open,
        string code = "EXC-2026-0001",
        string? assignedAnalystId = null)
    {
        return new PaymentException
        {
            Id = Guid.NewGuid(),
            ExceptionCode = code,
            TransactionId = tx.Id,
            Transaction = tx,
            Category = category,
            Severity = severity,
            Description = $"Exception for payment {tx.ReferenceNumber}.",
            RootCause = tx.FailureReason,
            Status = status,
            AssignedAnalystId = assignedAnalystId,
            CreatedAtUtc = tx.CreatedAtUtc.AddMinutes(2),
            UpdatedAtUtc = tx.CreatedAtUtc.AddMinutes(2)
        };
    }
}
