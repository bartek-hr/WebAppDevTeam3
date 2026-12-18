namespace GameShelf.Server.Models;

// De fysieke doos op de uitleenlijst; staat los van de collectie van de eigenaar
public class Box : IEntity
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = "";
    public Member Owner { get; set; } = null!;
    public int GameId { get; set; }
    public Game Game { get; set; } = null!;
    public string Condition { get; set; } = "";
    // Van de uitleenlijst gehaald; de rij blijft voor de aanvragen en leningen
    public bool IsRemoved { get; set; }
}
