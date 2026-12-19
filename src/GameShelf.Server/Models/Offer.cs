using System.ComponentModel.DataAnnotations;

namespace GameShelf.Server.Models;

// The names equal the values in src/types/index.ts and are stored as text
public enum OfferStatus { Open, Accepted, Rejected, Cancelled }

// Whether an offer is still valid is computed from CreatedOn, never stored
public class Offer : IEntity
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
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
