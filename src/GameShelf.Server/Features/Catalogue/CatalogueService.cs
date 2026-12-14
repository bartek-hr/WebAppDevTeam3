using GameShelf.Server.Data;
using GameShelf.Server.Features.Collection;
using GameShelf.Server.Models;
using GameShelf.Server.Shared;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Features.Catalogue;

public interface ICatalogueService
{
    // Alle filters zijn optioneel en versmallen samen het resultaat
    Task<IReadOnlyList<GameDto>> GetAllAsync(
        string? search = null,
        string? category = null,
        int? players = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<GameDto>> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<ServiceResult<GameDto>> CreateAsync(
        CreateGameRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class CatalogueService(GameShelfDbContext db) : ICatalogueService
{
    public async Task<IReadOnlyList<GameDto>> GetAllAsync(
        string? search = null,
        string? category = null,
        int? players = null,
        CancellationToken cancellationToken = default)
    {
        var query = db.Games.AsNoTracking();

        // Zoekt in titel en uitgever, net als de catalogus in de frontend; hoofdletters tellen niet
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(game =>
                game.Title.ToLower().Contains(term) || game.Publisher.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(game => game.Category == category);

        // Een game past als dit aantal spelers binnen zijn minimum en maximum valt
        if (players is > 0)
            query = query.Where(game => game.MinPlayers <= players && players <= game.MaxPlayers);

        var games = await query
            .OrderBy(game => game.Title)
            .ThenBy(game => game.ReleaseYear)
            .ThenBy(game => game.Id)
            .ToListAsync(cancellationToken);

        return games.Select(game => game.ToDto()).ToList();
    }

    public async Task<ServiceResult<GameDto>> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var game = await db.Games.AsNoTracking().FirstOrDefaultAsync(g => g.Id == id, cancellationToken);
        return game is null
            ? ServiceResult<GameDto>.NotFound("Deze game staat niet in de catalogus.")
            : ServiceResult<GameDto>.Ok(game.ToDto());
    }

    public async Task<ServiceResult<GameDto>> CreateAsync(
        CreateGameRequest request,
        CancellationToken cancellationToken = default)
    {
        var game = new Game
        {
            Title = request.Title,
            Publisher = request.Publisher,
            ReleaseYear = request.ReleaseYear,
            Category = request.Category,
            MinPlayers = request.MinPlayers,
            MaxPlayers = request.MaxPlayers,
            PlayingTimeMinutes = request.PlayingTimeMinutes,
            BoxImageUrl = request.BoxImageUrl,
        };
        db.Games.Add(game);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<GameDto>.Created(game.ToDto(), $"/api/games/{game.Id}");
    }
}
