using System.Security.Claims;
using BankOps360.Application.DTOs.Auth;
using BankOps360.Application.Interfaces;
using BankOps360.Domain.Entities;
using IAuthenticationService = BankOps360.Application.Interfaces.IAuthenticationService;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace BankOps360.Infrastructure.Identity;

/// <summary>
/// Cookie-based authentication with ASP.NET Core Identity. Credentials are verified on the server;
/// the browser only receives an HttpOnly authentication cookie.
/// </summary>
public class AuthenticationService : IAuthenticationService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IHttpContextAccessor _accessor;
    private readonly ILogger<AuthenticationService> _logger;

    public AuthenticationService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IHttpContextAccessor accessor,
        ILogger<AuthenticationService> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _accessor = accessor;
        _logger = logger;
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            return new AuthResult { Succeeded = false, Error = "Invalid email or password." };
        }

        var result = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            _logger.LogWarning("Login blocked for locked-out demo account {Email}.", user.Email);
            return new AuthResult { Succeeded = false, IsLockedOut = true, Error = "This account is temporarily locked because of too many failed attempts. Try again later." };
        }

        if (!result.Succeeded)
        {
            return new AuthResult { Succeeded = false, Error = "Invalid email or password." };
        }

        var principal = await _signInManager.CreateUserPrincipalAsync(user);
        if (principal.Identity is ClaimsIdentity identity && !identity.HasClaim(c => c.Type == CurrentUser.FullNameClaim))
        {
            identity.AddClaim(new Claim(CurrentUser.FullNameClaim, user.FullName));
        }

        var httpContext = _accessor.HttpContext ?? throw new InvalidOperationException("No HTTP context is available for sign-in.");

        await httpContext.SignInAsync(IdentityConstants.ApplicationScheme, principal, new AuthenticationProperties
        {
            IsPersistent = false,
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
        });

        var roles = await _userManager.GetRolesAsync(user);
        _logger.LogInformation("Demo user {Email} signed in with roles {Roles}.", user.Email, string.Join(",", roles));

        return new AuthResult
        {
            Succeeded = true,
            User = new UserInfoDto
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                FullName = user.FullName,
                Roles = roles.ToList()
            }
        };
    }

    public async Task LogoutAsync()
    {
        var httpContext = _accessor.HttpContext;
        if (httpContext is not null)
        {
            await httpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        }
    }

    public async Task<UserInfoDto?> GetCurrentUserAsync(CancellationToken ct = default)
    {
        var principal = _accessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return null;
        }

        var roles = await _userManager.GetRolesAsync(user);
        return new UserInfoDto
        {
            Id = user.Id,
            Email = user.Email ?? string.Empty,
            FullName = user.FullName,
            Roles = roles.ToList()
        };
    }
}
