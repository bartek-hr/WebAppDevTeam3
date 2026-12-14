using GameShelf.Server.Data;
using GameShelf.Server.Features.Auth;
using GameShelf.Server.Shared;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Features.Members;

public interface IMembersService
{
    Task<ServiceResult<List<MemberDto>>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<MemberDto>> GetByIdAsync(string memberId, CancellationToken cancellationToken = default);
}

public sealed class MembersService(GameShelfDbContext db) : IMembersService
{
    private static readonly string NormalizedCommitteeRole = AuthRoles.Committee.ToUpperInvariant();

    public async Task<ServiceResult<List<MemberDto>>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        // Enige bron van waarheid voor bestuurslidmaatschap: de Identity-rol "Committee"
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

        var profiles = members
            .Select(m => new MemberDto(m.Id, m.UserName ?? string.Empty, m.Email ?? string.Empty, committeeMemberIds.Contains(m.Id)))
            .ToList();

        return ServiceResult<List<MemberDto>>.Ok(profiles);
    }

    public async Task<ServiceResult<MemberDto>> GetByIdAsync(
        string memberId,
        CancellationToken cancellationToken = default)
    {
        var member = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == memberId, cancellationToken);

        if (member is null)
            return ServiceResult<MemberDto>.NotFound("Lid niet gevonden.");

        var isCommittee = await (
            from userRole in db.UserRoles
            join role in db.Roles on userRole.RoleId equals role.Id
            where userRole.UserId == member.Id
                  && (role.NormalizedName == NormalizedCommitteeRole || role.Name == AuthRoles.Committee)
            select userRole.UserId
        ).AnyAsync(cancellationToken);

        return ServiceResult<MemberDto>.Ok(
            new MemberDto(member.Id, member.UserName ?? string.Empty, member.Email ?? string.Empty, isCommittee));
    }
}
