using Microsoft.AspNetCore.Identity;
using RangePass.Api.Data;

namespace RangePass.Api.DataAccess;

/// <summary>Reads a user's roles (AspNetUserRoles) through <see cref="UserManager{TUser}"/>.</summary>
public sealed class UserRolesRepository
{
    private readonly UserManager<ApplicationUser> _userManager;

    public UserRolesRepository(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    /// <summary>
    /// The names of the user's roles, read from the database on every call, so a role change
    /// takes effect without the user signing in again. An unknown user has no roles.
    /// </summary>
    public async Task<IList<string>> GetUserRoles(string userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return [];

        return await _userManager.GetRolesAsync(user);
    }
}
