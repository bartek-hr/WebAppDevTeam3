namespace GameShelf.Server.Shared;

// Elke fout van de API heeft deze vorm: { "message": "..." }. De frontend toont message aan het lid.
// Gebruik in een controller bijv. NotFound(new ApiError("Deze game bestaat niet."))
public record ApiError(string Message)
{
    // Standaardtekst voor antwoorden zonder eigen melding (bijv. 401 van de authenticatie)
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
