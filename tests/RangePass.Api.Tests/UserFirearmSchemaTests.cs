using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RangePass.Api.Data;

namespace RangePass.Api.Tests;

public sealed class UserFirearmSchemaTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private ApplicationDbContext CreateContext() =>
        factory.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContext();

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

    private static UserFirearm NewFirearm(string userId, string? serialNumber = null, string? nickname = "Carry 19") => new()
    {
        UserId = userId,
        Make = "Glock",
        Model = "19 Gen 5",
        SerialNumber = serialNumber,
        Nickname = nickname,
        CreatedAtUtc = DateTime.UtcNow,
        UpdatedAtUtc = DateTime.UtcNow
    };

    [Fact]
    public async Task Firearm_WithoutSerialNumber_IsSaved()
    {
        await using var context = CreateContext();
        var user = NewUser();
        context.Users.Add(user);
        var firearm = NewFirearm(user.Id);
        context.UserFirearms.Add(firearm);
        await context.SaveChangesAsync();

        await using var readContext = CreateContext();
        var saved = await readContext.UserFirearms.SingleAsync(f => f.Id == firearm.Id);

        Assert.Equal(user.Id, saved.UserId);
        Assert.Equal("Glock", saved.Make);
        Assert.Equal("19 Gen 5", saved.Model);
        Assert.Equal("Carry 19", saved.Nickname);
        Assert.Null(saved.SerialNumber);
    }

    [Fact]
    public async Task Firearm_WithOnlyMakeAndModel_IsSaved()
    {
        await using var context = CreateContext();
        var user = NewUser();
        context.Users.Add(user);
        var firearm = NewFirearm(user.Id, serialNumber: null, nickname: null);
        context.UserFirearms.Add(firearm);
        await context.SaveChangesAsync();

        await using var readContext = CreateContext();
        var saved = await readContext.UserFirearms.SingleAsync(f => f.Id == firearm.Id);

        Assert.Null(saved.SerialNumber);
        Assert.Null(saved.Nickname);
    }

    [Fact]
    public async Task Firearm_WithSerialNumber_IsSaved()
    {
        await using var context = CreateContext();
        var user = NewUser();
        context.Users.Add(user);
        var firearm = NewFirearm(user.Id, serialNumber: "ABC123");
        context.UserFirearms.Add(firearm);
        await context.SaveChangesAsync();

        await using var readContext = CreateContext();
        var saved = await readContext.UserFirearms.SingleAsync(f => f.Id == firearm.Id);

        Assert.Equal("ABC123", saved.SerialNumber);
    }

    [Fact]
    public async Task Firearm_ForUnknownUser_IsRejected()
    {
        await using var context = CreateContext();
        context.UserFirearms.Add(NewFirearm(userId: Guid.NewGuid().ToString()));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task DeletingUser_DeletesTheirFirearms()
    {
        var user = NewUser();
        await using (var context = CreateContext())
        {
            context.Users.Add(user);
            context.UserFirearms.AddRange(NewFirearm(user.Id), NewFirearm(user.Id, "XYZ789"));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            context.Users.Remove(await context.Users.SingleAsync(u => u.Id == user.Id));
            await context.SaveChangesAsync();
        }

        await using var readContext = CreateContext();
        Assert.False(await readContext.UserFirearms.AnyAsync(f => f.UserId == user.Id));
    }

    [Fact]
    public void Model_EnforcesRequiredFieldsAndLengths()
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(UserFirearm))!;

        Assert.False(entity.FindProperty(nameof(UserFirearm.Make))!.IsNullable);
        Assert.False(entity.FindProperty(nameof(UserFirearm.Model))!.IsNullable);
        Assert.True(entity.FindProperty(nameof(UserFirearm.SerialNumber))!.IsNullable);
        Assert.True(entity.FindProperty(nameof(UserFirearm.Nickname))!.IsNullable);

        Assert.Equal(UserFirearm.MakeMaxLength, entity.FindProperty(nameof(UserFirearm.Make))!.GetMaxLength());
        Assert.Equal(UserFirearm.ModelMaxLength, entity.FindProperty(nameof(UserFirearm.Model))!.GetMaxLength());
        Assert.Equal(UserFirearm.SerialNumberMaxLength, entity.FindProperty(nameof(UserFirearm.SerialNumber))!.GetMaxLength());
        Assert.Equal(UserFirearm.NicknameMaxLength, entity.FindProperty(nameof(UserFirearm.Nickname))!.GetMaxLength());
    }
}
