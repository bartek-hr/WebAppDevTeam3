using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

// Get... returns read-only data, Find... returns a tracked shelf that can be changed and saved.
// Every shelf includes its records.
public interface IShelfRepository
{
    // A member sees their own shelves and the public shelves of others
    Task<List<Shelf>> GetVisibleByOwnerAsync(string ownerId, string viewerId, CancellationToken cancellationToken = default);
    Task<Shelf?> GetVisibleWithGamesAsync(int id, string viewerId, CancellationToken cancellationToken = default);
    Task<List<Shelf>> GetByRecordAsync(int recordId, string ownerId, CancellationToken cancellationToken = default);
    Task<Shelf?> FindOwnedAsync(int id, string ownerId, CancellationToken cancellationToken = default);
    Task AddAsync(Shelf shelf, CancellationToken cancellationToken = default);
    Task DeleteAsync(Shelf shelf, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class ShelfRepository(GameShelfDbContext db) : IShelfRepository
{
    public Task<List<Shelf>> GetVisibleByOwnerAsync(
        string ownerId,
        string viewerId,
        CancellationToken cancellationToken = default) =>
        db.Shelves
            .AsNoTracking()
            .Include(shelf => shelf.Records)
            .Where(shelf => shelf.OwnerId == ownerId && (shelf.IsPublic || shelf.OwnerId == viewerId))
            .OrderBy(shelf => shelf.Id)
            .ToListAsync(cancellationToken);

    public Task<Shelf?> GetVisibleWithGamesAsync(
        int id,
        string viewerId,
        CancellationToken cancellationToken = default) =>
        db.Shelves
            .AsNoTracking()
            .Include(shelf => shelf.Records)
            .ThenInclude(record => record.Game)
            .FirstOrDefaultAsync(
                shelf => shelf.Id == id && (shelf.IsPublic || shelf.OwnerId == viewerId),
                cancellationToken);

    public Task<List<Shelf>> GetByRecordAsync(
        int recordId,
        string ownerId,
        CancellationToken cancellationToken = default) =>
        db.Shelves
            .AsNoTracking()
            .Include(shelf => shelf.Records)
            .Where(shelf => shelf.OwnerId == ownerId && shelf.Records.Any(record => record.Id == recordId))
            .OrderBy(shelf => shelf.Id)
            .ToListAsync(cancellationToken);

    public Task<Shelf?> FindOwnedAsync(int id, string ownerId, CancellationToken cancellationToken = default) =>
        db.Shelves
            .Include(shelf => shelf.Records)
            .FirstOrDefaultAsync(shelf => shelf.Id == id && shelf.OwnerId == ownerId, cancellationToken);

    public Task AddAsync(Shelf shelf, CancellationToken cancellationToken = default)
    {
        db.Shelves.Add(shelf);
        return db.SaveChangesAsync(cancellationToken);
    }

    public Task DeleteAsync(Shelf shelf, CancellationToken cancellationToken = default)
    {
        // Clear the links explicitly so they disappear in both SQL Server and EF InMemory
        shelf.Records.Clear();
        db.Shelves.Remove(shelf);
        return db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        db.SaveChangesAsync(cancellationToken);
}
