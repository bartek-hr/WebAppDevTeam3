using System.Text;

namespace GameShelf.Server.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int MinimumKeyBytes = 32;

    public string Key { get; init; } = string.Empty;
    public string Issuer { get; init; } = "GameShelf";
    public string Audience { get; init; } = "GameShelf";
    public int ExpirationMinutes { get; init; } = 60;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Key) || Encoding.UTF8.GetByteCount(Key) < MinimumKeyBytes)
        {
            throw new InvalidOperationException(
                $"Configuratie '{SectionName}:Key' ontbreekt of is korter dan {MinimumKeyBytes} bytes. Stel een veilige signing key in via configuratie of user secrets.");
        }

        if (string.IsNullOrWhiteSpace(Issuer) || string.IsNullOrWhiteSpace(Audience))
        {
            throw new InvalidOperationException(
                $"Configuratie '{SectionName}:Issuer' en '{SectionName}:Audience' zijn verplicht.");
        }

        if (ExpirationMinutes <= 0)
        {
            throw new InvalidOperationException(
                $"Configuratie '{SectionName}:ExpirationMinutes' moet groter zijn dan 0.");
        }
    }
}
