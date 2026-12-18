using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

// Get... returns read-only requests, Find... returns tracked requests that can be changed and saved
public interface ILoanRequestRepository
{
    Task<List<LoanRequest>> GetForMemberAsync(string memberId, CancellationToken cancellationToken = default);
    Task<LoanRequest?> FindByIdWithBoxAsync(int id, CancellationToken cancellationToken = default);
    // Pending, or approved and not yet handed over
    Task<bool> HasOpenRequestAsync(int boxId, string requesterId, CancellationToken cancellationToken = default);
    Task<List<LoanRequest>> FindPendingForBoxAsync(int boxId, int? excludeRequestId = null, CancellationToken cancellationToken = default);
    Task<bool> HasApprovedAwaitingLoanAsync(int boxId, CancellationToken cancellationToken = default);
    Task AddAsync(LoanRequest request, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class LoanRequestRepository(GameShelfDbContext db) : ILoanRequestRepository
{
    public Task<List<LoanRequest>> GetForMemberAsync(string memberId, CancellationToken cancellationToken = default) =>
        db.LoanRequests
            .AsNoTracking()
            .Include(request => request.Box).ThenInclude(box => box.Game)
            .Where(request => request.RequesterId == memberId || request.Box.OwnerId == memberId)
            .OrderBy(request => request.CreatedOn)
            .ThenBy(request => request.Id)
            .ToListAsync(cancellationToken);

    public Task<LoanRequest?> FindByIdWithBoxAsync(int id, CancellationToken cancellationToken = default) =>
        db.LoanRequests
            .Include(request => request.Box).ThenInclude(box => box.Game)
            .FirstOrDefaultAsync(request => request.Id == id, cancellationToken);

    public Task<bool> HasOpenRequestAsync(int boxId, string requesterId, CancellationToken cancellationToken = default) =>
        db.LoanRequests.AnyAsync(
            request => request.BoxId == boxId
                && request.RequesterId == requesterId
                && (request.Status == LoanRequestStatus.Pending
                    || (request.Status == LoanRequestStatus.Approved
                        && !db.Loans.Any(loan => loan.LoanRequestId == request.Id))),
            cancellationToken);

    public Task<List<LoanRequest>> FindPendingForBoxAsync(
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

    public Task<bool> HasApprovedAwaitingLoanAsync(int boxId, CancellationToken cancellationToken = default) =>
        db.LoanRequests.AnyAsync(
            request => request.BoxId == boxId
                && request.Status == LoanRequestStatus.Approved
                && !db.Loans.Any(loan => loan.LoanRequestId == request.Id),
            cancellationToken);

    public Task AddAsync(LoanRequest request, CancellationToken cancellationToken = default)
    {
        db.LoanRequests.Add(request);
        return db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        db.SaveChangesAsync(cancellationToken);
}
