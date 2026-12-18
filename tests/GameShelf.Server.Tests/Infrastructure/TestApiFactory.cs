using System.Security.Claims;
using System.Text.Encodings.Web;
using GameShelf.Server.Data;
using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GameShelf.Server.Tests.Infrastructure;

// Logs in as the member whose id is in the X-Test-UserId header; no header means not logged in
internal sealed class HeaderTestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "HeaderTest";
    public const string UserIdHeader = "X-Test-UserId";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(UserIdHeader, out var values) ||
            string.IsNullOrWhiteSpace(values.ToString()))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, values.ToString())], SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

// Settable clock, so tests control which day it is at the club
internal sealed class FakeTimeProvider : TimeProvider
{
    // Midday UTC, so the Dutch date is the same day
    public static readonly DateTimeOffset DefaultUtcNow = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
    public static readonly DateOnly DefaultToday = new(2026, 6, 15);

    public DateTimeOffset UtcNow { get; set; } = DefaultUtcNow;

    public override DateTimeOffset GetUtcNow() => UtcNow;

    // The date the services use: the Dutch date of UtcNow
    public DateOnly Today => this.ClubToday();
}

// The API with its own in-memory database, the fake clock and header login
internal sealed class TestApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"GameShelfApiTests-{Guid.NewGuid():N}";

    public FakeTimeProvider Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<GameShelfDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<IDbContextOptionsConfiguration<GameShelfDbContext>>();
            services.AddDbContext<GameShelfDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);

            services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = HeaderTestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme = HeaderTestAuthHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, HeaderTestAuthHandler>(HeaderTestAuthHandler.SchemeName, _ => { });
        });
    }

    public async Task SeedAsync(Func<GameShelfDbContext, Task> seed)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
        await seed(db);
        await db.SaveChangesAsync();
    }

    public async Task<T> QueryAsync<T>(Func<GameShelfDbContext, Task<T>> query)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
        return await query(db);
    }

    public HttpClient CreateAuthenticatedClient(string userId)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(HeaderTestAuthHandler.UserIdHeader, userId);
        return client;
    }
}
