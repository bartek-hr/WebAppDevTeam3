using GameShelf.Server.Dtos;

namespace GameShelf.Server.Services;

public enum ShelfErrorKind
{
    NotFound,
    BadRequest,
    Conflict,
}

public record ShelfResult<T>(T? Value, ShelfErrorKind? ErrorKind = null, string? ErrorMessage = null)
{
    public bool IsSuccess => ErrorKind is null;

    public static ShelfResult<T> Ok(T value) => new(value);
    public static ShelfResult<T> Fail(ShelfErrorKind kind, string message) => new(default, kind, message);
}

public record ShelfResult(ShelfErrorKind? ErrorKind = null, string? ErrorMessage = null)
{
    public bool IsSuccess => ErrorKind is null;

    public static ShelfResult Ok() => new();
    public static ShelfResult Fail(ShelfErrorKind kind, string message) => new(kind, message);
}

public interface IShelfService
{
    Task<List<ShelfDto>> GetOwnShelvesAsync(string callerId, CancellationToken cancellationToken = default);
    Task<ShelfResult<List<ShelfDto>>> GetMemberShelvesAsync(string memberId, string callerId, CancellationToken cancellationToken = default);
    Task<ShelfDetailDto?> GetByIdAsync(int shelfId, string callerId, CancellationToken cancellationToken = default);
    Task<ShelfDto> CreateAsync(string callerId, SaveShelfRequest request, CancellationToken cancellationToken = default);
    Task<ShelfDto?> UpdateAsync(int shelfId, string callerId, SaveShelfRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(int shelfId, string callerId, CancellationToken cancellationToken = default);
    Task<ShelfResult<ShelfDto>> AddRecordAsync(int shelfId, int recordId, string callerId, CancellationToken cancellationToken = default);
    Task<ShelfResult> RemoveRecordAsync(int shelfId, int recordId, string callerId, CancellationToken cancellationToken = default);
}
