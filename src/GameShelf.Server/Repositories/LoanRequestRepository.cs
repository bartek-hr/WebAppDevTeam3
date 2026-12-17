using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

// Get... returns read-only requests, Find... and GetPendingForBoxAsync return tracked requests that can be changed and saved
public interface ILoanRequestRepository
{
    // Requests a member made or received as box owner
    Task<List<LoanRequest>> GetForMemberAsync(string memberId, CancellationToken cancellationToken = default);
    Task<LoanRequest?> FindByIdWithBoxAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> HasPendingRequestAsync(int boxId, string requesterId, CancellationToken cancellationToken = default);
    // Pending requests for a box, optionally without one request
    Task<List<LoanRequest>> GetPendingForBoxAsync(int boxId, int? excludeRequestId = null, CancellationToken cancellationToken = default);
    // True when an approved request for the box has no loan yet
    Task<bool> HasApprovedAwaitingLoanAsync(int boxId, CancellationToken cancellationToken = default);
    Task AddAsync(LoanRequest request, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class LoanRequestRepository(GameShelfDbContext db) : ILoanRequestRepository
{
    public Task<List<LoanRequest>> GetForMemberAsync(string memberId, CancellationToken cancellationToken = default) =>
        db.LoanRequests
            .AsNoTracking()
            .Where(request => request.RequesterId == memberId || request.Box.OwnerId == memberId)
            .OrderBy(request => request.CreatedOn)
            .ThenBy(request => request.Id)
            .ToListAsync(cancellationToken);

    public Task<LoanRequest?> FindByIdWithBoxAsync(int id, CancellationToken cancellationToken = default) =>
        db.LoanRequests
            .Include(request => request.Box)
            .FirstOrDefaultAsync(request => request.Id == id, cancellationToken);

    public Task<bool> HasPendingRequestAsync(int boxId, string requesterId, CancellationToken cancellationToken = default) =>
        db.LoanRequests.AnyAsync(
            request => request.BoxId == boxId
                && request.RequesterId == requesterId
                && request.Status == LoanRequestStatus.Pending,
            cancellationToken);

    public Task<List<LoanRequest>> GetPendingForBoxAsync(
        int boxId,
        int? excludeRequestId = null,
        CancellationToken cancellationToken = default)
    {
        var query = db.LoanRequests
            .Where(request => request.BoxId == boxId && request.Status == LoanRequestStatus.Pending);

        if (excludeRequestId.HasValue)
            query = query.Where(request => request.Id != excludeRequestId.Value);

        return query.ToListAsync(cancellationToken);
    }

    // Older loans have no LoanRequestId, so they are matched on box, borrower and start date
    public Task<bool> HasApprovedAwaitingLoanAsync(int boxId, CancellationToken cancellationToken = default) =>
        db.LoanRequests.AnyAsync(
            request => request.BoxId == boxId
                && request.Status == LoanRequestStatus.Approved
                && !db.Loans.Any(loan =>
                    loan.LoanRequestId == request.Id
                    || (loan.LoanRequestId == null
                        && loan.BoxId == request.BoxId
                        && loan.BorrowerId == request.RequesterId
                        && loan.StartDate >= request.CreatedOn)),
            cancellationToken);

    public Task AddAsync(LoanRequest request, CancellationToken cancellationToken = default)
    {
        db.LoanRequests.Add(request);
        return db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        db.SaveChangesAsync(cancellationToken);
}
