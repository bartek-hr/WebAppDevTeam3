using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using GameShelf.Server.Data;
using GameShelf.Server.Models;
using GameShelf.Server.Repositories;
using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace GameShelf.Server.Features.Auth;

public static class AuthRoles
{
    public const string Committee = "Committee";
}

public static class AuthPolicies
{
    public const string CommitteeOnly = "CommitteeOnly";
}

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

public interface IJwtTokenGenerator
{
    string GenerateToken(Member member, IEnumerable<string> roles);
}

public sealed class JwtTokenGenerator(IOptions<JwtOptions> options) : IJwtTokenGenerator
{
    private readonly JwtOptions _options = options.Value;
    private readonly SymmetricSecurityKey _signingKey = new(Encoding.UTF8.GetBytes(options.Value.Key));

    public string GenerateToken(Member member, IEnumerable<string> roles)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, member.Id),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(ClaimTypes.Name, member.UserName ?? string.Empty),
            new(ClaimTypes.Email, member.Email ?? string.Empty),
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var now = DateTime.UtcNow;
        var credentials = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now,
            expires: now.AddMinutes(_options.ExpirationMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public sealed class BcryptPasswordHasher : IPasswordHasher<Member>
{
    public string HashPassword(Member user, string password) => BCrypt.Net.BCrypt.HashPassword(password);

    public PasswordVerificationResult VerifyHashedPassword(Member user, string hashedPassword, string providedPassword)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(providedPassword, hashedPassword)
                ? PasswordVerificationResult.Success
                : PasswordVerificationResult.Failed;
        }
        catch (BCrypt.Net.SaltParseException)
        {
            // Not a bcrypt hash, such as one from before the switch to bcrypt
            return PasswordVerificationResult.Failed;
        }
    }
}

public static class AuthRoleSeeder
{
    public static async Task EnsureRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        if (!await roleManager.RoleExistsAsync(AuthRoles.Committee))
        {
            var result = await roleManager.CreateAsync(new IdentityRole(AuthRoles.Committee));
            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(error => error.Description));
                throw new InvalidOperationException($"Rol '{AuthRoles.Committee}' kon niet worden aangemaakt: {errors}");
            }
        }
    }

    public static async Task TryEnsureRolesAsync(IServiceProvider services, ILogger logger)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            if (!await scope.ServiceProvider.GetRequiredService<ISeedRepository>().CanConnectAsync())
            {
                logger.LogWarning("Database is niet bereikbaar bij het opstarten; rollen zijn nog niet aangemaakt.");
                return;
            }

            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            await EnsureRolesAsync(roleManager);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Rollen konden bij het opstarten niet worden gecontroleerd of aangemaakt.");
        }
    }
}

public static class AuthServiceCollectionExtensions
{
    public static IServiceCollection AddGameShelfAuth(this IServiceCollection services, IConfiguration configuration)
    {
        // Identity zonder cookie-redirects, zodat ongeauthenticeerde API-calls altijd 401 JSON teruggeven
        services
            .AddIdentityCore<Member>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789._-";
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<GameShelfDbContext>()
            .AddSignInManager();
        // After AddIdentityCore, so that it replaces the default hasher (PBKDF2)
        services.AddScoped<IPasswordHasher<Member>, BcryptPasswordHasher>();

        // JWT-configuratie eenmalig binden en valideren zodat tekenen en verifiëren altijd exact dezelfde instellingen gebruiken
        var jwtOptions = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        jwtOptions.Validate();
        services.AddSingleton(Options.Create(jwtOptions));

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key));
        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKey,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                    NameClaimType = ClaimTypes.Name,
                    RoleClaimType = ClaimTypes.Role,
                };
                // Synchroniseer bestaan en Identity-rollen uit de database zodat /me en CommitteeOnly nooit uiteenlopen
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var memberId = context.Principal?.GetMemberId();
                        if (string.IsNullOrWhiteSpace(memberId))
                        {
                            context.Fail("Ongeldige token-claims.");
                            return;
                        }

                        var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<Member>>();
                        var member = await userManager.FindByIdAsync(memberId);
                        if (member is null)
                        {
                            context.Fail("Lid bestaat niet meer.");
                            return;
                        }

                        if (context.Principal?.Identity is ClaimsIdentity identity)
                        {
                            foreach (var existingRole in identity.FindAll(ClaimTypes.Role).ToList())
                                identity.RemoveClaim(existingRole);

                            var roles = await userManager.GetRolesAsync(member);
                            foreach (var role in roles)
                                identity.AddClaim(new Claim(ClaimTypes.Role, role));
                        }
                    },
                };
            });

        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AuthPolicies.CommitteeOnly, policy => policy.RequireRole(AuthRoles.Committee));

        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IAuthService, AuthService>();

        return services;
    }
}
