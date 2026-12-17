using System.ComponentModel.DataAnnotations;
using GameShelf.Server.Models;

namespace GameShelf.Server.Features.Auth;

public sealed record MemberDto(
    string Id,
    string UserName,
    string Email,
    bool IsCommittee);

public sealed record AuthResponseDto(
    string Token,
    MemberDto Member);

public sealed record RegisterRequest(
    [Required(ErrorMessage = "Vul een gebruikersnaam in.")]
    [StringLength(30, MinimumLength = 3, ErrorMessage = "Gebruikersnaam moet tussen 3 en 30 tekens lang zijn.")]
    [RegularExpression(@"^[a-zA-Z0-9._-]+$", ErrorMessage = "Gebruikersnaam mag alleen letters, cijfers, punt, streepje en underscore bevatten.")]
    string? UserName,

    [Required(ErrorMessage = "Vul een e-mailadres in.")]
    [StringLength(256, ErrorMessage = "E-mailadres mag maximaal 256 tekens lang zijn.")]
    [EmailAddress(ErrorMessage = "Vul een geldig e-mailadres in.")]
    string? Email,

    [Required(ErrorMessage = "Vul een wachtwoord in.")]
    [MinLength(8, ErrorMessage = "Wachtwoord moet minimaal 8 tekens lang zijn.")]
    string? Password);

public sealed record LoginRequest(
    [Required(ErrorMessage = "Vul je gebruikersnaam of e-mailadres in.")]
    string? UserNameOrEmail,

    [Required(ErrorMessage = "Vul je wachtwoord in.")]
    string? Password);

internal static class AuthMappings
{
    public static MemberDto ToDto(this Member member, bool isCommittee) => new(
        member.Id,
        member.UserName ?? string.Empty,
        member.Email ?? string.Empty,
        isCommittee);
}
