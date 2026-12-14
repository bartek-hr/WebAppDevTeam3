namespace GameShelf.Server.Features.Collection;

public sealed record CollectionError(int StatusCode, string Message)
{
    public ApiError ToApiError() => new(Message);
}

public sealed record CollectionResult(CollectionError? Error)
{
    public bool IsSuccess => Error is null;

    public static CollectionResult Success() => new((CollectionError?)null);

    public static CollectionResult NotFound(string message) =>
        new(new CollectionError(StatusCodes.Status404NotFound, message));
}

public sealed record CollectionResult<T>(T? Value, CollectionError? Error)
{
    public bool IsSuccess => Error is null;

    public static CollectionResult<T> Success(T value) => new(value, null);

    public static CollectionResult<T> BadRequest(string message) =>
        new(default, new CollectionError(StatusCodes.Status400BadRequest, message));

    public static CollectionResult<T> NotFound(string message) =>
        new(default, new CollectionError(StatusCodes.Status404NotFound, message));

    public static CollectionResult<T> Conflict(string message) =>
        new(default, new CollectionError(StatusCodes.Status409Conflict, message));
}
