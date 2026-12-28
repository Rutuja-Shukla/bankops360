using System.Security.Claims;
using BankOps360.Application.Interfaces;
using Microsoft.AspNetCore.Http;

namespace BankOps360.Infrastructure.Identity;

/// <summary>Reads the caller identity from the server-side authentication cookie principal.</summary>
public class CurrentUser : ICurrentUser
{
    public const string FullNameClaim = "full_name";

    private readonly IHttpContextAccessor _accessor;

    public CurrentUser(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    private ClaimsPrincipal? Principal => _accessor.HttpContext?.User;

    public string? UserId => Principal?.FindFirstValue(ClaimTypes.NameIdentifier);

    public string UserName => Principal?.Identity?.Name ?? "anonymous";

    public string DisplayName => Principal?.FindFirstValue(FullNameClaim) ?? UserName;

    public IReadOnlyCollection<string> Roles =>
        Principal?.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList() ?? new List<string>();

    public bool IsInRole(string role) => Principal?.IsInRole(role) ?? false;
}
