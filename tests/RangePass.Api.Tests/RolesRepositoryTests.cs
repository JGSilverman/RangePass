using Microsoft.Extensions.DependencyInjection;
using RangePass.Api.DataAccess;

namespace RangePass.Api.Tests;

public sealed class RolesRepositoryTests(ApiFactory factory) : IClassFixture<ApiFactory>, IDisposable
{
    private readonly IServiceScope _scope = factory.Services.CreateScope();

    private RolesRepository Repository => _scope.ServiceProvider.GetRequiredService<RolesRepository>();

    private static string NewRoleName() => $"Role-{Guid.NewGuid():N}";

    [Fact]
    public async Task AddRole_CreatesTheRole()
    {
        var name = NewRoleName();

        var result = await Repository.AddRoleAsync(name);

        Assert.True(result.Succeeded);
        Assert.Contains(await Repository.GetAllRolesAsync(), role => role.Name == name);
    }

    [Fact]
    public async Task AddRole_WhenItExists_Fails()
    {
        var name = NewRoleName();
        await Repository.AddRoleAsync(name);

        var result = await Repository.AddRoleAsync(name);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.Description == "Role already exists.");
    }

    [Fact]
    public async Task AddRole_IsCaseInsensitive()
    {
        var name = NewRoleName();
        await Repository.AddRoleAsync(name);

        var result = await Repository.AddRoleAsync(name.ToUpperInvariant());

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task RemoveRole_DeletesTheRole()
    {
        var name = NewRoleName();
        await Repository.AddRoleAsync(name);

        var result = await Repository.RemoveRoleAsync(name);

        Assert.True(result.Succeeded);
        Assert.DoesNotContain(await Repository.GetAllRolesAsync(), role => role.Name == name);
    }

    [Fact]
    public async Task RemoveRole_WhenMissing_Fails()
    {
        var result = await Repository.RemoveRoleAsync(NewRoleName());

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.Description == "Role not found.");
    }

    [Fact]
    public async Task UpdateRole_RenamesTheRole()
    {
        var oldName = NewRoleName();
        var newName = NewRoleName();
        await Repository.AddRoleAsync(oldName);
        var role = (await Repository.GetAllRolesAsync()).Single(r => r.Name == oldName);

        var result = await Repository.UpdateRoleAsync(role.Id, newName);

        Assert.True(result.Succeeded);
        var renamed = await Repository.GetRoleByIdAsync(role.Id);
        Assert.Equal(newName, renamed!.Name);
        Assert.Equal(newName.ToUpperInvariant(), renamed.NormalizedName);
    }

    [Fact]
    public async Task UpdateRole_ToANameInUse_Fails()
    {
        var first = NewRoleName();
        var second = NewRoleName();
        await Repository.AddRoleAsync(first);
        await Repository.AddRoleAsync(second);
        var role = (await Repository.GetAllRolesAsync()).Single(r => r.Name == second);

        var result = await Repository.UpdateRoleAsync(role.Id, first);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task UpdateRole_WhenMissing_Fails()
    {
        var result = await Repository.UpdateRoleAsync(Guid.NewGuid().ToString(), NewRoleName());

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.Description == "Role not found.");
    }

    [Fact]
    public async Task GetRoleById_ReturnsTheRole_OrNull()
    {
        var name = NewRoleName();
        await Repository.AddRoleAsync(name);
        var role = (await Repository.GetAllRolesAsync()).Single(r => r.Name == name);

        Assert.Equal(name, (await Repository.GetRoleByIdAsync(role.Id))?.Name);
        Assert.Null(await Repository.GetRoleByIdAsync(Guid.NewGuid().ToString()));
    }

    [Fact]
    public async Task GetAllRoles_IsSortedByName()
    {
        await Repository.AddRoleAsync(NewRoleName());
        await Repository.AddRoleAsync(NewRoleName());

        var names = (await Repository.GetAllRolesAsync()).Select(role => role.Name).ToList();

        Assert.Equal(names.Order(StringComparer.Ordinal), names);
    }

    public void Dispose() => _scope.Dispose();
}
