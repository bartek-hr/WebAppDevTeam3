namespace GameShelf.Server.Models;

// De namen zijn gelijk aan de waarden in src/types/index.ts en worden als tekst opgeslagen
public enum RecordStatus { NotPlayed, InProgress, Played }

public enum LoanRequestStatus { Pending, Approved, Rejected }

public enum OfferStatus { Open, Accepted, Rejected, Cancelled }
