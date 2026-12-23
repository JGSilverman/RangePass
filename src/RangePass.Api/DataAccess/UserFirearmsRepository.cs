using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using RangePass.Api.Data;

namespace RangePass.Api.DataAccess;

/// <summary>
/// Data access for <see cref="UserFirearm"/>. This class does not check ownership: callers must
/// scope every query to the signed-in user (for example <c>x => x.UserId == userId</c>).
/// </summary>
public sealed class UserFirearmsRepository : IRepository<UserFirearm>
{
    private readonly IDbContextFactory<ApplicationDbContext> _contextFactory;
    private readonly TimeProvider _timeProvider;

    public UserFirearmsRepository(IDbContextFactory<ApplicationDbContext> contextFactory, TimeProvider timeProvider)
    {
        _contextFactory = contextFactory;
        _timeProvider = timeProvider;
    }

    public Task<bool> DeleteMany(List<UserFirearm> data)
        => DeleteManyAsync(data);

    public async Task<bool> DeleteManyAsync(List<UserFirearm> data)
    {
        ArgumentNullException.ThrowIfNull(data);

        await using var context = await _contextFactory.CreateDbContextAsync();
        context.UserFirearms.RemoveRange(data);
        return await context.SaveChangesAsync() >= 1;
    }

    public Task<bool> DeleteOne(UserFirearm obj)
        => DeleteOneAsync(obj);

    public async Task<bool> DeleteOneAsync(UserFirearm obj)
    {
        ArgumentNullException.ThrowIfNull(obj);

        await using var context = await _contextFactory.CreateDbContextAsync();
        context.UserFirearms.Remove(obj);
        return await context.SaveChangesAsync() >= 1;
    }

    public Task<List<UserFirearm>> GetMany(Expression<Func<UserFirearm, bool>>? filter = null)
        => GetManyAsync(filter);

    public async Task<List<UserFirearm>> GetManyAsync(Expression<Func<UserFirearm, bool>>? filter = null)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        IQueryable<UserFirearm> query = context.UserFirearms.AsNoTracking();

        if (filter is not null)
            query = query.Where(filter);

        return await query.ToListAsync();
    }

    public Task<UserFirearm?> GetOne(Expression<Func<UserFirearm, bool>>? filter = null)
        => GetOneAsync(filter);

    public async Task<UserFirearm?> GetOneAsync(Expression<Func<UserFirearm, bool>>? filter = null)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        IQueryable<UserFirearm> query = context.UserFirearms.AsNoTracking();

        if (filter is not null)
            query = query.Where(filter);

        return await query.FirstOrDefaultAsync();
    }

    public Task<bool> InsertMany(List<UserFirearm> data)
        => InsertManyAsync(data);

    public async Task<bool> InsertManyAsync(List<UserFirearm> data)
    {
        ArgumentNullException.ThrowIfNull(data);

        var now = UtcNow();
        foreach (var firearm in data)
            StampNew(firearm, now);

        await using var context = await _contextFactory.CreateDbContextAsync();
        await context.UserFirearms.AddRangeAsync(data);
        return await context.SaveChangesAsync() >= 1;
    }

    public Task<UserFirearm> InsertOne(UserFirearm data)
        => InsertOneAsync(data);

    public async Task<UserFirearm> InsertOneAsync(UserFirearm data)
    {
        ArgumentNullException.ThrowIfNull(data);

        StampNew(data, UtcNow());

        await using var context = await _contextFactory.CreateDbContextAsync();
        await context.UserFirearms.AddAsync(data);
        await context.SaveChangesAsync();
        return data;
    }

    public Task<bool> UpdateMany(List<UserFirearm> data)
        => UpdateManyAsync(data);

    public async Task<bool> UpdateManyAsync(List<UserFirearm> data)
    {
        ArgumentNullException.ThrowIfNull(data);

        await using var context = await _contextFactory.CreateDbContextAsync();
        var ids = data.Select(x => x.Id).ToList();
        var existing = await context.UserFirearms.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id);

        var now = UtcNow();
        foreach (var updated in data)
        {
            if (!existing.TryGetValue(updated.Id, out var current))
                throw new InvalidOperationException("UserFirearm does not exist.");

            ApplyUpdate(context, current, updated, now);
        }

        if (!context.ChangeTracker.HasChanges())
            return true;

        return await context.SaveChangesAsync() >= 1;
    }

    public Task<bool> UpdateOne(UserFirearm data)
        => UpdateOneAsync(data);

    public async Task<bool> UpdateOneAsync(UserFirearm updatedData)
    {
        ArgumentNullException.ThrowIfNull(updatedData);

        await using var context = await _contextFactory.CreateDbContextAsync();
        var existingFirearm = await context.UserFirearms.FirstOrDefaultAsync(x => x.Id == updatedData.Id);

        if (existingFirearm is null)
            throw new InvalidOperationException("UserFirearm does not exist.");

        ApplyUpdate(context, existingFirearm, updatedData, UtcNow());

        if (!context.ChangeTracker.HasChanges())
            return true;

        return await context.SaveChangesAsync() >= 1;
    }

    private DateTime UtcNow() => _timeProvider.GetUtcNow().UtcDateTime;

    private static void StampNew(UserFirearm firearm, DateTime now)
    {
        firearm.CreatedAtUtc = now;
        firearm.UpdatedAtUtc = now;
    }

    /// <summary>
    /// Copies the editable fields. The owner and creation time never change on update, so a
    /// firearm can't be moved to another user. UpdatedAtUtc moves only when something changed.
    /// </summary>
    private static void ApplyUpdate(ApplicationDbContext context, UserFirearm current, UserFirearm updated, DateTime now)
    {
        var entry = context.Entry(current);
        entry.CurrentValues.SetValues(updated);
        entry.Property(x => x.UserId).CurrentValue = entry.Property(x => x.UserId).OriginalValue;
        entry.Property(x => x.CreatedAtUtc).CurrentValue = entry.Property(x => x.CreatedAtUtc).OriginalValue;
        entry.Property(x => x.UpdatedAtUtc).CurrentValue = entry.Property(x => x.UpdatedAtUtc).OriginalValue;

        // Reset IsModified for restored values so they don't count as changes.
        entry.Property(x => x.UserId).IsModified = false;
        entry.Property(x => x.CreatedAtUtc).IsModified = false;
        entry.Property(x => x.UpdatedAtUtc).IsModified = false;

        if (entry.State == EntityState.Modified)
            current.UpdatedAtUtc = now;
    }
}
