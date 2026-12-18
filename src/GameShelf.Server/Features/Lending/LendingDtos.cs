using GameShelf.Server.Features.Collection;
using GameShelf.Server.Models;

namespace GameShelf.Server.Features.Lending;

public sealed record CreateBoxRequest(int? GameId, string? Condition);

public sealed record UpdateBoxRequest(string? Condition);

public sealed record BoxDto(int Id, string OwnerId, GameDto Game, string Condition, bool IsOnLoan);

public sealed record LoanRequestDto(
    int Id,
    int BoxId,
    string RequesterId,
    LoanRequestStatus Status,
    DateOnly CreatedOn,
    string OwnerId,
    GameDto Game,
    bool IsBoxRemoved);

internal static class LendingMappings
{
    public static BoxDto ToDto(this Box box, bool isOnLoan, Game? game = null) => new(
        box.Id,
        box.OwnerId,
        (game ?? box.Game).ToDto(),
        box.Condition,
        isOnLoan);

    public static LoanRequestDto ToDto(this LoanRequest request, Box? box = null)
    {
        box ??= request.Box;
        return new(
            request.Id,
            request.BoxId,
            request.RequesterId,
            request.Status,
            request.CreatedOn,
            box.OwnerId,
            box.Game.ToDto(),
            box.IsRemoved);
    }
}
