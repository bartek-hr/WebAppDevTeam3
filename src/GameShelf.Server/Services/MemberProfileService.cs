using GameShelf.Server.Auth;
using GameShelf.Server.Data;
using GameShelf.Server.Dtos;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Services;

public class MemberProfileService(GameShelfDbContext db) : IMemberProfileService
{
    private static readonly string NormalizedCommitteeRole = AuthRoles.Committee.ToUpperInvariant();

    public async Task<List<MemberDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        // Enige bron van waarheid voor bestuurslidmaatschap: de Identity-rol AuthRoles.Committee (gelijk aan #41)
        var committeeMemberIds = await (
            from userRole in db.UserRoles
            join role in db.Roles on userRole.RoleId equals role.Id
            where role.NormalizedName == NormalizedCommitteeRole || role.Name == AuthRoles.Committee
            select userRole.UserId
        ).Distinct().ToHashSetAsync(cancellationToken);

        var members = await db.Users
            .AsNoTracking()
            .OrderBy(m => m.UserName)
            .ThenBy(m => m.Id)
            .ToListAsync(cancellationToken);

        return members
            .Select(m => ToDto(m, committeeMemberIds.Contains(m.Id)))
            .ToList();
    }

    public async Task<MemberDto?> GetByIdAsync(string memberId, CancellationToken cancellationToken = default)
    {
        var member = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == memberId, cancellationToken);

        if (member is null)
            return null;

        var isCommittee = await (
            from userRole in db.UserRoles
            join role in db.Roles on userRole.RoleId equals role.Id
            where userRole.UserId == member.Id
                  && (role.NormalizedName == NormalizedCommitteeRole || role.Name == AuthRoles.Committee)
            select userRole.UserId
        ).AnyAsync(cancellationToken);

        return ToDto(member, isCommittee);
    }

    private static MemberDto ToDto(Member member, bool isCommittee) =>
        new(member.Id, member.UserName ?? string.Empty, member.Email ?? string.Empty, isCommittee);
}
