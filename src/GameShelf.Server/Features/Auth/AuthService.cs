using System.Text;
using GameShelf.Server.Models;
using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Features.Auth;

public interface IAuthService
{
    Task<ServiceResult<AuthResponseDto>> RegisterAsync(RegisterRequest request);
    Task<ServiceResult<AuthResponseDto>> LoginAsync(LoginRequest request);
    Task<ServiceResult<MemberDto>> GetCurrentMemberAsync(string? memberId);
}

public sealed class AuthService(
    UserManager<Member> userManager,
    SignInManager<Member> signInManager,
    IJwtTokenGenerator tokenGenerator) : IAuthService
{
    private const string InvalidCredentialsMessage = "Gebruikersnaam/e-mailadres of wachtwoord klopt niet.";
    private const string DuplicateUserNameMessage = "Deze gebruikersnaam is al in gebruik.";
    private const string DuplicateEmailMessage = "Dit e-mailadres is al in gebruik.";

    // bcrypt ignores everything after 72 bytes; an accented letter or emoji takes more than one byte
    private const int MaxPasswordBytes = 72;

    public async Task<ServiceResult<AuthResponseDto>> RegisterAsync(RegisterRequest request)
    {
        var userName = request.UserName!.Trim();
        var email = request.Email!.Trim();
        var password = request.Password!;

        if (Encoding.UTF8.GetByteCount(password) > MaxPasswordBytes)
            return ServiceResult<AuthResponseDto>.BadRequest(
                "Wachtwoord is te lang: gebruik maximaal 72 tekens. Letters met accenten en emoji tellen voor meer dan één teken.");

        if (await userManager.FindByNameAsync(userName) is not null)
            return ServiceResult<AuthResponseDto>.Conflict(DuplicateUserNameMessage);

        if (await userManager.FindByEmailAsync(email) is not null)
            return ServiceResult<AuthResponseDto>.Conflict(DuplicateEmailMessage);

        var member = new Member
        {
            UserName = userName,
            Email = email,
            IsCommittee = false,
        };

        IdentityResult createResult;
        try
        {
            createResult = await userManager.CreateAsync(member, password);
        }
        catch (DbUpdateException)
        {
            var conflictMessage = await userManager.FindByNameAsync(userName) is not null
                ? DuplicateUserNameMessage
                : DuplicateEmailMessage;
            return ServiceResult<AuthResponseDto>.Conflict(conflictMessage);
        }

        if (!createResult.Succeeded)
            return MapCreateFailure(createResult.Errors);

        var roles = await userManager.GetRolesAsync(member);
        var isCommittee = roles.Contains(AuthRoles.Committee, StringComparer.OrdinalIgnoreCase);
        var token = tokenGenerator.GenerateToken(member, roles);

        return ServiceResult<AuthResponseDto>.Created(new AuthResponseDto(token, ToMemberDto(member, isCommittee)));
    }

    public async Task<ServiceResult<AuthResponseDto>> LoginAsync(LoginRequest request)
    {
        var identifier = request.UserNameOrEmail!.Trim();
        var member = await userManager.FindByNameAsync(identifier)
            ?? await userManager.FindByEmailAsync(identifier);

        if (member is null)
            return ServiceResult<AuthResponseDto>.Unauthorized(InvalidCredentialsMessage);

        var signInResult = await signInManager.CheckPasswordSignInAsync(member, request.Password!, lockoutOnFailure: true);
        if (!signInResult.Succeeded)
            return ServiceResult<AuthResponseDto>.Unauthorized(InvalidCredentialsMessage);

        var roles = await userManager.GetRolesAsync(member);
        var isCommittee = roles.Contains(AuthRoles.Committee, StringComparer.OrdinalIgnoreCase);
        var token = tokenGenerator.GenerateToken(member, roles);

        return ServiceResult<AuthResponseDto>.Ok(new AuthResponseDto(token, ToMemberDto(member, isCommittee)));
    }

    public async Task<ServiceResult<MemberDto>> GetCurrentMemberAsync(string? memberId)
    {
        if (string.IsNullOrWhiteSpace(memberId))
            return ServiceResult<MemberDto>.Unauthorized();

        var member = await userManager.FindByIdAsync(memberId);
        if (member is null)
            return ServiceResult<MemberDto>.Unauthorized();

        var isCommittee = await userManager.IsInRoleAsync(member, AuthRoles.Committee);
        return ServiceResult<MemberDto>.Ok(ToMemberDto(member, isCommittee));
    }

    private static MemberDto ToMemberDto(Member member, bool isCommittee) =>
        new(member.Id, member.UserName ?? string.Empty, member.Email ?? string.Empty, isCommittee);

    private static ServiceResult<AuthResponseDto> MapCreateFailure(IEnumerable<IdentityError> errors)
    {
        var errorList = errors.ToList();

        if (errorList.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateUserName)))
            return ServiceResult<AuthResponseDto>.Conflict(DuplicateUserNameMessage);

        if (errorList.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateEmail)))
            return ServiceResult<AuthResponseDto>.Conflict(DuplicateEmailMessage);

        var firstCode = errorList.FirstOrDefault()?.Code;
        var message = firstCode switch
        {
            nameof(IdentityErrorDescriber.PasswordTooShort) => "Wachtwoord moet minimaal 8 tekens lang zijn.",
            nameof(IdentityErrorDescriber.InvalidUserName) => "Gebruikersnaam mag alleen letters, cijfers, punt, streepje en underscore bevatten.",
            nameof(IdentityErrorDescriber.InvalidEmail) => "Vul een geldig e-mailadres in.",
            _ => "Registratie is mislukt.",
        };

        return ServiceResult<AuthResponseDto>.BadRequest(message);
    }
}
