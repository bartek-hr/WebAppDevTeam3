using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

public interface IGameRepository
{
    // All filters are optional and narrow the result together
    Task<List<Game>> SearchAsync(
        string? search = null,
        string? category = null,
        int? players = null,
        CancellationToken cancellationToken = default);

    Task<Game?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default);

    // The same title, publisher and year is the same box; another publisher or year is a separate edition
    Task<bool> EditionExistsAsync(string title, string publisher, int releaseYear, CancellationToken cancellationToken = default);
    Task AddAsync(Game game, CancellationToken cancellationToken = default);
}

public sealed class GameRepository(GameShelfDbContext db) : IGameRepository
{
    public Task<List<Game>> SearchAsync(
        string? search = null,
        string? category = null,
        int? players = null,
        CancellationToken cancellationToken = default)
    {
        var query = db.Games.AsNoTracking();

        // Searches title and publisher, like the catalogue in the frontend; case does not matter
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(game =>
                game.Title.ToLower().Contains(term) || game.Publisher.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(game => game.Category == category);

        // A game fits when the number of players is within its minimum and maximum
        if (players is > 0)
            query = query.Where(game => game.MinPlayers <= players && players <= game.MaxPlayers);

        return query
            .OrderBy(game => game.Title)
            .ThenBy(game => game.ReleaseYear)
            .ThenBy(game => game.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<Game?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        db.Games.AsNoTracking().FirstOrDefaultAsync(game => game.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default) =>
        db.Games.AnyAsync(game => game.Id == id, cancellationToken);

    public Task<bool> EditionExistsAsync(
        string title,
        string publisher,
        int releaseYear,
        CancellationToken cancellationToken = default) =>
        db.Games.AnyAsync(
            game => game.Title.ToLower() == title.ToLower()
                && game.Publisher.ToLower() == publisher.ToLower()
                && game.ReleaseYear == releaseYear,
            cancellationToken);

    public Task AddAsync(Game game, CancellationToken cancellationToken = default)
    {
        db.Games.Add(game);
        return db.SaveChangesAsync(cancellationToken);
    }
}
