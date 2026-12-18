using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

// Get... returns read-only offers, Find... returns tracked offers that can be changed and saved
public interface IOfferRepository
{
    // Offers the member made or received, newest first
    Task<List<Offer>> GetForMemberAsync(string memberId, CancellationToken cancellationToken = default);
    Task<Offer?> FindByIdWithDetailsAsync(int id, CancellationToken cancellationToken = default);
    // Other open offers of the same bidder on the same wanted game
    Task<List<Offer>> FindOtherOpenByBidderForGameAsync(int excludedOfferId, string offeredById, int wantedGameId, CancellationToken cancellationToken = default);
    // Open offers of other bidders on the same wishlist item
    Task<List<Offer>> FindOpenByOtherBiddersForItemAsync(int wishlistItemId, string excludedBidderId, CancellationToken cancellationToken = default);
    Task AddAsync(Offer offer, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class OfferRepository(GameShelfDbContext db) : IOfferRepository
{
    public Task<List<Offer>> GetForMemberAsync(string memberId, CancellationToken cancellationToken = default) =>
        db.Offers
            .AsNoTracking()
            .Include(offer => offer.AskedGame)
            .Include(offer => offer.OfferedBy)
            .Include(offer => offer.WishlistItem).ThenInclude(item => item.Game)
            .Include(offer => offer.WishlistItem).ThenInclude(item => item.Owner)
            .Where(offer => offer.OfferedById == memberId || offer.WishlistItem.OwnerId == memberId)
            .OrderByDescending(offer => offer.CreatedOn)
            .ThenByDescending(offer => offer.Id)
            .ToListAsync(cancellationToken);

    public Task<Offer?> FindByIdWithDetailsAsync(int id, CancellationToken cancellationToken = default) =>
        db.Offers
            .Include(offer => offer.AskedGame)
            .Include(offer => offer.WishlistItem)
            .FirstOrDefaultAsync(offer => offer.Id == id, cancellationToken);

    public Task<List<Offer>> FindOtherOpenByBidderForGameAsync(
        int excludedOfferId,
        string offeredById,
        int wantedGameId,
        CancellationToken cancellationToken = default) =>
        db.Offers
            .Where(offer => offer.Id != excludedOfferId
                && offer.Status == OfferStatus.Open
                && offer.OfferedById == offeredById
                && offer.WishlistItem.GameId == wantedGameId)
            .ToListAsync(cancellationToken);

    public Task<List<Offer>> FindOpenByOtherBiddersForItemAsync(
        int wishlistItemId,
        string excludedBidderId,
        CancellationToken cancellationToken = default) =>
        db.Offers
            .Where(offer => offer.WishlistItemId == wishlistItemId
                && offer.Status == OfferStatus.Open
                && offer.OfferedById != excludedBidderId)
            .ToListAsync(cancellationToken);

    public Task AddAsync(Offer offer, CancellationToken cancellationToken = default)
    {
        db.Offers.Add(offer);
        return db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        db.SaveChangesAsync(cancellationToken);
}
