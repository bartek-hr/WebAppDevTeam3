using System.ComponentModel.DataAnnotations;

namespace GameShelf.Server.Models;

public class WishlistItem : IEntity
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
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
