namespace GameShelf.Server.Features.Wishlist;

// DTO for creating a wishlist item
public class CreateWishlistItemDto
{
    public int GameId { get; set; }
    public int Priority { get; set; }
    public string? Note { get; set; }
}

// DTO for updating a wishlist item
public class UpdateWishlistItemDto
{
    public int GameId { get; set; }
    public int Priority { get; set; }
    public string? Note { get; set; }
}

// DTO for returning a wishlist item
public class WishlistItemDto
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public int GameId { get; set; }
    public string GameName { get; set; } = "";
    public int Priority { get; set; }
    public string? Note { get; set; }
    public bool IsFulfilled { get; set; }
}
