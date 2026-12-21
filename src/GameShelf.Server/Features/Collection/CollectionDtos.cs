using System.Text.Json.Serialization;
using GameShelf.Server.Models;

namespace GameShelf.Server.Features.Collection;

public record GameDto(
    int Id,
    string Title,
    string Publisher,
    int ReleaseYear,
    string Category,
    int MinPlayers,
    int MaxPlayers,
    int PlayingTimeMinutes,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? BoxImageUrl);

public record CollectionRecordDto(
    int Id,
    string OwnerId,
    GameDto Game,
    RecordStatus Status,
    int Plays,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Rating,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note);

public record ShelfSummaryDto(
    int Id,
    string OwnerId,
    string Name,
    string Description,
    bool IsPublic,
    IReadOnlyList<int> RecordIds);

public record AddCollectionRequest(int GameId);

public record UpdateCollectionRecordRequest(
    RecordStatus Status,
    int Plays,
    int? Rating = null,
    string? Note = null);

internal static class CollectionMappings
{
    public static GameDto ToDto(this Game game) => new(
        game.Id,
        game.Title,
        game.Publisher,
        game.ReleaseYear,
        game.Category,
        game.MinPlayers,
        game.MaxPlayers,
        game.PlayingTimeMinutes,
        game.BoxImageUrl);

    public static CollectionRecordDto ToDto(this CollectionRecord record, Game? game = null) => new(
        record.Id,
        record.OwnerId,
        (game ?? record.Game).ToDto(),
        record.Status,
        record.Plays,
        record.Rating,
        record.Note);

    public static ShelfSummaryDto ToSummaryDto(this Shelf shelf) => new(
        shelf.Id,
        shelf.OwnerId,
        shelf.Name,
        shelf.Description,
        shelf.IsPublic,
        shelf.Records.OrderBy(record => record.Id).Select(record => record.Id).ToList());
}
