namespace GameShelf.Server.Models;

public class Shelf : IEntity
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = "";
    public Member Owner { get; set; } = null!;
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsPublic { get; set; }
    public ICollection<CollectionRecord> Records { get; set; } = [];
}
