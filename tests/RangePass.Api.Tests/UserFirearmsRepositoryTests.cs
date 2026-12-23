using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using RangePass.Api.Data;
using RangePass.Api.DataAccess;

namespace RangePass.Api.Tests;

public sealed class UserFirearmsRepositoryTests : IClassFixture<ApiFactory>
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);

    private readonly ApiFactory _factory;
    private readonly IDbContextFactory<ApplicationDbContext> _contextFactory;
    private readonly FakeTimeProvider _clock = new(Start);
    private readonly UserFirearmsRepository _repository;

    public UserFirearmsRepositoryTests(ApiFactory factory)
    {
        _factory = factory;
        _contextFactory = factory.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        _repository = new UserFirearmsRepository(_contextFactory, _clock);
    }

    [Fact]
    public void IsRegisteredAsTheFirearmRepository()
    {
        using var scope = _factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IRepository<UserFirearm>>();

        Assert.IsType<UserFirearmsRepository>(repository);
    }

    [Fact]
    public async Task InsertOne_SetsTimestamps_AndCanBeReadBack()
    {
        var userId = await CreateUserAsync();

        var inserted = await _repository.InsertOne(NewFirearm(userId));
        var found = await _repository.GetOne(x => x.Id == inserted.Id);

        Assert.NotNull(found);
        Assert.Equal("Glock", found.Make);
        Assert.Equal(Start.UtcDateTime, found.CreatedAtUtc);
        Assert.Equal(Start.UtcDateTime, found.UpdatedAtUtc);
    }

    [Fact]
    public async Task InsertOne_IgnoresCallerSuppliedTimestamps()
    {
        var userId = await CreateUserAsync();
        var firearm = NewFirearm(userId);
        firearm.CreatedAtUtc = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        await _repository.InsertOne(firearm);
        var found = await _repository.GetOne(x => x.Id == firearm.Id);

        Assert.Equal(Start.UtcDateTime, found!.CreatedAtUtc);
    }

    [Fact]
    public async Task GetOne_WithNoMatch_ReturnsNull()
    {
        var missingId = Guid.NewGuid();

        Assert.Null(await _repository.GetOne(x => x.Id == missingId));
    }

    [Fact]
    public async Task GetMany_FilteredByUser_ReturnsOnlyThatUsersFirearms()
    {
        var ownerId = await CreateUserAsync();
        var otherUserId = await CreateUserAsync();
        Assert.True(await _repository.InsertMany([NewFirearm(ownerId), NewFirearm(ownerId, "Range 17")]));
        await _repository.InsertOne(NewFirearm(otherUserId));

        var found = await _repository.GetMany(x => x.UserId == ownerId);

        Assert.Equal(2, found.Count);
        Assert.All(found, firearm => Assert.Equal(ownerId, firearm.UserId));
    }

    [Fact]
    public async Task InsertMany_SetsTimestampsOnEveryFirearm()
    {
        var userId = await CreateUserAsync();

        await _repository.InsertMany([NewFirearm(userId), NewFirearm(userId, null)]);
        var found = await _repository.GetMany(x => x.UserId == userId);

        Assert.All(found, firearm => Assert.Equal(Start.UtcDateTime, firearm.CreatedAtUtc));
    }

    [Fact]
    public async Task UpdateOne_ChangesFields_AndUpdatedAtUtcOnly()
    {
        var userId = await CreateUserAsync();
        var firearm = await _repository.InsertOne(NewFirearm(userId));
        _clock.Advance(TimeSpan.FromHours(2));

        firearm.Nickname = "Competition";
        firearm.SerialNumber = "SN-0001";
        Assert.True(await _repository.UpdateOne(firearm));

        var found = await _repository.GetOne(x => x.Id == firearm.Id);
        Assert.Equal("Competition", found!.Nickname);
        Assert.Equal("SN-0001", found.SerialNumber);
        Assert.Equal(Start.UtcDateTime, found.CreatedAtUtc);
        Assert.Equal(Start.AddHours(2).UtcDateTime, found.UpdatedAtUtc);
    }

    [Fact]
    public async Task UpdateOne_CannotMoveFirearmToAnotherUser()
    {
        var ownerId = await CreateUserAsync();
        var otherUserId = await CreateUserAsync();
        var firearm = await _repository.InsertOne(NewFirearm(ownerId));

        firearm.UserId = otherUserId;
        firearm.CreatedAtUtc = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        await _repository.UpdateOne(firearm);

        var found = await _repository.GetOne(x => x.Id == firearm.Id);
        Assert.Equal(ownerId, found!.UserId);
        Assert.Equal(Start.UtcDateTime, found.CreatedAtUtc);
    }

    [Fact]
    public async Task UpdateOne_WithNoChanges_ReturnsTrue_AndKeepsUpdatedAtUtc()
    {
        var userId = await CreateUserAsync();
        var firearm = await _repository.InsertOne(NewFirearm(userId));
        _clock.Advance(TimeSpan.FromHours(1));

        Assert.True(await _repository.UpdateOne(firearm));

        var found = await _repository.GetOne(x => x.Id == firearm.Id);
        Assert.Equal(Start.UtcDateTime, found!.UpdatedAtUtc);
    }

    [Fact]
    public async Task UpdateOne_ForMissingFirearm_Throws()
    {
        var userId = await CreateUserAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _repository.UpdateOne(NewFirearm(userId)));
    }

    [Fact]
    public async Task UpdateMany_UpdatesEachFirearm()
    {
        var userId = await CreateUserAsync();
        var first = await _repository.InsertOne(NewFirearm(userId));
        var second = await _repository.InsertOne(NewFirearm(userId, "Range 17"));

        first.Model = "19X";
        second.Model = "17 Gen 5";
        Assert.True(await _repository.UpdateMany([first, second]));

        var found = (await _repository.GetMany(x => x.UserId == userId)).ToDictionary(x => x.Id);
        Assert.Equal("19X", found[first.Id].Model);
        Assert.Equal("17 Gen 5", found[second.Id].Model);
    }

    [Fact]
    public async Task UpdateMany_WithAMissingFirearm_Throws_AndSavesNothing()
    {
        var userId = await CreateUserAsync();
        var existing = await _repository.InsertOne(NewFirearm(userId));

        existing.Model = "Changed";
        await Assert.ThrowsAsync<InvalidOperationException>(() => _repository.UpdateMany([existing, NewFirearm(userId)]));

        var found = await _repository.GetOne(x => x.Id == existing.Id);
        Assert.Equal("19 Gen 5", found!.Model);
    }

    [Fact]
    public async Task DeleteOne_RemovesTheFirearm()
    {
        var userId = await CreateUserAsync();
        var firearm = await _repository.InsertOne(NewFirearm(userId));

        Assert.True(await _repository.DeleteOne(firearm));

        Assert.Null(await _repository.GetOne(x => x.Id == firearm.Id));
    }

    [Fact]
    public async Task DeleteMany_RemovesAllGivenFirearms()
    {
        var userId = await CreateUserAsync();
        var first = await _repository.InsertOne(NewFirearm(userId));
        var second = await _repository.InsertOne(NewFirearm(userId, null));

        Assert.True(await _repository.DeleteMany([first, second]));

        Assert.Empty(await _repository.GetMany(x => x.UserId == userId));
    }

    private async Task<string> CreateUserAsync()
    {
        var email = ApiClient.NewEmail();
        var user = new ApplicationUser
        {
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant()
        };

        await using var context = await _contextFactory.CreateDbContextAsync();
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user.Id;
    }

    private static UserFirearm NewFirearm(string userId, string? nickname = "Carry 19") => new()
    {
        UserId = userId,
        Make = "Glock",
        Model = "19 Gen 5",
        Nickname = nickname
    };
}
