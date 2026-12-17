using GameShelf.Server.Features.Collection;
using GameShelf.Server.Models;
using GameShelf.Server.Repositories;
using GameShelf.Server.Shared;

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

public sealed class CatalogueService(IGameRepository gameRepository) : ICatalogueService
{
    public const int MinReleaseYear = 1900;

    public async Task<IReadOnlyList<GameDto>> GetAllAsync(
        string? search = null,
        string? category = null,
        int? players = null,
        CancellationToken cancellationToken = default)
    {
        var games = await gameRepository.SearchAsync(search, category, players, cancellationToken);

        return games.Select(game => game.ToDto()).ToList();
    }

    public async Task<ServiceResult<GameDto>> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var game = await gameRepository.GetByIdAsync(id, cancellationToken);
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
        if (await gameRepository.EditionExistsAsync(title, publisher, releaseYear, cancellationToken))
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
        await gameRepository.AddAsync(game, cancellationToken);

        return ServiceResult<GameDto>.Created(game.ToDto(), $"/api/games/{game.Id}");
    }
}
