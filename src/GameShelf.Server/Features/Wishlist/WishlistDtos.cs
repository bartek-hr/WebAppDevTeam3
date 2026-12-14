namespace GameShelf.Server.Features.Wishlist;

// DTO voor het aanmaken van een wishlistitem
public class CreateWishlistItemDto
{
    public int GameId { get; set; }
    public int Priority { get; set; }
    public string? Note { get; set; }
}

// DTO voor het aanpassen van een wishlistitem
public class UpdateWishlistItemDto
{
    public int GameId { get; set; }
    public int Priority { get; set; }
    public string? Note { get; set; }
}

// DTO voor het terugsturen van een wishlistitem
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