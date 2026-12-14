namespace GameShelf.Server.Features.Catalogue;

// Het antwoord is GameDto uit Features/Collection: één vorm voor een game in de hele API

public record CreateGameRequest(
    string Title,
    string Publisher,
    int ReleaseYear,
    string Category,
    int MinPlayers,
    int MaxPlayers,
    int PlayingTimeMinutes,
    string? BoxImageUrl = null);
