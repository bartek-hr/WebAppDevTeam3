using System.ComponentModel.DataAnnotations;

namespace GameShelf.Server.Models;

// De namen zijn gelijk aan de waarden in src/types/index.ts en worden als tekst opgeslagen
public enum OfferStatus { Open, Accepted, Rejected, Cancelled }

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
    // Concurrency token: of two simultaneous changes to this row only the first is saved, the second gets a 409
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
