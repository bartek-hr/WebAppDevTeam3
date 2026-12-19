namespace GameShelf.Server.Models;

// Eén game is één editie: de NL- en EN-editie van dezelfde titel zijn twee games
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
