namespace BankOps360.Domain.Entities;

/// <summary>An investigation note written by an operations analyst.</summary>
public class ExceptionNote
{
    public Guid Id { get; set; }

    public Guid PaymentExceptionId { get; set; }

    public PaymentException? PaymentException { get; set; }

    public string AuthorId { get; set; } = string.Empty;

    public string AuthorName { get; set; } = string.Empty;

    public string Note { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }
}
