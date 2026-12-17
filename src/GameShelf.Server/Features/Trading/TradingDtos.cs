using System.Text.Json.Serialization;
using GameShelf.Server.Features.Auth;
using GameShelf.Server.Features.Collection;
using GameShelf.Server.Models;

namespace GameShelf.Server.Features.Trading;

// No validation attributes: TradingService validates the body after the 404/403/fulfilled checks
public sealed record CreateOfferRequest(int? AskedGameId);

public sealed record OfferDto(
    int Id,
    int WishlistItemId,
    string OfferedById,
    GameDto AskedGame,
    DateOnly CreatedOn,
    OfferStatus Status,
    bool IsValid);

// Nested game, like WishlistItem in the frontend types
public sealed record OfferWishlistItemDto(
    int Id,
    string OwnerId,
    GameDto Game,
    int Priority,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note,
    bool IsFulfilled);

public sealed record OfferOverviewDto(
    int Id,
    int WishlistItemId,
    string OfferedById,
    GameDto AskedGame,
    DateOnly CreatedOn,
    OfferStatus Status,
    bool IsValid,
    OfferWishlistItemDto WishlistItem,
    MemberDto OfferedBy,
    MemberDto Owner);

internal static class TradingMappings
{
    public static OfferDto ToDto(this Offer offer, bool isValid, Game? askedGame = null) => new(
        offer.Id,
        offer.WishlistItemId,
        offer.OfferedById,
        (askedGame ?? offer.AskedGame).ToDto(),
        offer.CreatedOn,
        offer.Status,
        isValid);

    public static OfferWishlistItemDto ToOfferWishlistItemDto(this WishlistItem item) => new(
        item.Id,
        item.OwnerId,
        item.Game.ToDto(),
        item.Priority,
        item.Note,
        item.IsFulfilled);

    public static OfferOverviewDto ToOverviewDto(this Offer offer, bool isValid, HashSet<string> committeeMemberIds) => new(
        offer.Id,
        offer.WishlistItemId,
        offer.OfferedById,
        offer.AskedGame.ToDto(),
        offer.CreatedOn,
        offer.Status,
        isValid,
        offer.WishlistItem.ToOfferWishlistItemDto(),
        offer.OfferedBy.ToDto(committeeMemberIds.Contains(offer.OfferedById)),
        offer.WishlistItem.Owner.ToDto(committeeMemberIds.Contains(offer.WishlistItem.OwnerId)));
}
