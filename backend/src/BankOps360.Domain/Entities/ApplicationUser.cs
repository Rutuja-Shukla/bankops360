using Microsoft.AspNetCore.Identity;

namespace BankOps360.Domain.Entities;

/// <summary>
/// Application user backed by ASP.NET Core Identity. Only synthetic demonstration
/// identities are stored; no real customer or employee data is used.
/// </summary>
public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }
}
