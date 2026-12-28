using BankOps360.Application.Common;

namespace BankOps360.Application.DTOs.Audit;

/// <summary>An append-only audit record.</summary>
public class AuditLogDto
{
    public Guid Id { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? PreviousValue { get; set; }
    public string? NewValue { get; set; }
    public string PerformedBy { get; set; } = string.Empty;
    public DateTime TimestampUtc { get; set; }
    public string Description { get; set; } = string.Empty;
}

/// <summary>Query parameters for GET /api/v1/audit.</summary>
public class AuditQuery : PagedQuery
{
    public string? Search { get; set; }
    public string? EntityType { get; set; }
    public string? Action { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}
