using BankOps360.Application.Common;
using BankOps360.Application.DTOs.Auth;
using BankOps360.Application.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankOps360.API.Controllers;

/// <summary>Cookie-based authentication endpoints.</summary>
[ApiController]
[Route("api/v1/auth")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly IAuthenticationService _auth;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _currentUser;
    private readonly IValidator<LoginRequest> _loginValidator;
    private readonly IAntiforgery _antiforgery;

    public AuthController(
        IAuthenticationService auth,
        IAuditService audit,
        ICurrentUser currentUser,
        IValidator<LoginRequest> loginValidator,
        IAntiforgery antiforgery)
    {
        _auth = auth;
        _audit = audit;
        _currentUser = currentUser;
        _loginValidator = loginValidator;
        _antiforgery = antiforgery;
    }

    /// <summary>Signs a demonstration user in and sets the authentication cookie.</summary>
    /// <remarks>Seeded demo accounts: admin@bankops360.demo, analyst@bankops360.demo, auditor@bankops360.demo (see README for passwords).</remarks>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(UserInfoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserInfoDto>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        await _loginValidator.ValidateRequestAsync(request, ct);

        var result = await _auth.LoginAsync(request, ct);
        if (!result.Succeeded || result.User is null)
        {
            await _audit.LogAsync("ApplicationUser", request.Email.Trim().ToLowerInvariant(), AuditActions.LoginFailed,
                $"Failed sign-in attempt for '{request.Email.Trim()}'{(result.IsLockedOut ? " (account locked out)." : ".")}",
                request.Email.Trim(), null, null, ct);

            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Login failed", detail: result.Error ?? "Invalid email or password.");
        }

        await _audit.LogAsync("ApplicationUser", result.User.Id, AuditActions.LoginSucceeded,
            $"Demo user {result.User.Email} signed in successfully.", result.User.FullName, null, string.Join(",", result.User.Roles), ct);

        return Ok(result.User);
    }

    /// <summary>Signs the current user out and clears the authentication cookie.</summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var name = _currentUser.DisplayName;
        var id = _currentUser.UserId ?? "unknown";
        await _auth.LogoutAsync();
        await _audit.LogAsync("ApplicationUser", id, AuditActions.Logout, "Demo user signed out.", name, null, null, ct);
        return NoContent();
    }

    /// <summary>Returns the currently authenticated user and roles.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserInfoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserInfoDto>> Me(CancellationToken ct)
    {
        var user = await _auth.GetCurrentUserAsync(ct);
        if (user is null)
        {
            return Unauthorized();
        }

        return Ok(user);
    }

    /// <summary>Issues a CSRF token and sets the XSRF-TOKEN cookie. Send the returned token in the X-XSRF-TOKEN header on write requests.</summary>
    [HttpGet("csrf")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CsrfTokenDto), StatusCodes.Status200OK)]
    public ActionResult<CsrfTokenDto> Csrf()
    {
        var tokens = _antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new CsrfTokenDto { Token = tokens.RequestToken ?? string.Empty });
    }
}
