namespace BankOps360.Application.Interfaces;

/// <summary>Information about the authenticated caller, derived from server-side claims.</summary>
public interface ICurrentUser
{
    string? UserId { get; }
    string UserName { get; }
    string DisplayName { get; }
    IReadOnlyCollection<string> Roles { get; }
    bool IsInRole(string role);
}

public static class Roles
{
    public const string Administrator = "Administrator";
    public const string OperationsAnalyst = "OperationsAnalyst";
    public const string Auditor = "Auditor";

    public static readonly string[] All = { Administrator, OperationsAnalyst, Auditor };

    /// <summary>Roles that may change operational records (transactions, exceptions, reconciliation).</summary>
    public const string Operations = Administrator + "," + OperationsAnalyst;
}
