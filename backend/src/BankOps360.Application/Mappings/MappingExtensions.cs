using BankOps360.Application.DTOs.Audit;
using BankOps360.Application.DTOs.Exceptions;
using BankOps360.Application.DTOs.Reconciliation;
using BankOps360.Application.DTOs.Transactions;
using BankOps360.Domain.Entities;

namespace BankOps360.Application.Mappings;

/// <summary>Entity to DTO projections. Controllers never return EF Core entities directly.</summary>
public static class MappingExtensions
{
    public static TransactionDto ToDto(this Transaction t, int openExceptionCount = 0, int retryAttemptCount = 0) => new()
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
        OpenExceptionCount = openExceptionCount,
        RetryAttemptCount = retryAttemptCount
    };

    public static TransactionHistoryDto ToDto(this TransactionStatusHistory h) => new()
    {
        Id = h.Id,
        FromStatus = h.FromStatus,
        ToStatus = h.ToStatus,
        Reason = h.Reason,
        ChangedBy = h.ChangedBy,
        ChangedAtUtc = h.ChangedAtUtc
    };

    public static ExceptionSummaryDto ToSummaryDto(this PaymentException e) => new()
    {
        Id = e.Id,
        ExceptionCode = e.ExceptionCode,
        Category = e.Category,
        Severity = e.Severity,
        Status = e.Status,
        AssignedAnalystName = e.AssignedAnalyst?.FullName,
        CreatedAtUtc = e.CreatedAtUtc
    };

    public static ExceptionDto ToDto(this PaymentException e) => new()
    {
        Id = e.Id,
        ExceptionCode = e.ExceptionCode,
        TransactionId = e.TransactionId,
        TransactionReference = e.Transaction?.ReferenceNumber ?? string.Empty,
        PaymentType = e.Transaction?.PaymentType ?? default,
        TransactionAmount = e.Transaction?.Amount ?? 0m,
        TransactionCurrency = e.Transaction?.Currency ?? "USD",
        TransactionStatus = e.Transaction?.Status ?? default,
        Category = e.Category,
        Severity = e.Severity,
        Description = e.Description,
        RootCause = e.RootCause,
        AssignedAnalystId = e.AssignedAnalystId,
        AssignedAnalystName = e.AssignedAnalyst?.FullName,
        Status = e.Status,
        ResolutionReason = e.ResolutionReason,
        ResolutionNotes = e.ResolutionNotes,
        CreatedAtUtc = e.CreatedAtUtc,
        UpdatedAtUtc = e.UpdatedAtUtc,
        ResolvedAtUtc = e.ResolvedAtUtc,
        NoteCount = e.Notes?.Count ?? 0
    };

    public static ExceptionNoteDto ToDto(this ExceptionNote n) => new()
    {
        Id = n.Id,
        AuthorId = n.AuthorId,
        AuthorName = n.AuthorName,
        Note = n.Note,
        CreatedAtUtc = n.CreatedAtUtc
    };

    public static RetryAttemptDto ToDto(this PaymentRetryAttempt a, string? transactionReference = null) => new()
    {
        Id = a.Id,
        TransactionId = a.TransactionId,
        TransactionReference = transactionReference ?? a.Transaction?.ReferenceNumber ?? string.Empty,
        AttemptNumber = a.AttemptNumber,
        Status = a.Status,
        OutcomeMessage = a.OutcomeMessage,
        IsSimulated = a.IsSimulated,
        RequestedBy = a.RequestedBy,
        RequestedAtUtc = a.RequestedAtUtc,
        CompletedAtUtc = a.CompletedAtUtc
    };

    public static AuditLogDto ToDto(this AuditLog a) => new()
    {
        Id = a.Id,
        EntityType = a.EntityType,
        EntityId = a.EntityId,
        Action = a.Action,
        PreviousValue = a.PreviousValue,
        NewValue = a.NewValue,
        PerformedBy = a.PerformedBy,
        TimestampUtc = a.TimestampUtc,
        Description = a.Description
    };

    public static ReconciliationResultDto ToDto(this ReconciliationResult r) => new()
    {
        Id = r.Id,
        ImportBatchId = r.ImportBatchId,
        ExternalReference = r.SettlementRecord?.ExternalReference,
        SettlementId = r.SettlementRecord?.SettlementId,
        TransactionReference = r.TransactionReference,
        TransactionId = r.TransactionId,
        SettlementRecordId = r.SettlementRecordId,
        Status = r.Status,
        InternalAmount = r.InternalAmount,
        SettlementAmount = r.SettlementAmount,
        AmountDifference = r.AmountDifference,
        Currency = r.Currency,
        Description = r.Description,
        IsResolved = r.IsResolved,
        ResolutionNotes = r.ResolutionNotes,
        ResolvedBy = r.ResolvedBy,
        ResolvedAtUtc = r.ResolvedAtUtc,
        CreatedAtUtc = r.CreatedAtUtc,
        UpdatedAtUtc = r.UpdatedAtUtc
    };

    public static SettlementRecordDto ToDto(this SettlementRecord s) => new()
    {
        Id = s.Id,
        SettlementId = s.SettlementId,
        ExternalReference = s.ExternalReference,
        TransactionReference = s.TransactionReference,
        Amount = s.Amount,
        Currency = s.Currency,
        SettlementDateUtc = s.SettlementDateUtc,
        Status = s.Status,
        SourceSystem = s.SourceSystem,
        SourceRowNumber = s.SourceRowNumber,
        CreatedAtUtc = s.CreatedAtUtc
    };
}
