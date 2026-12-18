using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

// Get... returns read-only boxes, Find... returns a tracked box that can be changed and saved.
// "Listed" means not removed from the lending list; every box includes its game.
public interface IBoxRepository
{
    Task<List<Box>> GetListedAsync(CancellationToken cancellationToken = default);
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
