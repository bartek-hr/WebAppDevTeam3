namespace GameShelf.Server.Shared;

// Every API error has this shape: { "message": "..." }. The frontend shows message to the member.
// In a controller use e.g. NotFound(new ApiError("Deze game bestaat niet."))
public record ApiError(string Message)
{
    // Default text for responses without their own message (e.g. 401 from authentication)
    public static ApiError ForStatus(int statusCode) => new(statusCode switch
    {
        400 => "Ongeldig verzoek.",
        401 => "Log in om verder te gaan.",
        403 => "Je hebt hier geen toegang toe.",
        404 => "Niet gevonden.",
        409 => "Dit botst met de huidige gegevens.",
        >= 500 => "Er ging iets mis op de server.",
        _ => "Het verzoek kon niet worden uitgevoerd.",
    });
}
