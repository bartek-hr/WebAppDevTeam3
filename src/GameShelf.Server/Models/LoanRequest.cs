using System.ComponentModel.DataAnnotations;

namespace GameShelf.Server.Models;

// De namen zijn gelijk aan de waarden in src/types/index.ts en worden als tekst opgeslagen
public enum LoanRequestStatus { Pending, Approved, Rejected }

public class LoanRequest
{
    public int Id { get; set; }
    public int BoxId { get; set; }
    public Box Box { get; set; } = null!;
    public string RequesterId { get; set; } = "";
    public Member Requester { get; set; } = null!;
    public LoanRequestStatus Status { get; set; }
    public DateOnly CreatedOn { get; set; }
    // Concurrency token: of two simultaneous changes to this row only the first is saved, the second gets a 409
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
