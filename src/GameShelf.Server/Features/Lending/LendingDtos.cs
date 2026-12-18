using GameShelf.Server.Features.Collection;
using GameShelf.Server.Models;

namespace GameShelf.Server.Features.Lending;

// No validation attributes: the service validates, so the errors come in the order the frontend expects
public sealed record CreateBoxRequest(int? GameId, string? Condition);

public sealed record UpdateBoxRequest(string? Condition);

public sealed record BoxDto(int Id, string OwnerId, GameDto Game, string Condition, bool IsOnLoan);

// Carries the box's game and owner, so a request stays readable after its box left the lending list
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
    // Pass the game when the box was just created and its Game navigation is not loaded
    public static BoxDto ToDto(this Box box, bool isOnLoan, Game? game = null) => new(
        box.Id,
        box.OwnerId,
        (game ?? box.Game).ToDto(),
        box.Condition,
        isOnLoan);

    // Pass the box when the request was just created and its Box navigation is not loaded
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
