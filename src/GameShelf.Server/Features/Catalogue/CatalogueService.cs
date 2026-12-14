using GameShelf.Server.Data;
using GameShelf.Server.Features.Collection;
using GameShelf.Server.Models;
using GameShelf.Server.Shared;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Features.Catalogue;

public interface ICatalogueService
{
    Task<IReadOnlyList<GameDto>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<ServiceResult<GameDto>> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<ServiceResult<GameDto>> CreateAsync(
        CreateGameRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class CatalogueService(GameShelfDbContext db) : ICatalogueService
{
    public async Task<IReadOnlyList<GameDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var games = await db.Games
            .AsNoTracking()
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
