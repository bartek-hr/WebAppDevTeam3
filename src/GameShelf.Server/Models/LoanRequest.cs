using System.ComponentModel.DataAnnotations;

namespace GameShelf.Server.Models;

// The names equal the values in src/types/index.ts and are stored as text
public enum LoanRequestStatus { Pending, Approved, Rejected }

public class LoanRequest : IEntity
{
    public int Id { get; set; }
    public int BoxId { get; set; }
    public Box Box { get; set; } = null!;
    public string RequesterId { get; set; } = "";
    public Member Requester { get; set; } = null!;
    public LoanRequestStatus Status { get; set; }
    public DateOnly CreatedOn { get; set; }
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
