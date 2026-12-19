using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Models;

// The names equal the values in src/types/index.ts and are stored as text
public enum RecordStatus { NotPlayed, InProgress, Played }

// One record per game a member owns
[Index(nameof(OwnerId), nameof(GameId), IsUnique = true)]
public class CollectionRecord : IEntity
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = "";
    public Member Owner { get; set; } = null!;
    public int GameId { get; set; }
    public Game Game { get; set; } = null!;
    public RecordStatus Status { get; set; }
    public int Plays { get; set; }
    public int? Rating { get; set; }
    public string? Note { get; set; }
    public ICollection<Shelf> Shelves { get; set; } = [];
}
