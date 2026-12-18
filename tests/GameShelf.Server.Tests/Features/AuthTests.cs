using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using GameShelf.Server.Data;
using GameShelf.Server.Features.Auth;
using GameShelf.Server.Models;
using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace GameShelf.Server.Tests.Features;

// Alleen voor deze tests: endpoints om standaard-authorisatie en bestuursbeleid te controleren
[ApiController]
[Route("api/test-auth")]
public class TestAuthController : ControllerBase
{
    public sealed record ClaimsSummary(string? Id, string? Name, string? Email, bool IsCommittee);

    [HttpGet("protected")]
    public IActionResult Protected() => Ok(new ClaimsSummary(
        User.FindFirstValue(ClaimTypes.NameIdentifier),
        User.FindFirstValue(ClaimTypes.Name),
        User.FindFirstValue(ClaimTypes.Email),
        User.IsInRole(AuthRoles.Committee)));

    [HttpGet("committee")]
    [Authorize(Policy = AuthPolicies.CommitteeOnly)]
    public IActionResult CommitteeOnly() => Ok(new { committee = true });
}

public sealed class AuthTestFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"GameShelfAuthTests-{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<GameShelfDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<IDbContextOptionsConfiguration<GameShelfDbContext>>();

            services.AddDbContext<GameShelfDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            services.AddControllers().AddApplicationPart(typeof(TestAuthController).Assembly);
        });
    }
}

public class AuthTests
{
    private static HttpClient CreateClient(AuthTestFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static HttpRequestMessage AuthorizedRequest(HttpMethod method, string url, string token)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private static async Task<AuthResponseDto> RegisterUserAsync(
        HttpClient client,
        string userName = "speler.een",
        string email = "speler.een@example.com",
        string password = "wachtwoord123")
    {
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            userName,
            email,
            password,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(body);
        return body;
    }

    [Fact]
    public async Task Startup_creates_committee_role()
    {
        using var factory = new AuthTestFactory();
        _ = CreateClient(factory);

        await using var scope = factory.Services.CreateAsyncScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        Assert.True(await roleManager.RoleExistsAsync(AuthRoles.Committee));
    }

    [Fact]
    public void Startup_fails_fast_when_jwt_key_is_too_short()
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting("Jwt:Key", "te-korte-key"));

