namespace GameShelf.Server.Models;

// Of een bod nog geldig is wordt berekend uit CreatedOn, nooit opgeslagen
public class Offer
{
    public int Id { get; set; }
    public int WishlistItemId { get; set; }
    public WishlistItem WishlistItem { get; set; } = null!;
    public string OfferedById { get; set; } = "";
    public Member OfferedBy { get; set; } = null!;
    public int AskedGameId { get; set; }
    public Game AskedGame { get; set; } = null!;
    public DateOnly CreatedOn { get; set; }
    public OfferStatus Status { get; set; }
}
