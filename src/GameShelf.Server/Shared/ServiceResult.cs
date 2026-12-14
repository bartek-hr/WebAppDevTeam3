using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Shared;

// Gedeeld resultaat voor services, zodat controllers fouten in één regel als ApiError teruggeven.
public sealed record ServiceResult(int StatusCode, string? ErrorMessage = null)
{
    public bool IsSuccess => StatusCode is >= 200 and < 300;

    public static ServiceResult Ok() => new(StatusCodes.Status200OK);
    public static ServiceResult NoContent() => new(StatusCodes.Status204NoContent);
    public static ServiceResult BadRequest(string message) => new(StatusCodes.Status400BadRequest, message);
    public static ServiceResult Unauthorized(string? message = null) => new(StatusCodes.Status401Unauthorized, message ?? ApiError.ForStatus(401).Message);
    public static ServiceResult Forbidden(string? message = null) => new(StatusCodes.Status403Forbidden, message ?? ApiError.ForStatus(403).Message);
    public static ServiceResult NotFound(string message) => new(StatusCodes.Status404NotFound, message);
    public static ServiceResult Conflict(string message) => new(StatusCodes.Status409Conflict, message);

    public IActionResult ToActionResult() =>
        IsSuccess
            ? new StatusCodeResult(StatusCode)
            : new ObjectResult(new ApiError(ErrorMessage ?? ApiError.ForStatus(StatusCode).Message)) { StatusCode = StatusCode };
}

public sealed record ServiceResult<T>(int StatusCode, T? Value = default, string? ErrorMessage = null, string? Location = null)
{
    public bool IsSuccess => StatusCode is >= 200 and < 300;

    public static ServiceResult<T> Ok(T value) => new(StatusCodes.Status200OK, value);
    public static ServiceResult<T> Created(T value, string? location = null) => new(StatusCodes.Status201Created, value, Location: location);
    public static ServiceResult<T> BadRequest(string message) => new(StatusCodes.Status400BadRequest, ErrorMessage: message);
    public static ServiceResult<T> Unauthorized(string? message = null) => new(StatusCodes.Status401Unauthorized, ErrorMessage: message ?? ApiError.ForStatus(401).Message);
    public static ServiceResult<T> Forbidden(string? message = null) => new(StatusCodes.Status403Forbidden, ErrorMessage: message ?? ApiError.ForStatus(403).Message);
    public static ServiceResult<T> NotFound(string message) => new(StatusCodes.Status404NotFound, ErrorMessage: message);
    public static ServiceResult<T> Conflict(string message) => new(StatusCodes.Status409Conflict, ErrorMessage: message);

    public IActionResult ToActionResult()
    {
        if (!IsSuccess)
            return new ObjectResult(new ApiError(ErrorMessage ?? ApiError.ForStatus(StatusCode).Message)) { StatusCode = StatusCode };

        if (StatusCode == StatusCodes.Status201Created && !string.IsNullOrWhiteSpace(Location))
            return new CreatedResult(Location, Value);

        return new ObjectResult(Value) { StatusCode = StatusCode };
    }
}
