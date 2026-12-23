using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using RangePass.Api.Data;
using RangePass.Api.DataAccess;

namespace RangePass.Api.Tests;

public sealed class UserRolesRepositoryTests(ApiFactory factory) : IClassFixture<ApiFactory>, IDisposable
{
    private readonly IServiceScope _scope = factory.Services.CreateScope();

    private UserRolesRepository Repository => _scope.ServiceProvider.GetRequiredService<UserRolesRepository>();
    private UserManager<ApplicationUser> Users => _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    private RoleManager<IdentityRole> Roles => _scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

    [Fact]
    public async Task GetUserRoles_ReturnsTheUsersRoles()
    {
        var user = await CreateUserAsync();
        var roleA = await CreateRoleAsync();
        var roleB = await CreateRoleAsync();
        (await Users.AddToRolesAsync(user, [roleA, roleB])).ThrowIfFailed();

        var roles = await Repository.GetUserRoles(user.Id);

        Assert.Equal(new[] { roleA, roleB }.Order(StringComparer.Ordinal), roles.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task GetUserRoles_ForUserWithNoRoles_IsEmpty()
    {
        var user = await CreateUserAsync();

        Assert.Empty(await Repository.GetUserRoles(user.Id));
    }

    [Fact]
    public async Task GetUserRoles_ForUnknownUser_IsEmpty()
    {
        Assert.Empty(await Repository.GetUserRoles(Guid.NewGuid().ToString()));
    }

    private async Task<ApplicationUser> CreateUserAsync()
    {
        var email = ApiClient.NewEmail();
        var user = new ApplicationUser { UserName = email, Email = email };
        (await Users.CreateAsync(user)).ThrowIfFailed();
        return user;
    }

    private async Task<string> CreateRoleAsync()
    {
        var name = $"Role-{Guid.NewGuid():N}";
        (await Roles.CreateAsync(new IdentityRole(name))).ThrowIfFailed();
        return name;
    }

    public void Dispose() => _scope.Dispose();
}
