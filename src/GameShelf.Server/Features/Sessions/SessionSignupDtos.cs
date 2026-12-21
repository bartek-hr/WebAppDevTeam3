namespace GameShelf.Server.Features.Sessions;

public class SignupDto
{
    public int Id { get; set; }
    public string MemberId { get; set; } = "";
    public string MemberName { get; set; } = "";
    public bool IsConfirmed { get; set; }
    public DateTime CreatedAt { get; set; }

    public int? BroughtGameId { get; set; }
    public string? BroughtGameTitle { get; set; }
    public bool? BroughtGameFits { get; set; }
}

public class SessionSignupsDto
{
    public int SessionId { get; set; }
    public int Capacity { get; set; }
    public int ConfirmedCount { get; set; }
    public int WaitingCount { get; set; }

    public List<SignupDto> Signups { get; set; } = [];
}

public class TransferHostDto
{
    public string MemberId { get; set; } = "";
}

public class SignupGameDto
{
    public int? GameId { get; set; }
}
