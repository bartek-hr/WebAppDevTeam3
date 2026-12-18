using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Shared;

// Turns an exception nobody caught into the status and ApiError the client gets
public static class UnhandledErrors
{
    public const string ConcurrentChangeMessage = "Er is tegelijk iets anders gewijzigd. Vernieuw de pagina en probeer het opnieuw.";

    // SQL Server error numbers for a duplicate key in a unique index or constraint
    private const int DuplicateKeyInIndex = 2601;
    private const int DuplicateKeyInConstraint = 2627;

    public static (int StatusCode, ApiError Error) ToResponse(Exception? exception) =>
        IsConcurrentChange(exception)
            ? (StatusCodes.Status409Conflict, new ApiError(ConcurrentChangeMessage))
            : (StatusCodes.Status500InternalServerError, ApiError.ForStatus(StatusCodes.Status500InternalServerError));

    // Two requests changed the same row (RowVersion) or both passed a check guarded by a unique index
    private static bool IsConcurrentChange(Exception? exception) => exception switch
    {
        DbUpdateConcurrencyException => true,
        DbUpdateException { InnerException: SqlException { Number: DuplicateKeyInIndex or DuplicateKeyInConstraint } } => true,
        _ => false,
    };
}
