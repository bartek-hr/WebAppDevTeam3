namespace GameShelf.Server.Models;

// Whether a loan is late is computed from ReturnDate and ReturnedOn, never stored
public class Loan : IEntity
{
    public int Id { get; set; }
    public int BoxId { get; set; }
    public Box Box { get; set; } = null!;
    public string BorrowerId { get; set; } = "";
    public Member Borrower { get; set; } = null!;
    public DateOnly StartDate { get; set; }
    public DateOnly ReturnDate { get; set; }
    public bool IsExtended { get; set; }
    public DateOnly? ReturnedOn { get; set; }
    // The approved request this loan was started from
    public int? LoanRequestId { get; set; }
    public LoanRequest? LoanRequest { get; set; }
}
