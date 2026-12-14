using GameShelf.Server.Auth;
using GameShelf.Server.Dtos;
using GameShelf.Server.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Services;

public sealed class AuthService(
    UserManager<Member> userManager,
    SignInManager<Member> signInManager,
    IJwtTokenGenerator tokenGenerator) : IAuthService
{
    private const string InvalidCredentialsMessage = "Gebruikersnaam/e-mailadres of wachtwoord klopt niet.";
    private const string DuplicateUserNameMessage = "Deze gebruikersnaam is al in gebruik.";
    private const string DuplicateEmailMessage = "Dit e-mailadres is al in gebruik.";

    public async Task<AuthServiceResult<AuthResponseDto>> RegisterAsync(RegisterRequest request)
    {
        var userName = request.UserName!.Trim();
        var email = request.Email!.Trim();
        var password = request.Password!;

        if (await userManager.FindByNameAsync(userName) is not null)
            return AuthServiceResult<AuthResponseDto>.Fail(StatusCodes.Status409Conflict, DuplicateUserNameMessage);

        if (await userManager.FindByEmailAsync(email) is not null)
            return AuthServiceResult<AuthResponseDto>.Fail(StatusCodes.Status409Conflict, DuplicateEmailMessage);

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
            return AuthServiceResult<AuthResponseDto>.Fail(StatusCodes.Status409Conflict, conflictMessage);
        }

        if (!createResult.Succeeded)
            return MapCreateFailure(createResult.Errors);

        var roles = await userManager.GetRolesAsync(member);
        var isCommittee = roles.Contains(AuthRoles.Committee, StringComparer.OrdinalIgnoreCase);
        var token = tokenGenerator.GenerateToken(member, roles);

        return AuthServiceResult<AuthResponseDto>.Created(new AuthResponseDto(token, ToMemberDto(member, isCommittee)));
    }

    public async Task<AuthServiceResult<AuthResponseDto>> LoginAsync(LoginRequest request)
    {
        var identifier = request.UserNameOrEmail!.Trim();
        var member = await userManager.FindByNameAsync(identifier)
            ?? await userManager.FindByEmailAsync(identifier);

        if (member is null)
            return AuthServiceResult<AuthResponseDto>.Fail(StatusCodes.Status401Unauthorized, InvalidCredentialsMessage);

        var signInResult = await signInManager.CheckPasswordSignInAsync(member, request.Password!, lockoutOnFailure: true);
        if (!signInResult.Succeeded)
            return AuthServiceResult<AuthResponseDto>.Fail(StatusCodes.Status401Unauthorized, InvalidCredentialsMessage);

        var roles = await userManager.GetRolesAsync(member);
        var isCommittee = roles.Contains(AuthRoles.Committee, StringComparer.OrdinalIgnoreCase);
        var token = tokenGenerator.GenerateToken(member, roles);

        return AuthServiceResult<AuthResponseDto>.Ok(new AuthResponseDto(token, ToMemberDto(member, isCommittee)));
    }

    public async Task<AuthServiceResult<MemberDto>> GetCurrentMemberAsync(string? memberId)
    {
        if (string.IsNullOrWhiteSpace(memberId))
            return AuthServiceResult<MemberDto>.Fail(StatusCodes.Status401Unauthorized, ApiError.ForStatus(401).Message);

        var member = await userManager.FindByIdAsync(memberId);
        if (member is null)
            return AuthServiceResult<MemberDto>.Fail(StatusCodes.Status401Unauthorized, ApiError.ForStatus(401).Message);

        var isCommittee = await userManager.IsInRoleAsync(member, AuthRoles.Committee);
        return AuthServiceResult<MemberDto>.Ok(ToMemberDto(member, isCommittee));
    }

    private static MemberDto ToMemberDto(Member member, bool isCommittee) =>
        new(member.Id, member.UserName ?? string.Empty, member.Email ?? string.Empty, isCommittee);

    private static AuthServiceResult<AuthResponseDto> MapCreateFailure(IEnumerable<IdentityError> errors)
    {
        var errorList = errors.ToList();

        if (errorList.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateUserName)))
            return AuthServiceResult<AuthResponseDto>.Fail(StatusCodes.Status409Conflict, DuplicateUserNameMessage);

        if (errorList.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateEmail)))
            return AuthServiceResult<AuthResponseDto>.Fail(StatusCodes.Status409Conflict, DuplicateEmailMessage);

        var firstCode = errorList.FirstOrDefault()?.Code;
        var message = firstCode switch
        {
            nameof(IdentityErrorDescriber.PasswordTooShort) => "Wachtwoord moet minimaal 8 tekens lang zijn.",
            nameof(IdentityErrorDescriber.InvalidUserName) => "Gebruikersnaam mag alleen letters, cijfers, punt, streepje en underscore bevatten.",
            nameof(IdentityErrorDescriber.InvalidEmail) => "Vul een geldig e-mailadres in.",
            _ => "Registratie is mislukt.",
        };

        return AuthServiceResult<AuthResponseDto>.Fail(StatusCodes.Status400BadRequest, message);
    }
}
