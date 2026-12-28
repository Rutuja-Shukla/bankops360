using System.ComponentModel.DataAnnotations;

namespace BankOps360.Application.DTOs.Auth;

/// <summary>Login request body.</summary>
public class LoginRequest
{
    /// <summary>Demo account email, for example admin@bankops360.demo.</summary>
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    /// <summary>Demo account password.</summary>
    [Required]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Information about the signed-in user.</summary>
public class UserInfoDto
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
}

/// <summary>Response returned by POST /api/v1/auth/csrf. The token must be sent in the X-XSRF-TOKEN header on writes.</summary>
public class CsrfTokenDto
{
    public string Token { get; set; } = string.Empty;
}
