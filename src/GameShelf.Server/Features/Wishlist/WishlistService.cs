using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Features.Wishlist;

public class WishlistService : IWishlistService
{
    private readonly GameShelfDbContext _context;

    public WishlistService(GameShelfDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<WishlistItemDto>> GetMyWishlistAsync(
        string ownerId)
    {
        var items = await _context.WishlistItems
            .AsNoTracking()
            .Include(w => w.Owner)
            .Include(w => w.Game)
            .Where(w => w.OwnerId == ownerId)
            .ToListAsync();

        return items.Select(MapToDto);
    }

    public async Task<IEnumerable<WishlistItemDto>> GetAllAsync(
        int? gameId,
        string? memberId)
    {
        var query = _context.WishlistItems
            .AsNoTracking()
            .Include(w => w.Owner)
            .Include(w => w.Game)
            .AsQueryable();

        if (gameId.HasValue)
            query = query.Where(w => w.GameId == gameId.Value);

        if (!string.IsNullOrWhiteSpace(memberId))
            query = query.Where(w => w.OwnerId == memberId);

        var items = await query.ToListAsync();
        return items.Select(MapToDto);
    }

    public async Task<WishlistItemDto?> GetByIdAsync(int id)
    {
        var item = await _context.WishlistItems
            .AsNoTracking()
            .Include(w => w.Owner)
            .Include(w => w.Game)
            .FirstOrDefaultAsync(w => w.Id == id);

        return item == null ? null : MapToDto(item);
    }

    public async Task<WishlistItemDto> CreateAsync(
        string ownerId,
        CreateWishlistItemDto dto)
    {
        ValidatePriority(dto.Priority);

        var gameExists = await _context.Games
            .AnyAsync(g => g.Id == dto.GameId);

        if (!gameExists)
            throw new ArgumentException("Game does not exist.");

        var item = new WishlistItem
        {
            OwnerId = ownerId,
            GameId = dto.GameId,
            Priority = dto.Priority,
            Note = dto.Note,
            IsFulfilled = false
        };

        _context.WishlistItems.Add(item);
        await _context.SaveChangesAsync();

        return (await GetByIdAsync(item.Id))!;
    }

    public async Task<WishlistItemDto?> UpdateAsync(
        int id,
        string ownerId,
        UpdateWishlistItemDto dto)
    {
        ValidatePriority(dto.Priority);

        var item = await _context.WishlistItems
            .FirstOrDefaultAsync(w => w.Id == id);

        if (item == null || item.OwnerId != ownerId)
            return null;

        if (item.IsFulfilled)
            throw new InvalidOperationException(
                "This wishlist item is already fulfilled.");

        var gameExists = await _context.Games
            .AnyAsync(g => g.Id == dto.GameId);

        if (!gameExists)
            throw new ArgumentException("Game does not exist.");

        item.GameId = dto.GameId;
        item.Priority = dto.Priority;
        item.Note = dto.Note;

        await _context.SaveChangesAsync();

        return await GetByIdAsync(item.Id);
    }

    public async Task<bool> DeleteAsync(int id, string ownerId)
    {
        var item = await _context.WishlistItems
            .FirstOrDefaultAsync(w => w.Id == id);

        if (item == null || item.OwnerId != ownerId)
            return false;

        _context.WishlistItems.Remove(item);

        await _context.SaveChangesAsync();

        return true;
    }

    private static void ValidatePriority(int priority)
    {
        if (priority < 1 || priority > 5)
            throw new ArgumentException(
                "Priority must be between 1 and 5.");
    }

    private static WishlistItemDto MapToDto(WishlistItem item)
    {
        return new WishlistItemDto
        {
            Id = item.Id,
            OwnerId = item.OwnerId,
            OwnerName = item.Owner?.UserName ?? "",
            GameId = item.GameId,
            GameName = item.Game?.Title ?? "",
            Priority = item.Priority,
            Note = item.Note,
            IsFulfilled = item.IsFulfilled
        };
    }
    public async Task<bool> CanReceiveOffersAsync(int wishlistItemId)
    {
        var item = await _context.WishlistItems
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == wishlistItemId);

        return item != null && !item.IsFulfilled;
    }
}