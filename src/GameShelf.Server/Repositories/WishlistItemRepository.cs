using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

// Get... returns read-only items with owner and game, Find... returns a tracked item that can be changed and saved
public interface IWishlistItemRepository
{
    // Both filters are optional: null means no filter
    Task<List<WishlistItem>> GetAllAsync(int? gameId = null, string? ownerId = null, CancellationToken cancellationToken = default);
    Task<WishlistItem?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<WishlistItem?> FindOwnedAsync(int id, string ownerId, CancellationToken cancellationToken = default);
    Task<bool> HasOpenOffersAsync(int wishlistItemId, CancellationToken cancellationToken = default);
    Task AddAsync(WishlistItem item, CancellationToken cancellationToken = default);
    // Also deletes the item's offers, which would block the delete in the database
    Task DeleteAsync(WishlistItem item, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class WishlistItemRepository(GameShelfDbContext db) : IWishlistItemRepository
{
    private IQueryable<WishlistItem> ReadOnlyItems =>
        db.WishlistItems.AsNoTracking().Include(item => item.Owner).Include(item => item.Game);

    public Task<List<WishlistItem>> GetAllAsync(
        int? gameId = null,
        string? ownerId = null,
        CancellationToken cancellationToken = default)
    {
        var query = ReadOnlyItems;

        if (gameId.HasValue)
            query = query.Where(item => item.GameId == gameId.Value);

        if (ownerId is not null)
            query = query.Where(item => item.OwnerId == ownerId);

        return query.ToListAsync(cancellationToken);
    }

    public Task<WishlistItem?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        ReadOnlyItems.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public Task<WishlistItem?> FindOwnedAsync(int id, string ownerId, CancellationToken cancellationToken = default) =>
        db.WishlistItems.FirstOrDefaultAsync(item => item.Id == id && item.OwnerId == ownerId, cancellationToken);

    public Task<bool> HasOpenOffersAsync(int wishlistItemId, CancellationToken cancellationToken = default) =>
        db.Offers.AnyAsync(
            offer => offer.WishlistItemId == wishlistItemId && offer.Status == OfferStatus.Open,
            cancellationToken);

    public Task AddAsync(WishlistItem item, CancellationToken cancellationToken = default)
    {
        db.WishlistItems.Add(item);
        return db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(WishlistItem item, CancellationToken cancellationToken = default)
    {
        db.Offers.RemoveRange(await db.Offers.Where(offer => offer.WishlistItemId == item.Id).ToListAsync(cancellationToken));
        db.WishlistItems.Remove(item);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        db.SaveChangesAsync(cancellationToken);
}
