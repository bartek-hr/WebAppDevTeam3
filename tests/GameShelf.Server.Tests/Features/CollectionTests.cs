using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using GameShelf.Server.Data;
using GameShelf.Server.Features.Collection;
using GameShelf.Server.Models;
using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GameShelf.Server.Tests.Features;

public sealed class CollectionTests : IDisposable
{
    private const string UserIdHeader = "X-Test-UserId";
    private const string SubHeader = "X-Test-Sub";

    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    private readonly CollectionApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Unauthenticated_requests_are_rejected_with_401()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/collection");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(JsonOptions);
        Assert.Equal("Log in om verder te gaan.", error?.Message);
    }

    [Fact]
    public async Task Get_returns_only_callers_records_with_game_and_string_status()
    {
        await SeedAsync(db =>
        {
            var m1 = NewMember("m1", "sanne");
            var m2 = NewMember("m2", "daan");
            var g1 = NewGame("Catan", "999 Games", 1995, "Strategie", 3, 4, 75, "https://example.test/catan.png");
            var g2 = NewGame("Azul", "Next Move", 2017, "Abstract", 2, 4, 45);
            db.Users.AddRange(m1, m2);
            db.Games.AddRange(g1, g2);
            db.SaveChanges();

            db.CollectionRecords.AddRange(
                new CollectionRecord
                {
                    OwnerId = m1.Id,
                    GameId = g1.Id,
                    Status = RecordStatus.Played,
                    Plays = 5,
                    Rating = 4,
                    Note = "Uitbreiding zit erin",
                },
                new CollectionRecord
                {
                    OwnerId = m2.Id,
                    GameId = g2.Id,
                    Status = RecordStatus.NotPlayed,
                    Plays = 0,
                });
        });

        using var client = CreateClientFor("m1");
        var response = await client.GetAsync("/api/collection");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rawJson = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":\"Played\"", rawJson);

        var records = JsonSerializer.Deserialize<List<CollectionRecordDto>>(rawJson, JsonOptions)!;
        var record = Assert.Single(records);
        Assert.Equal("m1", record.OwnerId);
        Assert.Equal("Catan", record.Game.Title);
        Assert.Equal("https://example.test/catan.png", record.Game.BoxImageUrl);
        Assert.Equal(RecordStatus.Played, record.Status);
        Assert.Equal(5, record.Plays);
        Assert.Equal(4, record.Rating);
        Assert.Equal("Uitbreiding zit erin", record.Note);
    }

    [Fact]
    public async Task Post_adds_game_with_not_played_status_and_zero_plays()
    {
        var gameId = 0;
        await SeedAsync(db =>
        {
            db.Users.Add(NewMember("m1", "sanne"));
            var game = NewGame("Wingspan", "999 Games", 2019, "Strategie", 1, 5, 60);
            db.Games.Add(game);
            db.SaveChanges();
            gameId = game.Id;
        });

        using var client = CreateClientFor("m1");
        var response = await client.PostAsJsonAsync("/api/collection", new { gameId });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var rawJson = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":\"NotPlayed\"", rawJson);
        Assert.DoesNotContain("\"rating\"", rawJson);
        Assert.DoesNotContain("\"note\"", rawJson);
        Assert.DoesNotContain("\"boxImageUrl\"", rawJson);

        var created = JsonSerializer.Deserialize<CollectionRecordDto>(rawJson, JsonOptions)!;
        Assert.True(created.Id > 0);
        Assert.Equal("m1", created.OwnerId);
        Assert.Equal(gameId, created.Game.Id);
        Assert.Equal("Wingspan", created.Game.Title);
        Assert.Equal(RecordStatus.NotPlayed, created.Status);
        Assert.Equal(0, created.Plays);
        Assert.Null(created.Rating);
        Assert.Null(created.Note);
    }

    [Fact]
    public async Task Post_unknown_game_returns_400()
    {
        await SeedAsync(db => db.Users.Add(NewMember("m1", "sanne")));

        using var client = CreateClientFor("m1");
        var response = await client.PostAsJsonAsync("/api/collection", new { gameId = 9999 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Kies een bestaande game.", await ReadErrorMessageAsync(response));
    }

    [Fact]
    public async Task Post_duplicate_game_returns_409_for_same_member_only()
    {
        var gameId = 0;
        await SeedAsync(db =>
        {
            db.Users.AddRange(NewMember("m1", "sanne"), NewMember("m2", "daan"));
            var game = NewGame("Codenames", "White Goblin Games", 2015, "Party", 4, 8, 15);
            db.Games.Add(game);
            db.SaveChanges();
            gameId = game.Id;
        });

        using var m1Client = CreateClientFor("m1");
        var first = await m1Client.PostAsJsonAsync("/api/collection", new { gameId });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var duplicate = await m1Client.PostAsJsonAsync("/api/collection", new { gameId });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("Deze game staat al in je collectie.", await ReadErrorMessageAsync(duplicate));

        using var m2Client = CreateClientFor("m2");
        var otherMember = await m2Client.PostAsJsonAsync("/api/collection", new { gameId });
        Assert.Equal(HttpStatusCode.Created, otherMember.StatusCode);
    }

    [Fact]
    public async Task Cross_user_access_returns_404_for_put_delete_and_shelves()
    {
        var recordId = 0;
        await SeedAsync(db =>
        {
            var m1 = NewMember("m1", "sanne");
            var m2 = NewMember("m2", "daan");
            var game = NewGame("Brass", "Roxley", 2018, "Strategie", 2, 4, 120);
            db.Users.AddRange(m1, m2);
            db.Games.Add(game);
            db.SaveChanges();

            var record = new CollectionRecord
            {
                OwnerId = m1.Id,
                GameId = game.Id,
                Status = RecordStatus.Played,
                Plays = 2,
            };
            db.CollectionRecords.Add(record);
            db.SaveChanges();
            recordId = record.Id;
        });

        using var m2Client = CreateClientFor("m2");

        var putResponse = await m2Client.PutAsJsonAsync(
            $"/api/collection/{recordId}",
            new { status = "Played", plays = 3 });
        Assert.Equal(HttpStatusCode.NotFound, putResponse.StatusCode);

        var deleteResponse = await m2Client.DeleteAsync($"/api/collection/{recordId}");
        Assert.Equal(HttpStatusCode.NotFound, deleteResponse.StatusCode);

        var shelvesResponse = await m2Client.GetAsync($"/api/collection/{recordId}/shelves");
        Assert.Equal(HttpStatusCode.NotFound, shelvesResponse.StatusCode);

        var missingResponse = await m2Client.PutAsJsonAsync(
            "/api/collection/99999",
            new { status = "Played", plays = 1 });
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);
    }

    [Fact]
    public async Task Put_rejects_decreasing_plays()
    {
        var recordId = 0;
        await SeedAsync(db =>
        {
            var m1 = NewMember("m1", "sanne");
            var game = NewGame("Ticket to Ride", "Days of Wonder", 2004, "Familie", 2, 5, 60);
            db.Users.Add(m1);
            db.Games.Add(game);
            db.SaveChanges();

            var record = new CollectionRecord
            {
                OwnerId = m1.Id,
                GameId = game.Id,
                Status = RecordStatus.Played,
                Plays = 3,
            };
            db.CollectionRecords.Add(record);
            db.SaveChanges();
            recordId = record.Id;
        });

        using var client = CreateClientFor("m1");
        var response = await client.PutAsJsonAsync(
            $"/api/collection/{recordId}",
            new { status = "Played", plays = 2 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Het aantal keer gespeeld mag niet omlaag.", await ReadErrorMessageAsync(response));
    }

    [Fact]
    public async Task Put_first_play_automatically_sets_status_to_played()
    {
        var recordId = 0;
        await SeedAsync(db =>
        {
            var m1 = NewMember("m1", "sanne");
            var g1 = NewGame("Gloomhaven", "Cephalofair", 2017, "Campagne", 1, 4, 120);
            var g2 = NewGame("Pandemic Legacy", "Z-Man", 2015, "Campagne", 2, 4, 60);
            var g3 = NewGame("Charterstone", "Stonemaier", 2017, "Campagne", 1, 6, 75);
            var g4 = NewGame("Azul", "Next Move", 2017, "Abstract", 2, 4, 45);
            db.Users.Add(m1);
            db.Games.AddRange(g1, g2, g3, g4);
            db.SaveChanges();

            // The member already has 3 campaigns in progress; playing for the first time becomes Played and does not hit the limit
            db.CollectionRecords.AddRange(
                new CollectionRecord { OwnerId = m1.Id, GameId = g1.Id, Status = RecordStatus.InProgress, Plays = 4 },
                new CollectionRecord { OwnerId = m1.Id, GameId = g2.Id, Status = RecordStatus.InProgress, Plays = 2 },
                new CollectionRecord { OwnerId = m1.Id, GameId = g3.Id, Status = RecordStatus.InProgress, Plays = 1 });

            var unplayed = new CollectionRecord
            {
                OwnerId = m1.Id,
                GameId = g4.Id,
                Status = RecordStatus.NotPlayed,
                Plays = 0,
            };
            db.CollectionRecords.Add(unplayed);
            db.SaveChanges();
            recordId = unplayed.Id;
        });

        using var client = CreateClientFor("m1");
        var response = await client.PutAsJsonAsync(
            $"/api/collection/{recordId}",
            new { status = "InProgress", plays = 1 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<CollectionRecordDto>(JsonOptions);
        Assert.NotNull(updated);
        Assert.Equal(RecordStatus.Played, updated.Status);
        Assert.Equal(1, updated.Plays);
    }

    [Fact]
    public async Task Put_validates_rating_against_status_and_range_and_clears_when_omitted()
    {
        var unplayedId = 0;
        var inProgressId = 0;
        var playedId = 0;
        await SeedAsync(db =>
        {
            var m1 = NewMember("m1", "sanne");
            var g1 = NewGame("Game 1", "Pub", 2020, "Cat", 2, 4, 30);
            var g2 = NewGame("Game 2", "Pub", 2020, "Cat", 2, 4, 30);
            var g3 = NewGame("Game 3", "Pub", 2020, "Cat", 2, 4, 30);
            db.Users.Add(m1);
            db.Games.AddRange(g1, g2, g3);
            db.SaveChanges();

            var r1 = new CollectionRecord { OwnerId = m1.Id, GameId = g1.Id, Status = RecordStatus.NotPlayed, Plays = 0 };
            var r2 = new CollectionRecord { OwnerId = m1.Id, GameId = g2.Id, Status = RecordStatus.InProgress, Plays = 2 };
            var r3 = new CollectionRecord { OwnerId = m1.Id, GameId = g3.Id, Status = RecordStatus.Played, Plays = 5 };
            db.CollectionRecords.AddRange(r1, r2, r3);
            db.SaveChanges();

            unplayedId = r1.Id;
            inProgressId = r2.Id;
            playedId = r3.Id;
        });

        using var client = CreateClientFor("m1");

        var rateNotPlayed = await client.PutAsJsonAsync(
            $"/api/collection/{unplayedId}",
            new { status = "NotPlayed", plays = 0, rating = 4 });
        Assert.Equal(HttpStatusCode.BadRequest, rateNotPlayed.StatusCode);
        Assert.Equal("Eerst spelen, dan beoordelen.", await ReadErrorMessageAsync(rateNotPlayed));

        var rateInProgress = await client.PutAsJsonAsync(
            $"/api/collection/{inProgressId}",
            new { status = "InProgress", plays = 2, rating = 3 });
        Assert.Equal(HttpStatusCode.BadRequest, rateInProgress.StatusCode);
        Assert.Equal("Eerst spelen, dan beoordelen.", await ReadErrorMessageAsync(rateInProgress));

        var rateOutOfRange = await client.PutAsJsonAsync(
            $"/api/collection/{playedId}",
            new { status = "Played", plays = 5, rating = 6 });
        Assert.Equal(HttpStatusCode.BadRequest, rateOutOfRange.StatusCode);

        var ratePlayed = await client.PutAsJsonAsync(
            $"/api/collection/{playedId}",
            new { status = "Played", plays = 5, rating = 5 });
        Assert.Equal(HttpStatusCode.OK, ratePlayed.StatusCode);
        var rated = await ratePlayed.Content.ReadFromJsonAsync<CollectionRecordDto>(JsonOptions);
        Assert.Equal(5, rated?.Rating);

        var clearRating = await client.PutAsJsonAsync(
            $"/api/collection/{playedId}",
            new { status = "InProgress", plays = 5 });
        Assert.Equal(HttpStatusCode.OK, clearRating.StatusCode);
        var clearedJson = await clearRating.Content.ReadAsStringAsync();
        Assert.DoesNotContain("\"rating\"", clearedJson);
        var cleared = JsonSerializer.Deserialize<CollectionRecordDto>(clearedJson, JsonOptions);
        Assert.Equal(RecordStatus.InProgress, cleared?.Status);
        Assert.Null(cleared?.Rating);
    }

    [Fact]
    public async Task Put_enforces_max_three_in_progress_campaigns_per_member()
    {
        var existingCampaignId = 0;
        var fourthRecordId = 0;
        var otherMemberRecordId = 0;
        await SeedAsync(db =>
        {
            var m1 = NewMember("m1", "daan");
            var m2 = NewMember("m2", "noor");
            var g1 = NewGame("Campagne 1", "Pub", 2020, "Campagne", 1, 4, 90);
            var g2 = NewGame("Campagne 2", "Pub", 2020, "Campagne", 1, 4, 90);
            var g3 = NewGame("Campagne 3", "Pub", 2020, "Campagne", 1, 4, 90);
            var g4 = NewGame("Campagne 4", "Pub", 2020, "Campagne", 1, 4, 90);
            db.Users.AddRange(m1, m2);
            db.Games.AddRange(g1, g2, g3, g4);
            db.SaveChanges();

            var c1 = new CollectionRecord { OwnerId = m1.Id, GameId = g1.Id, Status = RecordStatus.InProgress, Plays = 3 };
            var c2 = new CollectionRecord { OwnerId = m1.Id, GameId = g2.Id, Status = RecordStatus.InProgress, Plays = 2 };
            var c3 = new CollectionRecord { OwnerId = m1.Id, GameId = g3.Id, Status = RecordStatus.InProgress, Plays = 1 };
            var r4 = new CollectionRecord { OwnerId = m1.Id, GameId = g4.Id, Status = RecordStatus.NotPlayed, Plays = 0 };
            var other = new CollectionRecord { OwnerId = m2.Id, GameId = g1.Id, Status = RecordStatus.NotPlayed, Plays = 0 };
            db.CollectionRecords.AddRange(c1, c2, c3, r4, other);
            db.SaveChanges();

            existingCampaignId = c1.Id;
            fourthRecordId = r4.Id;
            otherMemberRecordId = other.Id;
        });

        using var m1Client = CreateClientFor("m1");

        // Starting a 4th campaign is refused
        var fourth = await m1Client.PutAsJsonAsync(
            $"/api/collection/{fourthRecordId}",
            new { status = "InProgress", plays = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, fourth.StatusCode);
        Assert.Equal(
            "Maak eerst een campagne af: maximaal 3 campagnes tegelijk.",
            await ReadErrorMessageAsync(fourth));

        // Updating an existing campaign in progress stays allowed
        var updateExisting = await m1Client.PutAsJsonAsync(
            $"/api/collection/{existingCampaignId}",
            new { status = "InProgress", plays = 4, note = "Scenario 5" });
        Assert.Equal(HttpStatusCode.OK, updateExisting.StatusCode);

        // Another member has their own limit
        using var m2Client = CreateClientFor("m2");
        var otherStart = await m2Client.PutAsJsonAsync(
            $"/api/collection/{otherMemberRecordId}",
            new { status = "InProgress", plays = 0 });
        Assert.Equal(HttpStatusCode.OK, otherStart.StatusCode);

        // After finishing one campaign the 4th may start
        var finishOne = await m1Client.PutAsJsonAsync(
            $"/api/collection/{existingCampaignId}",
            new { status = "Played", plays = 4 });
        Assert.Equal(HttpStatusCode.OK, finishOne.StatusCode);

        var startFourthAfterFinishing = await m1Client.PutAsJsonAsync(
            $"/api/collection/{fourthRecordId}",
            new { status = "InProgress", plays = 0 });
        Assert.Equal(HttpStatusCode.OK, startFourthAfterFinishing.StatusCode);
    }

    [Fact]
    public async Task Put_trims_and_validates_note()
    {
        var recordId = 0;
        await SeedAsync(db =>
        {
            var m1 = NewMember("m1", "sanne");
            var game = NewGame("Carcassonne", "999 Games", 2000, "Familie", 2, 5, 45);
            db.Users.Add(m1);
            db.Games.Add(game);
            db.SaveChanges();

            var record = new CollectionRecord
            {
                OwnerId = m1.Id,
                GameId = game.Id,
                Status = RecordStatus.Played,
                Plays = 2,
            };
            db.CollectionRecords.Add(record);
            db.SaveChanges();
            recordId = record.Id;
        });

        using var client = CreateClientFor("m1");

        var tooLong = await client.PutAsJsonAsync(
            $"/api/collection/{recordId}",
            new { status = "Played", plays = 2, note = new string('a', 2001) });
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal("Gebruik maximaal 2000 tekens.", await ReadErrorMessageAsync(tooLong));

        var trimmed = await client.PutAsJsonAsync(
            $"/api/collection/{recordId}",
            new { status = "Played", plays = 2, note = "  Huisregel: geen boeren  " });
        Assert.Equal(HttpStatusCode.OK, trimmed.StatusCode);
        var trimmedDto = await trimmed.Content.ReadFromJsonAsync<CollectionRecordDto>(JsonOptions);
        Assert.Equal("Huisregel: geen boeren", trimmedDto?.Note);

        var cleared = await client.PutAsJsonAsync(
            $"/api/collection/{recordId}",
            new { status = "Played", plays = 2, note = "   " });
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        var clearedJson = await cleared.Content.ReadAsStringAsync();
        Assert.DoesNotContain("\"note\"", clearedJson);
        var clearedDto = JsonSerializer.Deserialize<CollectionRecordDto>(clearedJson, JsonOptions);
        Assert.Null(clearedDto?.Note);
    }

    [Fact]
    public async Task Delete_removes_record_from_collection_and_from_all_shelves()
    {
        var targetRecordId = 0;
        var keptRecordId = 0;
        var shelfOneId = 0;
        var shelfTwoId = 0;

        await SeedAsync(db =>
        {
            var m1 = NewMember("m1", "sanne");
            var g1 = NewGame("Catan", "999 Games", 1995, "Strategie", 3, 4, 75);
            var g2 = NewGame("Splendor", "Space Cowboys", 2014, "Familie", 2, 4, 30);
            db.Users.Add(m1);
            db.Games.AddRange(g1, g2);
            db.SaveChanges();

            var r1 = new CollectionRecord { OwnerId = m1.Id, GameId = g1.Id, Status = RecordStatus.Played, Plays = 5 };
            var r2 = new CollectionRecord { OwnerId = m1.Id, GameId = g2.Id, Status = RecordStatus.Played, Plays = 3 };
            db.CollectionRecords.AddRange(r1, r2);

            var s1 = new Shelf
            {
                OwnerId = m1.Id,
                Name = "Favorieten",
                Description = "Topspellen",
                IsPublic = true,
                Records = [r1, r2],
            };
            var s2 = new Shelf
            {
                OwnerId = m1.Id,
                Name = "Privé",
                Description = "Eigen selectie",
                IsPublic = false,
                Records = [r1],
            };
            db.Shelves.AddRange(s1, s2);
            db.SaveChanges();

            targetRecordId = r1.Id;
            keptRecordId = r2.Id;
            shelfOneId = s1.Id;
            shelfTwoId = s2.Id;
        });

        using var client = CreateClientFor("m1");
        var deleteResponse = await client.DeleteAsync($"/api/collection/{targetRecordId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        // The record is gone from the collection
        var remaining = await client.GetFromJsonAsync<List<CollectionRecordDto>>("/api/collection", JsonOptions);
        Assert.NotNull(remaining);
        Assert.Equal([keptRecordId], remaining.Select(record => record.Id));

        // The record is removed from all shelves, but the other record stays
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
        var shelfOne = await db.Shelves.Include(shelf => shelf.Records).SingleAsync(shelf => shelf.Id == shelfOneId);
        var shelfTwo = await db.Shelves.Include(shelf => shelf.Records).SingleAsync(shelf => shelf.Id == shelfTwoId);
        Assert.Equal([keptRecordId], shelfOne.Records.Select(record => record.Id));
        Assert.Empty(shelfTwo.Records);
    }

    [Fact]
    public async Task Get_record_shelves_returns_only_callers_shelves_containing_the_record()
    {
        var targetRecordId = 0;
        var otherRecordId = 0;

        await SeedAsync(db =>
        {
            var m1 = NewMember("m1", "sanne");
            var m2 = NewMember("m2", "daan");
            var g1 = NewGame("Catan", "999 Games", 1995, "Strategie", 3, 4, 75);
            var g2 = NewGame("Azul", "Next Move", 2017, "Abstract", 2, 4, 45);
            db.Users.AddRange(m1, m2);
            db.Games.AddRange(g1, g2);
            db.SaveChanges();

            var r1 = new CollectionRecord { OwnerId = m1.Id, GameId = g1.Id, Status = RecordStatus.Played, Plays = 5 };
            var r2 = new CollectionRecord { OwnerId = m1.Id, GameId = g2.Id, Status = RecordStatus.NotPlayed, Plays = 0 };
            db.CollectionRecords.AddRange(r1, r2);

            db.Shelves.AddRange(
                new Shelf
                {
                    OwnerId = m1.Id,
                    Name = "Avondspellen",
                    Description = "Voor vrijdag",
                    IsPublic = true,
                    Records = [r1, r2],
                },
                new Shelf
                {
                    OwnerId = m1.Id,
                    Name = "Alleen Azul",
                    Description = "Zonder Catan",
                    IsPublic = false,
                    Records = [r2],
                },
                new Shelf
                {
                    OwnerId = m2.Id,
                    Name = "Plank van Daan",
                    Description = "Ander lid",
                    IsPublic = true,
                    Records = [r1],
                });
            db.SaveChanges();

            targetRecordId = r1.Id;
            otherRecordId = r2.Id;
        });

        using var client = CreateClientFor("m1");
        var response = await client.GetAsync($"/api/collection/{targetRecordId}/shelves");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var shelves = await response.Content.ReadFromJsonAsync<List<ShelfSummaryDto>>(JsonOptions);
        Assert.NotNull(shelves);
        var shelf = Assert.Single(shelves);
        Assert.Equal("m1", shelf.OwnerId);
        Assert.Equal("Avondspellen", shelf.Name);
        Assert.Equal("Voor vrijdag", shelf.Description);
        Assert.True(shelf.IsPublic);
        Assert.Equal([targetRecordId, otherRecordId], shelf.RecordIds);
    }

    [Fact]
    public async Task Put_rejects_invalid_enum_status_string_with_400()
    {
        var recordId = 0;
        await SeedAsync(db =>
        {
            var m1 = NewMember("m1", "sanne");
            var game = NewGame("Catan", "999 Games", 1995, "Strategie", 3, 4, 75);
            db.Users.Add(m1);
            db.Games.Add(game);
            db.SaveChanges();

            var record = new CollectionRecord { OwnerId = m1.Id, GameId = game.Id, Status = RecordStatus.NotPlayed, Plays = 0 };
            db.CollectionRecords.Add(record);
            db.SaveChanges();
            recordId = record.Id;
        });

        using var client = CreateClientFor("m1");
        using var content = new StringContent(
            """{"status":"UnknownStatus","plays":0}""",
            Encoding.UTF8,
            "application/json");
        var response = await client.PutAsync($"/api/collection/{recordId}", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(JsonOptions);
        Assert.False(string.IsNullOrWhiteSpace(error?.Message));
    }

    [Fact]
    public async Task Put_rejects_undefined_numeric_status_with_400()
    {
        var recordId = 0;
        await SeedAsync(db =>
        {
            var m1 = NewMember("m1", "sanne");
            var game = NewGame("Catan", "999 Games", 1995, "Strategie", 3, 4, 75);
            db.Users.Add(m1);
            db.Games.Add(game);
            db.SaveChanges();

            var record = new CollectionRecord { OwnerId = m1.Id, GameId = game.Id, Status = RecordStatus.NotPlayed, Plays = 0 };
            db.CollectionRecords.Add(record);
            db.SaveChanges();
            recordId = record.Id;
        });

        using var client = CreateClientFor("m1");
        using var content = new StringContent(
            """{"status":99,"plays":0}""",
            Encoding.UTF8,
            "application/json");
        var response = await client.PutAsync($"/api/collection/{recordId}", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Controleer status, aantal, beoordeling en notitie.", await ReadErrorMessageAsync(response));
    }

    [Fact]
    public async Task Endpoints_accept_sub_claim_when_name_identifier_is_absent()
    {
        await SeedAsync(db =>
        {
            var m1 = NewMember("m1", "sanne");
            var game = NewGame("Catan", "999 Games", 1995, "Strategie", 3, 4, 75);
            db.Users.Add(m1);
            db.Games.Add(game);
            db.SaveChanges();

            db.CollectionRecords.Add(new CollectionRecord
            {
                OwnerId = m1.Id,
                GameId = game.Id,
                Status = RecordStatus.NotPlayed,
                Plays = 0,
            });
        });

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(SubHeader, "m1");
        var response = await client.GetAsync("/api/collection");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var records = await response.Content.ReadFromJsonAsync<List<CollectionRecordDto>>(JsonOptions);
        Assert.NotNull(records);
        Assert.Single(records);
    }

    private HttpClient CreateClientFor(string userId)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(UserIdHeader, userId);
        return client;
    }

    private async Task SeedAsync(Action<GameShelfDbContext> seed)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
        seed(db);
        await db.SaveChangesAsync();
    }

    private static async Task<string?> ReadErrorMessageAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ApiError>(JsonOptions))?.Message;

    private static Member NewMember(string id, string userName) => new()
    {
        Id = id,
        UserName = userName,
        Email = $"{userName}@gameshelf.test",
    };

    private static Game NewGame(
        string title,
        string publisher,
        int releaseYear,
        string category,
        int minPlayers,
        int maxPlayers,
        int playingTimeMinutes,
        string? boxImageUrl = null) => new()
    {
        Title = title,
        Publisher = publisher,
        ReleaseYear = releaseYear,
        Category = category,
        MinPlayers = minPlayers,
        MaxPlayers = maxPlayers,
        PlayingTimeMinutes = playingTimeMinutes,
        BoxImageUrl = boxImageUrl,
    };

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    private sealed class CollectionApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = $"CollectionTests-{Guid.NewGuid():N}";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<GameShelfDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<GameShelfDbContext>>();
                services.RemoveAll<GameShelfDbContext>();
                services.AddDbContext<GameShelfDbContext>(options =>
                    options.UseInMemoryDatabase(_databaseName));

                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                }).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
            });
        }
    }

    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "TestAuth";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            string? claimType = null;
            string? userId = null;

            if (Request.Headers.TryGetValue(UserIdHeader, out var nameIdValues))
            {
                claimType = ClaimTypes.NameIdentifier;
                userId = nameIdValues.ToString();
            }
            else if (Request.Headers.TryGetValue(SubHeader, out var subValues))
            {
                claimType = "sub";
                userId = subValues.ToString();
            }

            if (claimType is null || string.IsNullOrWhiteSpace(userId))
                return Task.FromResult(AuthenticateResult.NoResult());

            var claims = new[] { new Claim(claimType, userId) };
            var identity = new ClaimsIdentity(claims, SchemeName);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, SchemeName);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
