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
    public const int MinReleaseYear = 1900;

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
        // Verplichte velden en lengtes zijn al gecontroleerd via de attributen op CreateGameRequest
        var title = request.Title!.Trim();
        var publisher = request.Publisher!.Trim();
        var releaseYear = request.ReleaseYear!.Value;

        if (releaseYear < MinReleaseYear || releaseYear > DateTime.Today.Year + 1)
            return ServiceResult<GameDto>.BadRequest("Vul een geldig jaartal in");

        if (request.MinPlayers > request.MaxPlayers)
            return ServiceResult<GameDto>.BadRequest("Het maximum moet minstens gelijk zijn aan het minimum");

        // Dezelfde titel, uitgever en jaar is dezelfde doos. Een andere editie (andere uitgever of
        // ander jaar) is een aparte game en mag wel.
        var isDuplicate = await db.Games.AnyAsync(
            game => game.Title.ToLower() == title.ToLower()
                && game.Publisher.ToLower() == publisher.ToLower()
                && game.ReleaseYear == releaseYear,
            cancellationToken);
        if (isDuplicate)
            return ServiceResult<GameDto>.Conflict("Deze editie staat al in de catalogus.");

        var game = new Game
        {
            Title = title,
            Publisher = publisher,
            ReleaseYear = releaseYear,
            Category = request.Category!.Trim(),
            MinPlayers = request.MinPlayers!.Value,
            MaxPlayers = request.MaxPlayers!.Value,
            PlayingTimeMinutes = request.PlayingTimeMinutes!.Value,
            BoxImageUrl = request.BoxImageUrl,
        };
        db.Games.Add(game);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<GameDto>.Created(game.ToDto(), $"/api/games/{game.Id}");
    }
}
