namespace GameShelf.Server.Features.Sessions;

// DTO for creating a game session
public class CreateSessionDto
{
    public string Title { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public string Place { get; set; } = "";
    public int Capacity { get; set; }
}

// DTO for updating a game session
public class UpdateSessionDto
{
    public string Title { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public string Place { get; set; } = "";
    public int Capacity { get; set; }
}

// DTO for returning a game session
public class SessionDto
{
    public int Id { get; set; }
    public string HostId { get; set; } = "";
    public string HostName { get; set; } = "";
    public string Title { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public string Place { get; set; } = "";
    public int Capacity { get; set; }
    public bool IsCancelled { get; set; }
}
