using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

// Get... returns read-only data, Find... returns a tracked record that can be changed and saved
public interface ICollectionRecordRepository
{
    Task<List<CollectionRecord>> GetByOwnerAsync(string ownerId, CancellationToken cancellationToken = default);
    Task<CollectionRecord?> FindOwnedAsync(int id, string ownerId, CancellationToken cancellationToken = default);
    Task<bool> IsOwnedAsync(int id, string ownerId, CancellationToken cancellationToken = default);
    Task<bool> OwnsGameAsync(string ownerId, int gameId, CancellationToken cancellationToken = default);
    Task<int> CountOtherInProgressAsync(string ownerId, int excludedRecordId, CancellationToken cancellationToken = default);

    // False when the member already has this game (unique index), for example after two simultaneous requests
    Task<bool> TryAddAsync(CollectionRecord record, CancellationToken cancellationToken = default);
    Task DeleteAsync(CollectionRecord record, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class CollectionRecordRepository(GameShelfDbContext db) : ICollectionRecordRepository
{
    public Task<List<CollectionRecord>> GetByOwnerAsync(string ownerId, CancellationToken cancellationToken = default) =>
        db.CollectionRecords
            .AsNoTracking()
            .Include(record => record.Game)
            .Where(record => record.OwnerId == ownerId)
            .OrderBy(record => record.Id)
            .ToListAsync(cancellationToken);

    public Task<CollectionRecord?> FindOwnedAsync(
        int id,
        string ownerId,
        CancellationToken cancellationToken = default) =>
        db.CollectionRecords
            .Include(record => record.Game)
            .FirstOrDefaultAsync(record => record.Id == id && record.OwnerId == ownerId, cancellationToken);

    public Task<bool> IsOwnedAsync(int id, string ownerId, CancellationToken cancellationToken = default) =>
        db.CollectionRecords.AnyAsync(record => record.Id == id && record.OwnerId == ownerId, cancellationToken);

    public Task<bool> OwnsGameAsync(string ownerId, int gameId, CancellationToken cancellationToken = default) =>
        db.CollectionRecords.AnyAsync(
            record => record.OwnerId == ownerId && record.GameId == gameId,
            cancellationToken);

    public Task<int> CountOtherInProgressAsync(
        string ownerId,
        int excludedRecordId,
        CancellationToken cancellationToken = default) =>
        db.CollectionRecords.CountAsync(
            record => record.OwnerId == ownerId
                && record.Id != excludedRecordId
                && record.Status == RecordStatus.InProgress,
            cancellationToken);

    public async Task<bool> TryAddAsync(CollectionRecord record, CancellationToken cancellationToken = default)
    {
        db.CollectionRecords.Add(record);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }

    public async Task DeleteAsync(CollectionRecord record, CancellationToken cancellationToken = default)
    {
        // Clear the links explicitly so the record leaves every shelf in both SQL Server and EF InMemory
        await db.Entry(record).Collection(item => item.Shelves).LoadAsync(cancellationToken);
        record.Shelves.Clear();
        db.CollectionRecords.Remove(record);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        db.SaveChangesAsync(cancellationToken);
}
