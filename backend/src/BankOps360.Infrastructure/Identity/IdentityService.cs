using BankOps360.Application.Common;
using BankOps360.Application.DTOs.Users;
using BankOps360.Application.Interfaces;
using BankOps360.Domain.Entities;
using BankOps360.Domain.Exceptions;
using FluentValidation;
using ValidationException = BankOps360.Domain.Exceptions.ValidationException;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BankOps360.Infrastructure.Identity;

/// <summary>User and role administration backed by ASP.NET Core Identity.</summary>
public class IdentityService : IIdentityService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IValidator<CreateUserRequest> _createValidator;
    private readonly IValidator<ChangeUserRoleRequest> _roleValidator;

    public IdentityService(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IValidator<CreateUserRequest> createValidator,
        IValidator<ChangeUserRoleRequest> roleValidator)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _createValidator = createValidator;
        _roleValidator = roleValidator;
    }

    public async Task<IReadOnlyList<UserDto>> GetUsersAsync(CancellationToken ct = default)
    {
        var users = await _userManager.Users.AsNoTracking().OrderBy(u => u.Email).ToListAsync(ct);
        var result = new List<UserDto>();
        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            result.Add(new UserDto
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                FullName = user.FullName,
                Role = roles.FirstOrDefault() ?? string.Empty,
                CreatedAtUtc = user.CreatedAtUtc
            });
        }

        return result;
    }

    public async Task<UserDto> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        await _createValidator.ValidateRequestAsync(request, ct);

        var email = request.Email.Trim().ToLowerInvariant();
        if (await _userManager.FindByEmailAsync(email) is not null)
        {
            throw new ConflictException($"A user with email '{email}' already exists.");
        }

        if (!await _roleManager.RoleExistsAsync(request.Role))
        {
            throw new ValidationException($"Role '{request.Role}' does not exist.");
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = request.FullName.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };

        var created = await _userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            throw new ValidationException(string.Join(" ", created.Errors.Select(e => e.Description)));
        }

        var added = await _userManager.AddToRoleAsync(user, request.Role);
        if (!added.Succeeded)
        {
            await _userManager.DeleteAsync(user);
            throw new ValidationException(string.Join(" ", added.Errors.Select(e => e.Description)));
        }

        return new UserDto
        {
            Id = user.Id,
            Email = user.Email,
            FullName = user.FullName,
            Role = request.Role,
            CreatedAtUtc = user.CreatedAtUtc
        };
    }

    public async Task<UserDto> ChangeRoleAsync(string userId, ChangeUserRoleRequest request, CancellationToken ct = default)
    {
        await _roleValidator.ValidateRequestAsync(request, ct);

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            throw new NotFoundException($"User '{userId}' was not found.");
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        var currentRole = currentRoles.FirstOrDefault() ?? string.Empty;
        if (currentRole == request.Role)
        {
            return new UserDto
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                FullName = user.FullName,
                Role = currentRole,
                CreatedAtUtc = user.CreatedAtUtc
            };
        }

        if (currentRole == Roles.Administrator)
        {
            var admins = await _userManager.GetUsersInRoleAsync(Roles.Administrator);
            if (admins.Count <= 1)
            {
                throw new ConflictException("At least one administrator account must remain.");
            }
        }

        if (currentRoles.Count > 0)
        {
            var removed = await _userManager.RemoveFromRolesAsync(user, currentRoles);
            if (!removed.Succeeded)
            {
                throw new ValidationException(string.Join(" ", removed.Errors.Select(e => e.Description)));
            }
        }

        var added = await _userManager.AddToRoleAsync(user, request.Role);
        if (!added.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, currentRole);
            throw new ValidationException(string.Join(" ", added.Errors.Select(e => e.Description)));
        }

        return new UserDto
        {
            Id = user.Id,
            Email = user.Email ?? string.Empty,
            FullName = user.FullName,
            Role = request.Role,
            CreatedAtUtc = user.CreatedAtUtc
        };
    }

    public async Task<bool> UserExistsInRoleAsync(string userId, string role, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        return user is not null && await _userManager.IsInRoleAsync(user, role);
    }

    public async Task<string?> GetDisplayNameAsync(string userId, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        return user?.FullName;
    }
}
