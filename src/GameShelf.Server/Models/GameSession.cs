namespace GameShelf.Server.Models;

public class GameSession : IEntity
{
    public int Id { get; set; }
    public string HostId { get; set; } = "";
    public Member Host { get; set; } = null!;
    public string Title { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public string Place { get; set; } = "";
    public int Capacity { get; set; }
    public bool IsCancelled { get; set; }
    public ICollection<Signup> Signups { get; set; } = [];
}
