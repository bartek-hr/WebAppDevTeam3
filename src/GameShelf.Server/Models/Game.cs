namespace GameShelf.Server.Models;

// One game is one edition: the NL and EN edition of the same title are two games
public class Game : IEntity
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Publisher { get; set; } = "";
    public int ReleaseYear { get; set; }
    public string Category { get; set; } = "";
    public int MinPlayers { get; set; }
    public int MaxPlayers { get; set; }
    public int PlayingTimeMinutes { get; set; }
    public string? BoxImageUrl { get; set; }
}
