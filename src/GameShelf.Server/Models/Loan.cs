namespace GameShelf.Server.Models;

// Of een lening te laat is wordt berekend uit ReturnDate en ReturnedOn, nooit opgeslagen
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
    // De goedgekeurde aanvraag waaruit de lening is gestart
    public int? LoanRequestId { get; set; }
    public LoanRequest? LoanRequest { get; set; }
}
