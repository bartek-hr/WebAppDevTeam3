using GameShelf.Server.Features.Auth;
using GameShelf.Server.Repositories;
using GameShelf.Server.Shared;

namespace GameShelf.Server.Features.Members;

public interface IMembersService
{
    Task<ServiceResult<List<MemberDto>>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<MemberDto>> GetByIdAsync(string memberId, CancellationToken cancellationToken = default);
}

public sealed class MembersService(IMemberRepository memberRepository) : IMembersService
{
    public async Task<ServiceResult<List<MemberDto>>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var committeeMemberIds = await memberRepository.GetCommitteeMemberIdsAsync(cancellationToken);
        var members = await memberRepository.GetAllAsync(cancellationToken);

        var profiles = members
            .Select(m => new MemberDto(m.Id, m.UserName ?? string.Empty, m.Email ?? string.Empty, committeeMemberIds.Contains(m.Id)))
            .ToList();

        return ServiceResult<List<MemberDto>>.Ok(profiles);
    }

    public async Task<ServiceResult<MemberDto>> GetByIdAsync(
        string memberId,
        CancellationToken cancellationToken = default)
    {
        var member = await memberRepository.GetByIdAsync(memberId, cancellationToken);

        if (member is null)
            return ServiceResult<MemberDto>.NotFound("Lid niet gevonden.");

        var committeeMemberIds = await memberRepository.GetCommitteeMemberIdsAsync(cancellationToken);

        return ServiceResult<MemberDto>.Ok(
            new MemberDto(member.Id, member.UserName ?? string.Empty, member.Email ?? string.Empty, committeeMemberIds.Contains(member.Id)));
    }
}