        var ex = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("Jwt:Key", ex.Message);
    }

    [Fact]
    public async Task Register_succeeds_hashes_password_and_returns_jwt_and_member()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        const string password = "geheimwachtwoord";
        var auth = await RegisterUserAsync(client, "alice_01", "alice@example.com", password);

        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
        Assert.False(string.IsNullOrWhiteSpace(auth.Member.Id));
        Assert.Equal("alice_01", auth.Member.UserName);
        Assert.Equal("alice@example.com", auth.Member.Email);
        Assert.False(auth.Member.IsCommittee);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(auth.Token);
        Assert.Equal(auth.Member.Id, jwt.Subject);
        Assert.Contains(jwt.Claims, claim => claim.Type == ClaimTypes.Name && claim.Value == "alice_01");
        Assert.Contains(jwt.Claims, claim => claim.Type == ClaimTypes.Email && claim.Value == "alice@example.com");
        Assert.DoesNotContain(jwt.Claims, claim => claim.Type == ClaimTypes.Role && claim.Value == AuthRoles.Committee);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
        var stored = await db.Users.SingleAsync(u => u.Id == auth.Member.Id);
        Assert.StartsWith("$2a$", stored.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify(password, stored.PasswordHash));
    }

    [Fact]
    public void Hash_from_before_bcrypt_is_rejected_without_an_error()
    {
        var member = new Member();
        var oldHash = new PasswordHasher<Member>().HashPassword(member, "wachtwoord123");

        var result = new BcryptPasswordHasher().VerifyHashedPassword(member, oldHash, "wachtwoord123");

        Assert.Equal(PasswordVerificationResult.Failed, result);
    }

    [Fact]
    public async Task Register_rejects_duplicate_username_with_409_api_error()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        await RegisterUserAsync(client, "jan.jansen", "jan@example.com");

        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            userName = "JAN.JANSEN",
            email = "ander@example.com",
            password = "wachtwoord123",
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("Deze gebruikersnaam is al in gebruik.", error?.Message);
    }

    [Fact]
    public async Task Register_rejects_duplicate_email_with_409_api_error()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        await RegisterUserAsync(client, "jan.jansen", "jan@example.com");

        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            userName = "piet.peters",
            email = "JAN@EXAMPLE.COM",
            password = "wachtwoord123",
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("Dit e-mailadres is al in gebruik.", error?.Message);
    }

    [Theory]
    [InlineData("ab", "geldig@example.com", "wachtwoord123")]
    [InlineData("naam met spatie", "geldig@example.com", "wachtwoord123")]
    [InlineData("geldige_naam", "geen-email", "wachtwoord123")]
    [InlineData("geldige_naam", "geldig@example.com", "kort")]
    [InlineData("", "geldig@example.com", "wachtwoord123")]
    public async Task Register_rejects_invalid_payload_with_400_api_error(
        string userName,
        string email,
        string password)
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            userName,
            email,
            password,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.False(string.IsNullOrWhiteSpace(error?.Message));
    }

    [Theory]
    [InlineData("a", 72, HttpStatusCode.Created)]
    [InlineData("a", 73, HttpStatusCode.BadRequest)]
    [InlineData("é", 36, HttpStatusCode.Created)]
    [InlineData("é", 37, HttpStatusCode.BadRequest)]
    public async Task Register_accepts_passwords_up_to_72_bytes(string letter, int count, HttpStatusCode expected)
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            userName = "alice_01",
            email = "alice@example.com",
            password = string.Concat(Enumerable.Repeat(letter, count)),
        });

        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.BadRequest)
            Assert.StartsWith("Wachtwoord is te lang", (await response.Content.ReadFromJsonAsync<ApiError>())?.Message);
    }

    [Fact]
    public async Task Login_succeeds_with_username_and_with_email_case_insensitive()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        var registered = await RegisterUserAsync(client, "Speler.Een", "Speler.Een@Example.com", "wachtwoord123");

        var byUserNameResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            userNameOrEmail = "  speler.een  ",
            password = "wachtwoord123",
        });

        Assert.Equal(HttpStatusCode.OK, byUserNameResponse.StatusCode);
        var byUserName = await byUserNameResponse.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(byUserName);
        Assert.False(string.IsNullOrWhiteSpace(byUserName.Token));
        Assert.Equal(registered.Member, byUserName.Member);

        var byEmailResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            userNameOrEmail = "  SPELER.EEN@EXAMPLE.COM  ",
            password = "wachtwoord123",
        });

        Assert.Equal(HttpStatusCode.OK, byEmailResponse.StatusCode);
        var byEmail = await byEmailResponse.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(byEmail);
        Assert.False(string.IsNullOrWhiteSpace(byEmail.Token));
        Assert.Equal(registered.Member, byEmail.Member);
    }

    [Fact]
    public async Task Login_rejects_wrong_password_and_unknown_user_with_401_api_error()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        await RegisterUserAsync(client, "alice", "alice@example.com", "wachtwoord123");

        var wrongPassword = await client.PostAsJsonAsync("/api/auth/login", new
        {
            userNameOrEmail = "alice",
            password = "verkeerd-wachtwoord",
        });

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        var wrongPasswordError = await wrongPassword.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("Gebruikersnaam/e-mailadres of wachtwoord klopt niet.", wrongPasswordError?.Message);

        var unknownUser = await client.PostAsJsonAsync("/api/auth/login", new
        {
            userNameOrEmail = "onbekend@example.com",
            password = "wachtwoord123",
        });

        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);
        var unknownUserError = await unknownUser.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("Gebruikersnaam/e-mailadres of wachtwoord klopt niet.", unknownUserError?.Message);
    }

    [Fact]
    public async Task Me_without_token_returns_401_api_error()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("Log in om verder te gaan.", error?.Message);
    }

    [Fact]
    public async Task Me_with_valid_jwt_returns_200_and_member()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        var registered = await RegisterUserAsync(client, "bob-123", "bob@example.com", "wachtwoord123");

        using var request = AuthorizedRequest(HttpMethod.Get, "/api/auth/me", registered.Token);
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var member = await response.Content.ReadFromJsonAsync<MemberDto>();
        Assert.Equal(registered.Member, member);
    }

    [Fact]
    public async Task Me_returns_401_when_member_no_longer_exists()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        var registered = await RegisterUserAsync(client, "verwijderd", "verwijderd@example.com", "wachtwoord123");

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Member>>();
            var user = await userManager.FindByIdAsync(registered.Member.Id);
            Assert.NotNull(user);
            var deleteResult = await userManager.DeleteAsync(user);
            Assert.True(deleteResult.Succeeded);
        }

        using var request = AuthorizedRequest(HttpMethod.Get, "/api/auth/me", registered.Token);
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("Log in om verder te gaan.", error?.Message);
    }

    [Fact]
    public async Task Protected_endpoint_requires_authentication_by_default()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        var unauthenticated = await client.GetAsync("/api/test-auth/protected");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        var error = await unauthenticated.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("Log in om verder te gaan.", error?.Message);

        var registered = await RegisterUserAsync(client, "toegang", "toegang@example.com", "wachtwoord123");
        using var authenticatedRequest = AuthorizedRequest(HttpMethod.Get, "/api/test-auth/protected", registered.Token);
        var authenticated = await client.SendAsync(authenticatedRequest);
        Assert.Equal(HttpStatusCode.OK, authenticated.StatusCode);

        var claims = await authenticated.Content.ReadFromJsonAsync<TestAuthController.ClaimsSummary>();
        Assert.NotNull(claims);
        Assert.Equal(registered.Member.Id, claims.Id);
        Assert.Equal("toegang", claims.Name);
        Assert.Equal("toegang@example.com", claims.Email);
        Assert.False(claims.IsCommittee);
    }

    [Fact]
    public async Task Committee_policy_rejects_normal_member_with_403_and_allows_committee_member()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        var registered = await RegisterUserAsync(client, "bestuurder", "bestuur@example.com", "wachtwoord123");

        using (var forbiddenRequest = AuthorizedRequest(HttpMethod.Get, "/api/test-auth/committee", registered.Token))
        {
            var forbidden = await client.SendAsync(forbiddenRequest);
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            var error = await forbidden.Content.ReadFromJsonAsync<ApiError>();
            Assert.Equal("Je hebt hier geen toegang toe.", error?.Message);
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            await AuthRoleSeeder.EnsureRolesAsync(roleManager);

            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Member>>();
            var member = await userManager.FindByIdAsync(registered.Member.Id);
            Assert.NotNull(member);
            var addRoleResult = await userManager.AddToRoleAsync(member, AuthRoles.Committee);
            Assert.True(addRoleResult.Succeeded);
        }

        // /api/auth/me berekent isCommittee op basis van de Identity-rol
        using (var meRequest = AuthorizedRequest(HttpMethod.Get, "/api/auth/me", registered.Token))
        {
            var meResponse = await client.SendAsync(meRequest);
            Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
            var me = await meResponse.Content.ReadFromJsonAsync<MemberDto>();
            Assert.NotNull(me);
            Assert.True(me.IsCommittee);
        }

        // Opnieuw inloggen geeft een JWT met de Committee-rol en isCommittee: true
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            userNameOrEmail = "bestuurder",
            password = "wachtwoord123",
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var login = await loginResponse.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(login);
        Assert.True(login.Member.IsCommittee);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(login.Token);
        Assert.Contains(jwt.Claims, claim => claim.Type == ClaimTypes.Role && claim.Value == AuthRoles.Committee);

        using var committeeRequest = AuthorizedRequest(HttpMethod.Get, "/api/test-auth/committee", login.Token);
        var allowed = await client.SendAsync(committeeRequest);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);

        // Ook met de bestaande token geldt promotie direct en na degradatie wordt 403 direct afgedwongen
        using (var oldTokenAllowedReq = AuthorizedRequest(HttpMethod.Get, "/api/test-auth/committee", registered.Token))
        {
            var oldTokenAllowed = await client.SendAsync(oldTokenAllowedReq);
            Assert.Equal(HttpStatusCode.OK, oldTokenAllowed.StatusCode);
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Member>>();
            var member = await userManager.FindByIdAsync(registered.Member.Id);
            Assert.NotNull(member);
            var removeResult = await userManager.RemoveFromRoleAsync(member, AuthRoles.Committee);
            Assert.True(removeResult.Succeeded);
        }

        using var demotedRequest = AuthorizedRequest(HttpMethod.Get, "/api/test-auth/committee", login.Token);
        var demoted = await client.SendAsync(demotedRequest);
        Assert.Equal(HttpStatusCode.Forbidden, demoted.StatusCode);
    }

    [Fact]
    public async Task Me_with_invalid_token_returns_401_api_error()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        using var request = AuthorizedRequest(HttpMethod.Get, "/api/auth/me", "geen.geldig.jwt");
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("Log in om verder te gaan.", error?.Message);
    }

    [Fact]
    public async Task Jwt_rejects_wrong_key_expired_and_unsigned_tokens_with_401()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        var registered = await RegisterUserAsync(client, "jwtcheck", "jwtcheck@example.com", "wachtwoord123");
        var jwtOptions = factory.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
        var claims = new[] { new Claim(JwtRegisteredClaimNames.Sub, registered.Member.Id) };
        var handler = new JwtSecurityTokenHandler();

        // Verkeerde sleutel
        var wrongKeyCreds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes("een-compleet-andere-geheime-sleutel-van-32-plus-bytes!")),
            SecurityAlgorithms.HmacSha256);
        var wrongKeyToken = handler.WriteToken(new JwtSecurityToken(
            issuer: jwtOptions.Issuer,
            audience: jwtOptions.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow.AddMinutes(-5),
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: wrongKeyCreds));

        using (var req = AuthorizedRequest(HttpMethod.Get, "/api/auth/me", wrongKeyToken))
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(req)).StatusCode);

        // Verlopen token (voorbij 1 min clock skew)
        var validCreds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
            SecurityAlgorithms.HmacSha256);
        var expiredToken = handler.WriteToken(new JwtSecurityToken(
            issuer: jwtOptions.Issuer,
            audience: jwtOptions.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow.AddMinutes(-15),
            expires: DateTime.UtcNow.AddMinutes(-5),
            signingCredentials: validCreds));

        using (var req = AuthorizedRequest(HttpMethod.Get, "/api/auth/me", expiredToken))
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(req)).StatusCode);

        // Ongetekend token (alg: none)
        var unsignedToken = handler.WriteToken(new JwtSecurityToken(
            issuer: jwtOptions.Issuer,
            audience: jwtOptions.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddMinutes(10)));

        using (var req = AuthorizedRequest(HttpMethod.Get, "/api/auth/me", unsignedToken))
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task Register_rejects_email_over_256_chars_and_login_rejects_empty_fields_with_400()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateClient(factory);

        var longEmail = $"{new string('a', 250)}@example.com";
        var regResponse = await client.PostAsJsonAsync("/api/auth/register", new
        {
            userName = "lange_mail",
            email = longEmail,
            password = "wachtwoord123",
        });
        Assert.Equal(HttpStatusCode.BadRequest, regResponse.StatusCode);

        var emptyLogin = await client.PostAsJsonAsync("/api/auth/login", new
        {
            userNameOrEmail = "   ",
            password = "wachtwoord123",
        });
        Assert.Equal(HttpStatusCode.BadRequest, emptyLogin.StatusCode);
    }
}
