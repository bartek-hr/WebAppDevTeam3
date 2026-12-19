namespace GameShelf.Server.Models;

// The physical box on the lending list; separate from the owner's collection
public class Box : IEntity
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = "";
    public Member Owner { get; set; } = null!;
    public int GameId { get; set; }
    public Game Game { get; set; } = null!;
    public string Condition { get; set; } = "";
    // Removed from the lending list; the row stays for the requests and loans
    public bool IsRemoved { get; set; }
}
