namespace GameShelf.Server.Models;

public class LoanRequest
{
    public int Id { get; set; }
    public int BoxId { get; set; }
    public Box Box { get; set; } = null!;
    public string RequesterId { get; set; } = "";
    public Member Requester { get; set; } = null!;
    public LoanRequestStatus Status { get; set; }
    public DateOnly CreatedOn { get; set; }
}
