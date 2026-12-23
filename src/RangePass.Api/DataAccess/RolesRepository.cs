using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace RangePass.Api.DataAccess;

/// <summary>Manages Identity roles through <see cref="RoleManager{TRole}"/>.</summary>
public sealed class RolesRepository
{
    private readonly RoleManager<IdentityRole> _roleManager;

    public RolesRepository(RoleManager<IdentityRole> roleManager)
    {
        _roleManager = roleManager;
    }

    public async Task<IdentityResult> AddRoleAsync(string roleName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleName);

        if (await _roleManager.RoleExistsAsync(roleName))
            return IdentityResult.Failed(new IdentityError { Code = "DuplicateRoleName", Description = "Role already exists." });

        return await _roleManager.CreateAsync(new IdentityRole(roleName));
    }

    public async Task<IdentityResult> RemoveRoleAsync(string roleName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleName);

        var role = await _roleManager.FindByNameAsync(roleName);
        if (role is null)
            return RoleNotFound();

        return await _roleManager.DeleteAsync(role);
    }

    public async Task<IdentityResult> UpdateRoleAsync(string roleId, string newRoleName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(newRoleName);

        var role = await _roleManager.FindByIdAsync(roleId);
        if (role is null)
            return RoleNotFound();

        // UpdateAsync also refreshes NormalizedName and rejects a name another role already has.
        role.Name = newRoleName;
        return await _roleManager.UpdateAsync(role);
    }

    public Task<List<IdentityRole>> GetAllRolesAsync()
        => _roleManager.Roles.OrderBy(role => role.Name).ToListAsync();

    public Task<IdentityRole?> GetRoleByIdAsync(string roleId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleId);
        return _roleManager.FindByIdAsync(roleId);
    }

    private static IdentityResult RoleNotFound()
        => IdentityResult.Failed(new IdentityError { Code = "RoleNotFound", Description = "Role not found." });
}
