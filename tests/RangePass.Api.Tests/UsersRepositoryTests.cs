using Microsoft.Extensions.DependencyInjection;
using RangePass.Api.Data;
using RangePass.Api.DataAccess;

namespace RangePass.Api.Tests;

public sealed class UsersRepositoryTests(ApiFactory factory) : IClassFixture<ApiFactory>, IDisposable
{
    private readonly IServiceScope _scope = factory.Services.CreateScope();

    private IRepository<ApplicationUser> Repository =>
        _scope.ServiceProvider.GetRequiredService<IRepository<ApplicationUser>>();

    private static ApplicationUser NewUser()
    {
        var email = ApiClient.NewEmail();
        return new ApplicationUser
        {
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant()
        };
    }

    [Fact]
    public async Task InsertOne_ThenGetOne_ReturnsTheUser()
    {
        var user = NewUser();

        await Repository.InsertOne(user);
        var found = await Repository.GetOne(x => x.Id == user.Id);

        Assert.NotNull(found);
        Assert.Equal(user.Email, found.Email);
    }

    [Fact]
    public async Task GetOne_WithNoMatch_ReturnsNull()
    {
        var missingId = Guid.NewGuid().ToString();

        var found = await Repository.GetOne(x => x.Id == missingId);

        Assert.Null(found);
    }

    [Fact]
    public async Task InsertMany_ThenGetMany_ReturnsOnlyMatchingUsers()
    {
        var users = new List<ApplicationUser> { NewUser(), NewUser() };
        var ids = users.Select(u => u.Id).ToList();

        Assert.True(await Repository.InsertMany(users));
        var found = await Repository.GetMany(x => ids.Contains(x.Id));

        Assert.Equal(ids.Order(), found.Select(u => u.Id).Order());
    }

    [Fact]
    public async Task UpdateOne_ChangesStoredValues()
    {
        var user = NewUser();
        await Repository.InsertOne(user);

        user.PhoneNumber = "555-0100";
        Assert.True(await Repository.UpdateOne(user));

        var found = await Repository.GetOne(x => x.Id == user.Id);
        Assert.Equal("555-0100", found?.PhoneNumber);
    }

    [Fact]
    public async Task UpdateOne_WithNoChanges_ReturnsTrue()
    {
        var user = NewUser();
        await Repository.InsertOne(user);

        Assert.True(await Repository.UpdateOne(user));
    }

    [Fact]
    public async Task UpdateOne_ForMissingUser_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Repository.UpdateOne(NewUser()));
    }

    [Fact]
    public async Task DeleteOne_RemovesTheUser()
    {
        var user = NewUser();
        await Repository.InsertOne(user);

        Assert.True(await Repository.DeleteOne(user));

        Assert.Null(await Repository.GetOne(x => x.Id == user.Id));
    }

    public void Dispose() => _scope.Dispose();
}
