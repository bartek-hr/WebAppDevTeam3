using GameShelf.Server.Models;
using GameShelf.Server.Repositories;

namespace GameShelf.Server.Features.Wishlist;

public interface IWishlistService
{
    Task<IEnumerable<WishlistItemDto>> GetMyWishlistAsync(string ownerId);
    Task<IEnumerable<WishlistItemDto>> GetAllAsync(int? gameId, string? memberId);
    Task<WishlistItemDto?> GetByIdAsync(int id);
    Task<WishlistItemDto> CreateAsync(string ownerId, CreateWishlistItemDto dto);
    Task<WishlistItemDto?> UpdateAsync(int id, string ownerId, UpdateWishlistItemDto dto);
    Task<bool> DeleteAsync(int id, string ownerId);
    Task<bool> CanReceiveOffersAsync(int wishlistItemId);
}

public class WishlistService(IWishlistItemRepository itemRepository, IGameRepository gameRepository) : IWishlistService
{
    public async Task<IEnumerable<WishlistItemDto>> GetMyWishlistAsync(string ownerId)
    {
        var items = await itemRepository.GetAllAsync(ownerId: ownerId);

        return items.Select(MapToDto);
    }

    public async Task<IEnumerable<WishlistItemDto>> GetAllAsync(int? gameId, string? memberId)
    {
        var items = await itemRepository.GetAllAsync(gameId, string.IsNullOrWhiteSpace(memberId) ? null : memberId);
        return items.Select(MapToDto);
    }

    public async Task<WishlistItemDto?> GetByIdAsync(int id)
    {
        var item = await itemRepository.GetByIdAsync(id);

        return item is null ? null : MapToDto(item);
    }

    public async Task<WishlistItemDto> CreateAsync(string ownerId, CreateWishlistItemDto dto)
    {
        ValidatePriority(dto.Priority);

        if (!await gameRepository.ExistsAsync(dto.GameId))
            throw new ArgumentException("Game does not exist.");

        var item = new WishlistItem
        {
            OwnerId = ownerId,
            GameId = dto.GameId,
            Priority = dto.Priority,
            Note = dto.Note,
            IsFulfilled = false,
        };

        await itemRepository.AddAsync(item);

        return (await GetByIdAsync(item.Id))!;
    }

    public async Task<WishlistItemDto?> UpdateAsync(int id, string ownerId, UpdateWishlistItemDto dto)
    {
        ValidatePriority(dto.Priority);

        var item = await itemRepository.FindOwnedAsync(id, ownerId);
        if (item is null)
            return null;

        if (item.IsFulfilled)
            throw new InvalidOperationException("This wishlist item is already fulfilled.");

        // Offers are made for a specific game, so the game cannot be swapped once offers exist
        if (dto.GameId != item.GameId && await itemRepository.HasOffersAsync(item.Id))
            throw new InvalidOperationException("This wishlist item already has offers and its game cannot be changed.");

        if (!await gameRepository.ExistsAsync(dto.GameId))
            throw new ArgumentException("Game does not exist.");

        item.GameId = dto.GameId;
        item.Priority = dto.Priority;
        item.Note = dto.Note;

        await itemRepository.SaveChangesAsync();

        return await GetByIdAsync(item.Id);
    }

    public async Task<bool> DeleteAsync(int id, string ownerId)
    {
        var item = await itemRepository.FindOwnedAsync(id, ownerId);
        if (item is null)
            return false;

        // Offers restrict deleting their wishlist item in the database
        if (await itemRepository.HasOffersAsync(item.Id))
            throw new InvalidOperationException("This wishlist item has offers and cannot be deleted.");

        await itemRepository.DeleteAsync(item);

        return true;
    }

    public async Task<bool> CanReceiveOffersAsync(int wishlistItemId)
    {
        var item = await itemRepository.GetByIdAsync(wishlistItemId);

        return item is not null && !item.IsFulfilled;
    }

    private static void ValidatePriority(int priority)
    {
        if (priority < 1 || priority > 5)
            throw new ArgumentException("Priority must be between 1 and 5.");
    }

    private static WishlistItemDto MapToDto(WishlistItem item) => new()
    {
        Id = item.Id,
        OwnerId = item.OwnerId,
        OwnerName = item.Owner?.UserName ?? "",
        GameId = item.GameId,
        GameName = item.Game?.Title ?? "",
        Priority = item.Priority,
        Note = item.Note,
        IsFulfilled = item.IsFulfilled,
    };
}
