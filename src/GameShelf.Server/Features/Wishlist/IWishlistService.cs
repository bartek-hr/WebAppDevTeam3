namespace GameShelf.Server.Features.Wishlist;

public interface IWishlistService
{
    Task<IEnumerable<WishlistItemDto>> GetMyWishlistAsync(string ownerId);

    Task<IEnumerable<WishlistItemDto>> GetAllAsync(
        int? gameId,
        string? memberId);

    Task<WishlistItemDto?> GetByIdAsync(int id);

    Task<WishlistItemDto> CreateAsync(
        string ownerId,
        CreateWishlistItemDto dto);

    Task<WishlistItemDto?> UpdateAsync(
        int id,
        string ownerId,
        UpdateWishlistItemDto dto);

    Task<bool> DeleteAsync(int id, string ownerId);
    Task<bool> CanReceiveOffersAsync(int wishlistItemId);
}