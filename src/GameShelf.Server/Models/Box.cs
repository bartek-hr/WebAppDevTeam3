namespace GameShelf.Server.Models;

// De fysieke doos op de uitleenlijst; staat los van de collectie van de eigenaar
public class Box
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = "";
    public Member Owner { get; set; } = null!;
    public int GameId { get; set; }
    public Game Game { get; set; } = null!;
    public string Condition { get; set; } = "";
    // Removing a box from the lending list hides it while keeping request and loan history intact
    public bool IsRemoved { get; set; }
}
