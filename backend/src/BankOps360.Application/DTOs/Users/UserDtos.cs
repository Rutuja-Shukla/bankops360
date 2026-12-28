using System.ComponentModel.DataAnnotations;

namespace BankOps360.Application.DTOs.Users;

/// <summary>A demonstration user account.</summary>
public class UserDto
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Request body for creating a user.</summary>
public class CreateUserRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(2), MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required, MinLength(10), MaxLength(100)]
    public string Password { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = string.Empty;
}

/// <summary>Request body for changing a user's role.</summary>
public class ChangeUserRoleRequest
{
    [Required]
    public string Role { get; set; } = string.Empty;
}
