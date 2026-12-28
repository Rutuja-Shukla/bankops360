using BankOps360.Application.Common;
using BankOps360.Application.DTOs.Audit;
using BankOps360.Application.DTOs.Dashboard;
using BankOps360.Application.DTOs.Exceptions;
using BankOps360.Application.DTOs.Reconciliation;
using BankOps360.Application.DTOs.Transactions;
using BankOps360.Domain.Enums;

namespace BankOps360.Application.Interfaces;

public interface ITransactionService
{
    Task<PagedResult<TransactionDto>> GetTransactionsAsync(TransactionQuery query, CancellationToken ct = default);
    Task<TransactionDetailDto> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<TransactionHistoryDto>> GetHistoryAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ExceptionSummaryDto>> GetExceptionsAsync(Guid id, CancellationToken ct = default);
}

public interface IExceptionManagementService
{
    Task<PagedResult<ExceptionDto>> GetExceptionsAsync(ExceptionQuery query, CancellationToken ct = default);
    Task<ExceptionDetailDto> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<ExceptionDto> CreateAsync(CreateExceptionRequest request, CancellationToken ct = default);
    Task<ExceptionDto> AssignAsync(Guid id, AssignExceptionRequest request, CancellationToken ct = default);
    Task<ExceptionDto> UpdateStatusAsync(Guid id, UpdateExceptionStatusRequest request, CancellationToken ct = default);
    Task<ExceptionDto> UpdateSeverityAsync(Guid id, UpdateExceptionSeverityRequest request, CancellationToken ct = default);
    Task<ExceptionNoteDto> AddNoteAsync(Guid id, AddExceptionNoteRequest request, CancellationToken ct = default);
    Task<ExceptionDto> ResolveAsync(Guid id, ResolveExceptionRequest request, CancellationToken ct = default);

    /// <summary>
    /// Creates an exception automatically for a failed transaction. Used by the retry workflow
    /// when a simulated retry fails and the payment has no open exception yet.
    /// </summary>
    Task<ExceptionDto> CreateAutomaticAsync(Guid transactionId, ExceptionCategory category, ExceptionSeverity severity, string description, CancellationToken ct = default);
}

public interface IPaymentRetryService
{
    Task<RetryResultDto> RetryAsync(Guid transactionId, string idempotencyKey, CancellationToken ct = default);
    Task<IReadOnlyList<RetryAttemptDto>> GetRetryHistoryAsync(Guid transactionId, CancellationToken ct = default);
    Task<PagedResult<RetryAttemptDto>> GetRetriesAsync(RetryQuery query, CancellationToken ct = default);
}

public interface IReconciliationService
{
    Task<ImportResultDto> ImportAsync(Stream csvStream, string fileName, CancellationToken ct = default);
    Task<PagedResult<ReconciliationResultDto>> GetResultsAsync(ReconciliationQuery query, CancellationToken ct = default);
    Task<ReconciliationDetailDto> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<ReconciliationResultDto> ResolveAsync(Guid id, ResolveReconciliationRequest request, CancellationToken ct = default);
    Task<string> GenerateSampleCsvAsync(CancellationToken ct = default);
}

public interface IAuditService
{
    Task LogAsync(string entityType, string entityId, string action, string description, string performedBy,
        string? previousValue = null, string? newValue = null, CancellationToken ct = default);
    Task<PagedResult<AuditLogDto>> SearchAsync(AuditQuery query, CancellationToken ct = default);
    Task<AuditLogDto> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLogDto>> GetEntityHistoryAsync(string entityType, string entityId, CancellationToken ct = default);
}

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken ct = default);
    Task<TransactionTrendsDto> GetTransactionTrendsAsync(int days = 14, CancellationToken ct = default);
    Task<ExceptionBreakdownDto> GetExceptionBreakdownAsync(CancellationToken ct = default);
    Task<IReadOnlyList<AuditLogDto>> GetRecentActivitiesAsync(int count = 10, CancellationToken ct = default);
}

public record RetrySimulationResult(bool Succeeded, string Message, string? FailureReason);

/// <summary>Deterministic payment simulator. No real payment is ever initiated.</summary>
public interface IPaymentSimulator
{
    RetrySimulationResult SimulateRetry(Domain.Entities.Transaction transaction, int attemptNumber, Domain.Enums.ExceptionCategory category);
}

public static class AuditActions
{
    public const string LoginSucceeded = "LoginSucceeded";
    public const string LoginFailed = "LoginFailed";
    public const string Logout = "Logout";
    public const string UserCreated = "UserCreated";
    public const string UserRoleChanged = "UserRoleChanged";
    public const string TransactionStatusChanged = "TransactionStatusChanged";
    public const string ExceptionCreated = "ExceptionCreated";
    public const string ExceptionAssigned = "ExceptionAssigned";
    public const string ExceptionPriorityChanged = "ExceptionPriorityChanged";
    public const string ExceptionStatusChanged = "ExceptionStatusChanged";
    public const string ExceptionNoteAdded = "ExceptionNoteAdded";
    public const string ExceptionResolved = "ExceptionResolved";
    public const string PaymentRetrySucceeded = "PaymentRetrySucceeded";
    public const string PaymentRetryFailed = "PaymentRetryFailed";
    public const string SettlementImport = "SettlementImport";
    public const string ReconciliationCompleted = "ReconciliationCompleted";
    public const string ReconciliationResolved = "ReconciliationResolved";

    public static readonly string[] All =
    {
        LoginSucceeded, LoginFailed, Logout, UserCreated, UserRoleChanged, TransactionStatusChanged,
        ExceptionCreated, ExceptionAssigned, ExceptionPriorityChanged, ExceptionStatusChanged,
        ExceptionNoteAdded, ExceptionResolved, PaymentRetrySucceeded, PaymentRetryFailed,
        SettlementImport, ReconciliationCompleted, ReconciliationResolved
    };
}
