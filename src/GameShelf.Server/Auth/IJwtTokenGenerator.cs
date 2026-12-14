using GameShelf.Server.Models;

namespace GameShelf.Server.Auth;

public interface IJwtTokenGenerator
{
    string GenerateToken(Member member, IEnumerable<string> roles);
}
