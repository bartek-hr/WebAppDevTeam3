using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

public interface IGameRepository
{
    Task<Game?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default);
}

public sealed class GameRepository(GameShelfDbContext db) : IGameRepository
{
    public Task<Game?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        db.Games.AsNoTracking().FirstOrDefaultAsync(game => game.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default) =>
        db.Games.AnyAsync(game => game.Id == id, cancellationToken);
}
