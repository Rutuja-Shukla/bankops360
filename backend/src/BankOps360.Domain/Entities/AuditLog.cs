namespace BankOps360.Domain.Entities;

/// <summary>
/// Append-only audit record. The application never updates or deletes these rows;
/// the DbContext enforces this rule.
/// </summary>
public class AuditLog
{
    public Guid Id { get; set; }

    public string EntityType { get; set; } = string.Empty;

    public string EntityId { get; set; } = string.Empty;

    public string Action { get; set; } = string.Empty;

    public string? PreviousValue { get; set; }

    public string? NewValue { get; set; }

    public string PerformedBy { get; set; } = "system";

    public DateTime TimestampUtc { get; set; }

    public string Description { get; set; } = string.Empty;
}
