using GameShelf.Server.Data;
using GameShelf.Server.Features.Auth;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

public interface IMemberRepository
{
    Task<List<Member>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Member?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default);

    // The Identity role "Committee" is the only source of truth, not Member.IsCommittee
    Task<HashSet<string>> GetCommitteeMemberIdsAsync(CancellationToken cancellationToken = default);
}

public sealed class MemberRepository(GameShelfDbContext db) : IMemberRepository
{
    private static readonly string NormalizedCommitteeRole = AuthRoles.Committee.ToUpperInvariant();

    public Task<List<Member>> GetAllAsync(CancellationToken cancellationToken = default) =>
        db.Users
            .AsNoTracking()
            .OrderBy(member => member.UserName)
            .ThenBy(member => member.Id)
            .ToListAsync(cancellationToken);

    public Task<Member?> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
        db.Users.AsNoTracking().FirstOrDefaultAsync(member => member.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default) =>
        db.Users.AnyAsync(member => member.Id == id, cancellationToken);

    public Task<HashSet<string>> GetCommitteeMemberIdsAsync(CancellationToken cancellationToken = default) =>
        (from userRole in db.UserRoles
         join role in db.Roles on userRole.RoleId equals role.Id
         where role.NormalizedName == NormalizedCommitteeRole || role.Name == AuthRoles.Committee
         select userRole.UserId)
        .Distinct()
        .ToHashSetAsync(cancellationToken);
}
