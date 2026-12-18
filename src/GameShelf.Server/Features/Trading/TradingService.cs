using GameShelf.Server.Models;
using GameShelf.Server.Repositories;
using GameShelf.Server.Shared;

namespace GameShelf.Server.Features.Trading;

public interface ITradingService
{
    Task<IReadOnlyList<OfferOverviewDto>> GetMyOffersAsync(string memberId, CancellationToken cancellationToken = default);
    Task<ServiceResult<OfferDto>> CreateAsync(string callerId, int wishlistItemId, CreateOfferRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<OfferDto>> AcceptAsync(string callerId, int offerId, CancellationToken cancellationToken = default);
    Task<ServiceResult<OfferDto>> RejectAsync(string callerId, int offerId, CancellationToken cancellationToken = default);
    Task<ServiceResult<OfferDto>> CancelAsync(string callerId, int offerId, CancellationToken cancellationToken = default);
}

// Status codes follow Features/README.md: a state conflict is 409 Conflict
public sealed class TradingService(
    IOfferRepository offerRepository,
    IWishlistItemRepository wishlistItemRepository,
    IGameRepository gameRepository,
    IMemberRepository memberRepository,
    TimeProvider timeProvider) : ITradingService
{
    // An open offer is valid on its creation day and the 14 days after it, so it expires from day 15
    public const int OfferValidityDays = 14;

    public async Task<IReadOnlyList<OfferOverviewDto>> GetMyOffersAsync(
        string memberId,
        CancellationToken cancellationToken = default)
    {
        var today = timeProvider.ClubToday();
        var offers = await offerRepository.GetForMemberAsync(memberId, cancellationToken);
        var committeeMemberIds = await memberRepository.GetCommitteeMemberIdsAsync(cancellationToken);

        return offers
            .Select(offer => offer.ToOverviewDto(IsValid(offer, today), committeeMemberIds))
            .ToList();
    }

    public async Task<ServiceResult<OfferDto>> CreateAsync(
        string callerId,
        int wishlistItemId,
        CreateOfferRequest request,
        CancellationToken cancellationToken = default)
    {
        var item = await wishlistItemRepository.GetByIdAsync(wishlistItemId, cancellationToken);
        if (item is null)
            return ServiceResult<OfferDto>.NotFound("Dit verlanglijstitem bestaat niet.");

        if (item.OwnerId == callerId)
            return ServiceResult<OfferDto>.Forbidden("Je kunt geen bod doen op je eigen verlanglijstitem.");

        if (item.IsFulfilled)
            return ServiceResult<OfferDto>.Conflict("Dit item is al vervuld en neemt geen biedingen meer aan.");

        if (request.AskedGameId is not > 0)
            return ServiceResult<OfferDto>.BadRequest("Kies de game die je terugvraagt");

        var askedGame = await gameRepository.GetByIdAsync(request.AskedGameId.Value, cancellationToken);
        if (askedGame is null)
            return ServiceResult<OfferDto>.NotFound("Deze game staat niet in de catalogus.");

        // The bidder does not have to own the offered game (trust-based) and may ask for the same game
        var offer = new Offer
        {
            WishlistItemId = item.Id,
            OfferedById = callerId,
            AskedGameId = askedGame.Id,
            CreatedOn = timeProvider.ClubToday(),
            Status = OfferStatus.Open,
        };

        await offerRepository.AddAsync(offer, cancellationToken);

        // No Location: there is no GET /api/offers/{id} route
        return ServiceResult<OfferDto>.Created(offer.ToDto(true, askedGame));
    }

    public async Task<ServiceResult<OfferDto>> AcceptAsync(
        string callerId,
        int offerId,
        CancellationToken cancellationToken = default)
    {
        var offer = await offerRepository.FindByIdWithDetailsAsync(offerId, cancellationToken);
        if (offer is null)
            return ServiceResult<OfferDto>.NotFound("Dit bod bestaat niet.");

        if (offer.WishlistItem.OwnerId != callerId)
            return ServiceResult<OfferDto>.Forbidden("Alleen de eigenaar van het verlanglijstitem kan een bod accepteren.");

        if (offer.Status != OfferStatus.Open)
            return ServiceResult<OfferDto>.Conflict("Alleen een open bod kan worden geaccepteerd.");

        if (offer.WishlistItem.IsFulfilled)
            return ServiceResult<OfferDto>.Conflict("Dit verlanglijstitem is al vervuld.");

        if (!IsValid(offer, timeProvider.ClubToday()))
            return ServiceResult<OfferDto>.Conflict("Een verlopen bod kan niet worden geaccepteerd.");

        offer.Status = OfferStatus.Accepted;
        offer.WishlistItem.IsFulfilled = true;

        // The bidder's other open offers on the same wanted game are no longer needed
        var others = await offerRepository.FindOtherOpenByBidderForGameAsync(
            offer.Id, offer.OfferedById, offer.WishlistItem.GameId, cancellationToken);
        foreach (var other in others.Where(other => other.Id != offer.Id))
            other.Status = OfferStatus.Cancelled;

        // The item is fulfilled, so the other bidders' open offers on it are rejected
        var competing = await offerRepository.FindOpenByOtherBiddersForItemAsync(
            offer.WishlistItemId, offer.OfferedById, cancellationToken);
        foreach (var other in competing)
            other.Status = OfferStatus.Rejected;

        // One save so accepting, fulfilling, cancelling and rejecting happen together
        await offerRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<OfferDto>.Ok(offer.ToDto(false));
    }

    public async Task<ServiceResult<OfferDto>> RejectAsync(
        string callerId,
        int offerId,
        CancellationToken cancellationToken = default)
    {
        var offer = await offerRepository.FindByIdWithDetailsAsync(offerId, cancellationToken);
        if (offer is null)
            return ServiceResult<OfferDto>.NotFound("Dit bod bestaat niet.");

        if (offer.WishlistItem.OwnerId != callerId)
            return ServiceResult<OfferDto>.Forbidden("Alleen de eigenaar van het verlanglijstitem kan een bod afwijzen.");

        if (offer.Status != OfferStatus.Open)
            return ServiceResult<OfferDto>.Conflict("Alleen een open bod kan worden afgewezen.");

        offer.Status = OfferStatus.Rejected;
        await offerRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<OfferDto>.Ok(offer.ToDto(false));
    }

    public async Task<ServiceResult<OfferDto>> CancelAsync(
        string callerId,
        int offerId,
        CancellationToken cancellationToken = default)
    {
        var offer = await offerRepository.FindByIdWithDetailsAsync(offerId, cancellationToken);
        if (offer is null)
            return ServiceResult<OfferDto>.NotFound("Dit bod bestaat niet.");

        if (offer.OfferedById != callerId)
            return ServiceResult<OfferDto>.Forbidden("Alleen de bieder kan dit bod annuleren.");

        if (offer.Status != OfferStatus.Open)
            return ServiceResult<OfferDto>.Conflict("Alleen een open bod kan worden geannuleerd.");

        offer.Status = OfferStatus.Cancelled;
        await offerRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<OfferDto>.Ok(offer.ToDto(false));
    }

    // Validity is computed here and never stored or filtered in a query; needs the WishlistItem loaded
    private static bool IsValid(Offer offer, DateOnly today) =>
        offer.Status == OfferStatus.Open
        && !offer.WishlistItem.IsFulfilled
        && today <= offer.CreatedOn.AddDays(OfferValidityDays);
}
