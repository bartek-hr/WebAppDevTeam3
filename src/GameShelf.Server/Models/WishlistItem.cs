using System.ComponentModel.DataAnnotations;

namespace GameShelf.Server.Models;

public class WishlistItem
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = "";
    public Member Owner { get; set; } = null!;
    public int GameId { get; set; }
    public Game Game { get; set; } = null!;
    public int Priority { get; set; }
    public string? Note { get; set; }
    public bool IsFulfilled { get; set; }
    public ICollection<Offer> Offers { get; set; } = [];
    // Concurrency token: of two simultaneous changes to this row only the first is saved, the second gets a 409
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
