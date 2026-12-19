using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Models;

// Confirmed spot or waiting list; CreatedAt determines the order on the waiting list
[Index(nameof(SessionId), nameof(MemberId), IsUnique = true)]
public class Signup : IEntity
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public GameSession Session { get; set; } = null!;
    public string MemberId { get; set; } = "";
    public Member Member { get; set; } = null!;
    public bool IsConfirmed { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? BroughtGameId { get; set; }
    public Game? BroughtGame { get; set; }
}
