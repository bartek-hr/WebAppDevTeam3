using GameShelf.Server.Dtos;

namespace GameShelf.Server.Services;

public sealed record AuthServiceResult<T>(int StatusCode, T? Value = default, string? ErrorMessage = null)
{
    public bool Succeeded => StatusCode is >= 200 and < 300;

    public static AuthServiceResult<T> Ok(T value) =>
        new(StatusCodes.Status200OK, Value: value);

    public static AuthServiceResult<T> Created(T value) =>
        new(StatusCodes.Status201Created, Value: value);

    public static AuthServiceResult<T> Fail(int statusCode, string message) =>
        new(statusCode, ErrorMessage: message);
}

public interface IAuthService
{
    Task<AuthServiceResult<AuthResponseDto>> RegisterAsync(RegisterRequest request);
    Task<AuthServiceResult<AuthResponseDto>> LoginAsync(LoginRequest request);
    Task<AuthServiceResult<MemberDto>> GetCurrentMemberAsync(string? memberId);
}
