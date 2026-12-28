using BankOps360.Application.DTOs.Users;
using BankOps360.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankOps360.API.Controllers;

/// <summary>Demonstration user and role management (Administrator only).</summary>
[ApiController]
[Route("api/v1/users")]
[Authorize(Roles = Roles.Administrator)]
[Produces("application/json")]
public class UsersController : ControllerBase
{
    private readonly IIdentityService _identity;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _currentUser;

    public UsersController(IIdentityService identity, IAuditService audit, ICurrentUser currentUser)
    {
        _identity = identity;
        _audit = audit;
        _currentUser = currentUser;
    }

    /// <summary>Lists all demonstration users with their role.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<UserDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetAll(CancellationToken ct)
        => Ok(await _identity.GetUsersAsync(ct));

    /// <summary>Lists users who can be assigned to exceptions (analysts and administrators). Available to operations roles.</summary>
    [HttpGet("analysts")]
    [Authorize(Roles = Roles.Operations)]
    [ProducesResponseType(typeof(IReadOnlyList<UserDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetAnalysts(CancellationToken ct)
    {
        var users = await _identity.GetUsersAsync(ct);
        return Ok(users.Where(u => u.Role is Roles.OperationsAnalyst or Roles.Administrator).ToList());
    }

    /// <summary>Creates a new demonstration user with one role.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> Create([FromBody] CreateUserRequest request, CancellationToken ct)
    {
        var created = await _identity.CreateUserAsync(request, ct);
        await _audit.LogAsync("ApplicationUser", created.Id, AuditActions.UserCreated,
            $"User {created.Email} created with role {created.Role}.", _currentUser.DisplayName, null, created.Role, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Changes the role of a demonstration user. The last administrator cannot be changed.</summary>
    [HttpPut("{id}/role")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> ChangeRole(string id, [FromBody] ChangeUserRoleRequest request, CancellationToken ct)
    {
        var before = (await _identity.GetUsersAsync(ct)).FirstOrDefault(u => u.Id == id);
        var updated = await _identity.ChangeRoleAsync(id, request, ct);
        await _audit.LogAsync("ApplicationUser", updated.Id, AuditActions.UserRoleChanged,
            $"Role of user {updated.Email} changed from {before?.Role ?? "unknown"} to {updated.Role}.",
            _currentUser.DisplayName, before?.Role, updated.Role, ct);
        return Ok(updated);
    }
}
