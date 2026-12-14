using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace GameShelf.Server.Shared;

public static class CurrentUserExtensions
{
    public static string? GetMemberId(this ClaimsPrincipal user)
    {
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return string.IsNullOrWhiteSpace(id) ? null : id;
    }
}
