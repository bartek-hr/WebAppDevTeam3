using GameShelf.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

// Database access for seeding roles and demo data at startup
public interface ISeedRepository
{
    // False for the in-memory database of the tests
    bool IsRelational { get; }
    Task<bool> CanConnectAsync();
    Task AddRangeAsync(IEnumerable<object> entities);

    // All or nothing: everything saved by the action is rolled back when it throws
    Task InTransactionAsync(Func<Task> action);
}

public sealed class SeedRepository(GameShelfDbContext db) : ISeedRepository
{
    public bool IsRelational => db.Database.IsRelational();

    public Task<bool> CanConnectAsync() => db.Database.CanConnectAsync();

    public Task AddRangeAsync(IEnumerable<object> entities)
    {
        db.AddRange(entities);
        return db.SaveChangesAsync();
    }

    public async Task InTransactionAsync(Func<Task> action)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await action();
        await transaction.CommitAsync();
    }
}
