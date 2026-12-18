using GameShelf.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

// A loan is active until ReturnedOn is set
public interface ILoanRepository
{
    Task<HashSet<int>> GetActiveLoanBoxIdsAsync(CancellationToken cancellationToken = default);
    Task<bool> HasActiveLoanAsync(int boxId, CancellationToken cancellationToken = default);
    // True when a loan was started from this request
    Task<bool> HasLoanForRequestAsync(int requestId, CancellationToken cancellationToken = default);
}

public sealed class LoanRepository(GameShelfDbContext db) : ILoanRepository
{
    public Task<HashSet<int>> GetActiveLoanBoxIdsAsync(CancellationToken cancellationToken = default) =>
        db.Loans
            .AsNoTracking()
            .Where(loan => loan.ReturnedOn == null)
            .Select(loan => loan.BoxId)
            .Distinct()
            .ToHashSetAsync(cancellationToken);

    public Task<bool> HasActiveLoanAsync(int boxId, CancellationToken cancellationToken = default) =>
        db.Loans.AnyAsync(loan => loan.BoxId == boxId && loan.ReturnedOn == null, cancellationToken);

    public Task<bool> HasLoanForRequestAsync(int requestId, CancellationToken cancellationToken = default) =>
        db.Loans.AnyAsync(loan => loan.LoanRequestId == requestId, cancellationToken);
}
