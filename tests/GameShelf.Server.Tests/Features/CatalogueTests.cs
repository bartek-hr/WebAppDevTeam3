using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GameShelf.Server.Data;
using GameShelf.Server.Features.Auth;
using GameShelf.Server.Features.Catalogue;
using GameShelf.Server.Features.Collection;
using GameShelf.Server.Models;
using GameShelf.Server.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace GameShelf.Server.Tests.Features;

public sealed class CatalogueTests : IDisposable
{
    private readonly AuthTestFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private static CreateGameRequest NewRequest(
        string title = "Catan", string publisher = "999 Games", int releaseYear = 1995,
        string category = "Strategie", int minPlayers = 3, int maxPlayers = 4) =>
        new(title, publisher, releaseYear, category, minPlayers, maxPlayers, 75);

    // Een echt geregistreerd lid met een geldig token, zoals de frontend inlogt
    private async Task<HttpClient> CreateMemberClientAsync()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            userName = "speler",
            email = "speler@gameshelf.test",
            password = "wachtwoord123",
        });
        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }

    private async Task SeedAsync(params Game[] games)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
        db.Games.AddRange(games);
        await db.SaveChangesAsync();
    }

    private static Game NewGame(string title, string publisher, int releaseYear, string category = "Strategie",
        int minPlayers = 2, int maxPlayers = 4) => new()
    {
        Title = title,
        Publisher = publisher,
        ReleaseYear = releaseYear,
        Category = category,
        MinPlayers = minPlayers,
        MaxPlayers = maxPlayers,
        PlayingTimeMinutes = 60,
    };

    [Fact]
    public async Task Catalogue_requires_login()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/games");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_returns_all_games_sorted_by_title()
    {
        await SeedAsync(NewGame("Wingspan", "Stonemaier Games", 2019), NewGame("Azul", "Next Move Games", 2017));
        using var client = await CreateMemberClientAsync();

        var games = await client.GetFromJsonAsync<List<GameDto>>("/api/games");

        Assert.Equal(["Azul", "Wingspan"], games!.Select(game => game.Title));
    }

    [Fact]
    public async Task Get_by_id_returns_the_game_or_404_with_message()
    {
        await SeedAsync(NewGame("Azul", "Next Move Games", 2017));
        using var client = await CreateMemberClientAsync();
        var id = (await client.GetFromJsonAsync<List<GameDto>>("/api/games"))!.Single().Id;

        var game = await client.GetFromJsonAsync<GameDto>($"/api/games/{id}");
        var missing = await client.GetAsync("/api/games/9999");

        Assert.Equal("Azul", game!.Title);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var error = await missing.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("Deze game staat niet in de catalogus.", error!.Message);
    }

    [Fact]
    public async Task Post_creates_a_game_and_returns_it_with_its_location()
    {
        using var client = await CreateMemberClientAsync();

        var response = await client.PostAsJsonAsync("/api/games", NewRequest());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<GameDto>();
        Assert.Equal("Catan", created!.Title);
        Assert.Equal($"/api/games/{created.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal("Catan", (await client.GetFromJsonAsync<GameDto>($"/api/games/{created.Id}"))!.Title);
    }
}
