using GameShelf.Server.Dtos;

namespace GameShelf.Server.Services;

public interface IMemberProfileService
{
    Task<List<MemberDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<MemberDto?> GetByIdAsync(string memberId, CancellationToken cancellationToken = default);
}
