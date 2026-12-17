using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

// Boxes are never deleted: removing one from the lending list sets IsRemoved and saves, so request and loan history stays intact
public interface IBoxRepository
{
    // Read-only boxes that are still on the lending list, with their game
    Task<List<Box>> GetListedAsync(CancellationToken cancellationToken = default);
    // Tracked box that is still on the lending list, null when it does not exist or was removed
    Task<Box?> FindListedByIdAsync(int id, CancellationToken cancellationToken = default);
    Task AddAsync(Box box, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class BoxRepository(GameShelfDbContext db) : IBoxRepository
{
    public Task<List<Box>> GetListedAsync(CancellationToken cancellationToken = default) =>
        db.Boxes
            .AsNoTracking()
            .Include(box => box.Game)
            .Where(box => !box.IsRemoved)
            .OrderBy(box => box.Game.Title)
            .ThenBy(box => box.Id)
            .ToListAsync(cancellationToken);

    public Task<Box?> FindListedByIdAsync(int id, CancellationToken cancellationToken = default) =>
        db.Boxes
            .Include(box => box.Game)
            .FirstOrDefaultAsync(box => box.Id == id && !box.IsRemoved, cancellationToken);

    public Task AddAsync(Box box, CancellationToken cancellationToken = default)
    {
        db.Boxes.Add(box);
        return db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        db.SaveChangesAsync(cancellationToken);
}
