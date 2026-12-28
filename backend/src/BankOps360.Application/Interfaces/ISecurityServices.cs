using BankOps360.Application.DTOs.Auth;
using BankOps360.Application.DTOs.Users;

namespace BankOps360.Application.Interfaces;

/// <summary>Cookie-based authentication operations backed by ASP.NET Core Identity.</summary>
public interface IAuthenticationService
{
    /// <summary>Validates credentials and signs the user in with an authentication cookie.</summary>
    Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken ct = default);

    /// <summary>Signs the current user out.</summary>
    Task LogoutAsync();

    /// <summary>Returns the current authenticated user, or null for anonymous callers.</summary>
    Task<UserInfoDto?> GetCurrentUserAsync(CancellationToken ct = default);
}

/// <summary>User and role administration plus analyst lookup used by exception assignment.</summary>
public interface IIdentityService
{
    Task<IReadOnlyList<UserDto>> GetUsersAsync(CancellationToken ct = default);
    Task<UserDto> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default);
    Task<UserDto> ChangeRoleAsync(string userId, ChangeUserRoleRequest request, CancellationToken ct = default);
    Task<bool> UserExistsInRoleAsync(string userId, string role, CancellationToken ct = default);
    Task<string?> GetDisplayNameAsync(string userId, CancellationToken ct = default);
}

public class AuthResult
{
    public bool Succeeded { get; init; }
    public bool IsLockedOut { get; init; }
    public string? Error { get; init; }
    public UserInfoDto? User { get; init; }
}
