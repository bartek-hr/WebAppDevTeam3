using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using GameShelf.Server.Data;
using GameShelf.Server.Features.Auth;
using GameShelf.Server.Features.Shelves;
using GameShelf.Server.Models;
using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GameShelf.Server.Tests.Features;

internal sealed class ShelvesTestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ShelvesTest";
    public const string UserIdHeader = "X-Test-UserId";
    public const string ClaimTypeHeader = "X-Test-ClaimType";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(UserIdHeader, out var values) ||
            string.IsNullOrWhiteSpace(values.ToString()))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claimType = Request.Headers.TryGetValue(ClaimTypeHeader, out var claimTypes) &&
                        !string.IsNullOrWhiteSpace(claimTypes.ToString())
            ? claimTypes.ToString()
            : ClaimTypes.NameIdentifier;

        var claims = new[] { new Claim(claimType, values.ToString()) };
        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

internal sealed class ShelvesApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"GameShelfTests-{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<GameShelfDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<IDbContextOptionsConfiguration<GameShelfDbContext>>();
            services.AddDbContext<GameShelfDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = ShelvesTestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme = ShelvesTestAuthHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, ShelvesTestAuthHandler>(ShelvesTestAuthHandler.SchemeName, _ => { });
        });
    }

    public async Task SeedAsync(Func<GameShelfDbContext, Task> seed)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
        await seed(db);
        await db.SaveChangesAsync();
    }

    public HttpClient CreateAuthenticatedClient(string userId, string? claimType = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(ShelvesTestAuthHandler.UserIdHeader, userId);
        if (claimType is not null)
            client.DefaultRequestHeaders.Add(ShelvesTestAuthHandler.ClaimTypeHeader, claimType);
        return client;
    }
}

public class ShelvesAndMembersTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static async Task<string?> ReadErrorMessageAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ApiError>(JsonOptions))?.Message;

    private static async Task<(Member sanne, Member daan, Member lotte, Game wingspan, Game azul)> SeedBaseDataAsync(
        ShelvesApiFactory factory)
    {
        var sanne = new Member { Id = "m1", UserName = "sanne", Email = "sanne@gameshelf.test", IsCommittee = true };
        var daan = new Member { Id = "m2", UserName = "daan", Email = "daan@gameshelf.test", IsCommittee = false };
        var lotte = new Member { Id = "m3", UserName = "lotte", Email = "lotte@gameshelf.test", IsCommittee = false };
        var wingspan = new Game
        {
            Title = "Wingspan",
            Publisher = "999 Games",
            ReleaseYear = 2019,
            Category = "Engine building",
            MinPlayers = 1,
            MaxPlayers = 5,
            PlayingTimeMinutes = 70,
            BoxImageUrl = "https://example.test/wingspan.jpg",
        };
        var azul = new Game
        {
            Title = "Azul",
            Publisher = "Next Move Games",
            ReleaseYear = 2017,
            Category = "Abstract",
            MinPlayers = 2,
            MaxPlayers = 4,
            PlayingTimeMinutes = 40,
        };

        await factory.SeedAsync(async db =>
        {
            db.Users.AddRange(sanne, daan, lotte);
            var committeeRole = await db.Roles.FirstOrDefaultAsync(role => role.NormalizedName == "COMMITTEE");
            if (committeeRole is null)
            {
                committeeRole = new IdentityRole { Id = "role-committee", Name = "Committee", NormalizedName = "COMMITTEE" };
                db.Roles.Add(committeeRole);
            }
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = lotte.Id, RoleId = committeeRole.Id });
            db.Games.AddRange(wingspan, azul);
        });

        return (sanne, daan, lotte, wingspan, azul);
    }

    [Fact]
    public async Task Unauthenticated_requests_are_rejected_with_401()
    {
        await using var factory = new ShelvesApiFactory();
        var client = factory.CreateClient();

        var shelvesResponse = await client.GetAsync("/api/shelves");
        var membersResponse = await client.GetAsync("/api/members");

        Assert.Equal(HttpStatusCode.Unauthorized, shelvesResponse.StatusCode);
        Assert.Equal("Log in om verder te gaan.", await ReadErrorMessageAsync(shelvesResponse));
        Assert.Equal(HttpStatusCode.Unauthorized, membersResponse.StatusCode);
        Assert.Equal("Log in om verder te gaan.", await ReadErrorMessageAsync(membersResponse));
    }

    [Fact]
    public async Task Sub_claim_is_accepted_as_caller_identity()
    {
        await using var factory = new ShelvesApiFactory();
        var (sanne, _, _, _, _) = await SeedBaseDataAsync(factory);
        await factory.SeedAsync(db =>
        {
            db.Shelves.Add(new Shelf { OwnerId = sanne.Id, Name = "Geheim", Description = "", IsPublic = false });
            return Task.CompletedTask;
        });

        var client = factory.CreateAuthenticatedClient(sanne.Id, claimType: "sub");
        var shelves = await client.GetFromJsonAsync<List<ShelfDto>>("/api/shelves", JsonOptions);

        Assert.NotNull(shelves);
        Assert.Single(shelves);
        Assert.Equal("Geheim", shelves[0].Name);
    }

    [Fact]
    public async Task Shelf_crud_trims_input_lists_own_private_shelves_and_enforces_ownership()
    {
        await using var factory = new ShelvesApiFactory();
        var (sanne, daan, _, wingspan, _) = await SeedBaseDataAsync(factory);
        int recordId = 0;
        await factory.SeedAsync(db =>
        {
            var record = new CollectionRecord
            {
                OwnerId = sanne.Id,
                GameId = wingspan.Id,
                Status = RecordStatus.Played,
                Plays = 3,
                Rating = 5,
            };
            db.CollectionRecords.Add(record);
            return Task.CompletedTask;
        });
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
            recordId = await db.CollectionRecords.Select(record => record.Id).SingleAsync();
        }

        var sanneClient = factory.CreateAuthenticatedClient(sanne.Id);
        var daanClient = factory.CreateAuthenticatedClient(daan.Id);

        // Create private shelf with untrimmed whitespace and empty description
        var createPrivate = await sanneClient.PostAsJsonAsync(
            "/api/shelves",
            new SaveShelfRequest("  Campagnes  ", "", false));
        Assert.Equal(HttpStatusCode.Created, createPrivate.StatusCode);
        var privateShelf = await createPrivate.Content.ReadFromJsonAsync<ShelfDto>(JsonOptions);
        Assert.NotNull(privateShelf);
        Assert.Equal(sanne.Id, privateShelf.OwnerId);
        Assert.Equal("Campagnes", privateShelf.Name);
        Assert.Equal("", privateShelf.Description);
        Assert.False(privateShelf.IsPublic);
        Assert.Empty(privateShelf.RecordIds);

        // Create public shelf
        var createPublic = await sanneClient.PostAsJsonAsync(
            "/api/shelves",
            new SaveShelfRequest("  Avondspellen ", "  Voor doordeweeks  ", true));
        Assert.Equal(HttpStatusCode.Created, createPublic.StatusCode);
        var publicShelf = await createPublic.Content.ReadFromJsonAsync<ShelfDto>(JsonOptions);
        Assert.NotNull(publicShelf);

        // Add record to public shelf so we can verify update preserves recordIds and delete keeps collection record
        var addResponse = await sanneClient.PostAsJsonAsync(
            $"/api/shelves/{publicShelf.Id}/records",
            new AddShelfRecordRequest(recordId));
        Assert.Equal(HttpStatusCode.OK, addResponse.StatusCode);

        // Own list includes both public and private shelves, and excludes other members' shelves
        var ownShelves = await sanneClient.GetFromJsonAsync<List<ShelfDto>>("/api/shelves", JsonOptions);
        Assert.NotNull(ownShelves);
        Assert.Equal(2, ownShelves.Count);
        Assert.Contains(ownShelves, shelf => shelf.Id == privateShelf.Id && !shelf.IsPublic);
        Assert.Contains(ownShelves, shelf => shelf.Id == publicShelf.Id && shelf.IsPublic);

        var daanOwnShelves = await daanClient.GetFromJsonAsync<List<ShelfDto>>("/api/shelves", JsonOptions);
        Assert.NotNull(daanOwnShelves);
        Assert.Empty(daanOwnShelves);

        // Other member cannot update or delete (returns 404, even for public shelf)
        var otherUpdate = await daanClient.PutAsJsonAsync(
            $"/api/shelves/{publicShelf.Id}",
            new SaveShelfRequest("Gekaapt", "Nee", true));
        Assert.Equal(HttpStatusCode.NotFound, otherUpdate.StatusCode);
        Assert.Equal("Plank niet gevonden.", await ReadErrorMessageAsync(otherUpdate));

        var otherDelete = await daanClient.DeleteAsync($"/api/shelves/{publicShelf.Id}");
        Assert.Equal(HttpStatusCode.NotFound, otherDelete.StatusCode);

        // Owner updates shelf; recordIds are preserved
        var updateResponse = await sanneClient.PutAsJsonAsync(
            $"/api/shelves/{publicShelf.Id}",
            new SaveShelfRequest("  Favorieten  ", "  Topspellen  ", false));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<ShelfDto>(JsonOptions);
        Assert.NotNull(updated);
        Assert.Equal("Favorieten", updated.Name);
        Assert.Equal("Topspellen", updated.Description);
        Assert.False(updated.IsPublic);
        Assert.Equal([recordId], updated.RecordIds);

        // Owner deletes shelf -> 204, shelf gone, collection record preserved
        var deleteResponse = await sanneClient.DeleteAsync($"/api/shelves/{publicShelf.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var missingResponse = await sanneClient.GetAsync($"/api/shelves/{publicShelf.Id}");
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
            Assert.True(await db.CollectionRecords.AnyAsync(record => record.Id == recordId));
        }
    }

    [Fact]
    public async Task Shelf_validation_returns_dutch_error_messages()
    {
        await using var factory = new ShelvesApiFactory();
        var (sanne, _, _, _, _) = await SeedBaseDataAsync(factory);
        var client = factory.CreateAuthenticatedClient(sanne.Id);

        var blankName = await client.PostAsJsonAsync(
            "/api/shelves",
            new SaveShelfRequest("   ", "Uitleg", true));
        Assert.Equal(HttpStatusCode.BadRequest, blankName.StatusCode);
        Assert.Equal("Geef je plank een naam.", await ReadErrorMessageAsync(blankName));

        var longName = await client.PostAsJsonAsync(
            "/api/shelves",
            new SaveShelfRequest(new string('a', 101), "", true));
        Assert.Equal(HttpStatusCode.BadRequest, longName.StatusCode);
        Assert.Equal("Gebruik maximaal 100 tekens.", await ReadErrorMessageAsync(longName));

        var longDescription = await client.PostAsJsonAsync(
            "/api/shelves",
            new SaveShelfRequest("Korte naam", new string('b', 2001), true));
        Assert.Equal(HttpStatusCode.BadRequest, longDescription.StatusCode);
        Assert.Equal("Gebruik maximaal 2000 tekens.", await ReadErrorMessageAsync(longDescription));
    }

    [Fact]
    public async Task Shelf_record_membership_enforces_ownership_duplicates_and_removal()
    {
        await using var factory = new ShelvesApiFactory();
        var (sanne, daan, _, wingspan, azul) = await SeedBaseDataAsync(factory);

        int sanneShelfId = 0;
        int sanneRecordId = 0;
        int daanRecordId = 0;

        await factory.SeedAsync(db =>
        {
            var sanneRecord = new CollectionRecord
            {
                OwnerId = sanne.Id,
                GameId = wingspan.Id,
                Status = RecordStatus.InProgress,
                Plays = 2,
                Note = "Met uitbreiding",
            };
            var daanRecord = new CollectionRecord
            {
                OwnerId = daan.Id,
                GameId = azul.Id,
                Status = RecordStatus.NotPlayed,
                Plays = 0,
            };
            var shelf = new Shelf
            {
                OwnerId = sanne.Id,
                Name = "Mijn plank",
                Description = "Test",
                IsPublic = true,
            };
            db.CollectionRecords.AddRange(sanneRecord, daanRecord);
            db.Shelves.Add(shelf);
            return Task.CompletedTask;
        });

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
            sanneShelfId = await db.Shelves.Select(shelf => shelf.Id).SingleAsync();
            sanneRecordId = await db.CollectionRecords.Where(record => record.OwnerId == sanne.Id).Select(record => record.Id).SingleAsync();
            daanRecordId = await db.CollectionRecords.Where(record => record.OwnerId == daan.Id).Select(record => record.Id).SingleAsync();
        }

        var sanneClient = factory.CreateAuthenticatedClient(sanne.Id);
        var daanClient = factory.CreateAuthenticatedClient(daan.Id);

        // Other member cannot add record to Sanne's shelf -> 404
        var otherAdd = await daanClient.PostAsJsonAsync(
            $"/api/shelves/{sanneShelfId}/records",
            new AddShelfRecordRequest(daanRecordId));
        Assert.Equal(HttpStatusCode.NotFound, otherAdd.StatusCode);

        // Owner cannot add another member's record -> 400
        var foreignRecord = await sanneClient.PostAsJsonAsync(
            $"/api/shelves/{sanneShelfId}/records",
            new AddShelfRecordRequest(daanRecordId));
        Assert.Equal(HttpStatusCode.BadRequest, foreignRecord.StatusCode);
        Assert.Equal("Kies een game uit je eigen collectie.", await ReadErrorMessageAsync(foreignRecord));

        // Owner cannot add non-existent record -> 400
        var missingRecord = await sanneClient.PostAsJsonAsync(
            $"/api/shelves/{sanneShelfId}/records",
            new AddShelfRecordRequest(99999));
        Assert.Equal(HttpStatusCode.BadRequest, missingRecord.StatusCode);
        Assert.Equal("Kies een game uit je eigen collectie.", await ReadErrorMessageAsync(missingRecord));

        // Owner adds own record -> 200 with updated ShelfDto
        var added = await sanneClient.PostAsJsonAsync(
            $"/api/shelves/{sanneShelfId}/records",
            new AddShelfRecordRequest(sanneRecordId));
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        var updatedShelf = await added.Content.ReadFromJsonAsync<ShelfDto>(JsonOptions);
        Assert.NotNull(updatedShelf);
        Assert.Equal([sanneRecordId], updatedShelf.RecordIds);

        // Detail endpoint serializes RecordStatus as string ("InProgress") and includes nested game
        var detailResponse = await sanneClient.GetAsync($"/api/shelves/{sanneShelfId}");
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        var rawJson = await detailResponse.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":\"InProgress\"", rawJson);

        var detail = JsonSerializer.Deserialize<ShelfDetailDto>(rawJson, JsonOptions);
        Assert.NotNull(detail);
        Assert.Equal([sanneRecordId], detail.RecordIds);
        var recordDto = Assert.Single(detail.Records);
        Assert.Equal(sanneRecordId, recordDto.Id);
        Assert.Equal(RecordStatus.InProgress, recordDto.Status);
        Assert.Equal("Wingspan", recordDto.Game.Title);
        Assert.Equal("Met uitbreiding", recordDto.Note);

        // Duplicate add -> 409
        var duplicate = await sanneClient.PostAsJsonAsync(
            $"/api/shelves/{sanneShelfId}/records",
            new AddShelfRecordRequest(sanneRecordId));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("Deze game staat al op de plank.", await ReadErrorMessageAsync(duplicate));

        // Other member cannot remove record -> 404
        var otherRemove = await daanClient.DeleteAsync($"/api/shelves/{sanneShelfId}/records/{sanneRecordId}");
        Assert.Equal(HttpStatusCode.NotFound, otherRemove.StatusCode);

        // Owner removes record -> 204
        var removed = await sanneClient.DeleteAsync($"/api/shelves/{sanneShelfId}/records/{sanneRecordId}");
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);

        // Removing again -> 404
        var missingMembership = await sanneClient.DeleteAsync($"/api/shelves/{sanneShelfId}/records/{sanneRecordId}");
        Assert.Equal(HttpStatusCode.NotFound, missingMembership.StatusCode);
        Assert.Equal("Game staat niet op deze plank.", await ReadErrorMessageAsync(missingMembership));
    }

    [Fact]
    public async Task Visibility_hides_private_shelves_from_others_but_exposes_shared_game_via_public_shelf()
    {
        await using var factory = new ShelvesApiFactory();
        var (sanne, daan, _, wingspan, azul) = await SeedBaseDataAsync(factory);

        int publicShelfId = 0;
        int privateShelfId = 0;
        int wingspanRecordId = 0;

        await factory.SeedAsync(db =>
        {
            var sharedRecord = new CollectionRecord
            {
                OwnerId = sanne.Id,
                GameId = wingspan.Id,
                Status = RecordStatus.Played,
                Plays = 5,
                Rating = 5,
            };
            var privateOnlyRecord = new CollectionRecord
            {
                OwnerId = sanne.Id,
                GameId = azul.Id,
                Status = RecordStatus.NotPlayed,
                Plays = 0,
            };
            var publicShelf = new Shelf
            {
                OwnerId = sanne.Id,
                Name = "Openbare plank",
                Description = "Voor de club",
                IsPublic = true,
                Records = [sharedRecord],
            };
            var privateShelf = new Shelf
            {
                OwnerId = sanne.Id,
                Name = "Privéplank",
                Description = "Alleen voor mezelf",
                IsPublic = false,
                Records = [sharedRecord, privateOnlyRecord],
            };

            db.CollectionRecords.AddRange(sharedRecord, privateOnlyRecord);
            db.Shelves.AddRange(publicShelf, privateShelf);
            return Task.CompletedTask;
        });

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
            publicShelfId = await db.Shelves.Where(shelf => shelf.IsPublic).Select(shelf => shelf.Id).SingleAsync();
            privateShelfId = await db.Shelves.Where(shelf => !shelf.IsPublic).Select(shelf => shelf.Id).SingleAsync();
            wingspanRecordId = await db.CollectionRecords.Where(record => record.GameId == wingspan.Id).Select(record => record.Id).SingleAsync();
        }

        var sanneClient = factory.CreateAuthenticatedClient(sanne.Id);
        var daanClient = factory.CreateAuthenticatedClient(daan.Id);

        // Other member sees ONLY Sanne's public shelf via both /api/shelves?member= and /api/members/{id}/shelves
        var viaQuery = await daanClient.GetFromJsonAsync<List<ShelfDto>>($"/api/shelves?member={sanne.Id}", JsonOptions);
        var viaMemberRoute = await daanClient.GetFromJsonAsync<List<ShelfDto>>($"/api/members/{sanne.Id}/shelves", JsonOptions);

        Assert.NotNull(viaQuery);
        Assert.NotNull(viaMemberRoute);
        Assert.Equal(publicShelfId, Assert.Single(viaQuery).Id);
        Assert.Equal(publicShelfId, Assert.Single(viaMemberRoute).Id);

        // Private shelf detail returns 404 to other member (no leak)
        var privateAsOther = await daanClient.GetAsync($"/api/shelves/{privateShelfId}");
        Assert.Equal(HttpStatusCode.NotFound, privateAsOther.StatusCode);

        // Public shelf detail IS visible to other member, including the game that also sits on the private shelf
        var publicAsOther = await daanClient.GetFromJsonAsync<ShelfDetailDto>($"/api/shelves/{publicShelfId}", JsonOptions);
        Assert.NotNull(publicAsOther);
        Assert.Equal([wingspanRecordId], publicAsOther.RecordIds);
        var visibleRecord = Assert.Single(publicAsOther.Records);
        Assert.Equal("Wingspan", visibleRecord.Game.Title);
        Assert.Equal(RecordStatus.Played, visibleRecord.Status);

        // Owner sees BOTH shelves on profile routes and can open the private shelf detail
        var ownerViaQuery = await sanneClient.GetFromJsonAsync<List<ShelfDto>>($"/api/shelves?member={sanne.Id}", JsonOptions);
        var ownerViaMemberRoute = await sanneClient.GetFromJsonAsync<List<ShelfDto>>($"/api/members/{sanne.Id}/shelves", JsonOptions);
        var privateAsOwner = await sanneClient.GetFromJsonAsync<ShelfDetailDto>($"/api/shelves/{privateShelfId}", JsonOptions);

        Assert.NotNull(ownerViaQuery);
        Assert.NotNull(ownerViaMemberRoute);
        Assert.NotNull(privateAsOwner);
        Assert.Equal(2, ownerViaQuery.Count);
        Assert.Equal(2, ownerViaMemberRoute.Count);
        Assert.Equal(2, privateAsOwner.Records.Count);

        // Unknown member returns 404 on both shelf listing routes
        var unknownViaQuery = await daanClient.GetAsync("/api/shelves?member=onbekend");
        var unknownViaMemberRoute = await daanClient.GetAsync("/api/members/onbekend/shelves");
        Assert.Equal(HttpStatusCode.NotFound, unknownViaQuery.StatusCode);
        Assert.Equal("Lid niet gevonden.", await ReadErrorMessageAsync(unknownViaQuery));
        Assert.Equal(HttpStatusCode.NotFound, unknownViaMemberRoute.StatusCode);
        Assert.Equal("Lid niet gevonden.", await ReadErrorMessageAsync(unknownViaMemberRoute));
    }

    [Fact]
    public async Task Members_endpoints_return_profiles_with_committee_flag_and_404_for_unknown()
    {
        await using var factory = new ShelvesApiFactory();
        var (sanne, daan, lotte, _, _) = await SeedBaseDataAsync(factory);
        var client = factory.CreateAuthenticatedClient(daan.Id);

        var members = await client.GetFromJsonAsync<List<MemberDto>>("/api/members", JsonOptions);
        Assert.NotNull(members);
        Assert.Equal(3, members.Count);

        // The only source of truth is the Identity role Committee (the Member.IsCommittee column alone does not count)
        var sanneDto = Assert.Single(members, member => member.Id == sanne.Id);
        Assert.Equal("sanne", sanneDto.UserName);
        Assert.Equal("sanne@gameshelf.test", sanneDto.Email);
        Assert.False(sanneDto.IsCommittee);

        var daanDto = Assert.Single(members, member => member.Id == daan.Id);
        Assert.False(daanDto.IsCommittee);

        var lotteDto = Assert.Single(members, member => member.Id == lotte.Id);
        Assert.True(lotteDto.IsCommittee); // via Identity "Committee" role

        var singleLotte = await client.GetFromJsonAsync<MemberDto>($"/api/members/{lotte.Id}", JsonOptions);
        Assert.NotNull(singleLotte);
        Assert.Equal(lotteDto, singleLotte);

        var unknown = await client.GetAsync("/api/members/bestaat-niet");
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("Lid niet gevonden.", await ReadErrorMessageAsync(unknown));
    }

    [Fact]
    public async Task Delete_shelf_clears_join_rows_and_put_nonexistent_returns_404()
    {
        await using var factory = new ShelvesApiFactory();
        var (sanne, _, _, _, azul) = await SeedBaseDataAsync(factory);

        int recordId = 0;
        int shelfId = 0;
        await factory.SeedAsync(db =>
        {
            var rec = new CollectionRecord { OwnerId = sanne.Id, GameId = azul.Id, Status = RecordStatus.NotPlayed, Plays = 0 };
            var shelf = new Shelf { OwnerId = sanne.Id, Name = "Tijdelijke plank", Description = "", IsPublic = true, Records = [rec] };
            db.CollectionRecords.Add(rec);
            db.Shelves.Add(shelf);
            return Task.CompletedTask;
        });

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
            recordId = await db.CollectionRecords.Select(record => record.Id).SingleAsync();
            shelfId = await db.Shelves.Select(shelf => shelf.Id).SingleAsync();
        }

        var sanneClient = factory.CreateAuthenticatedClient(sanne.Id);

        // Null rating, note and boxImageUrl are omitted in the shelf detail JSON (same as #44)
        var rawDetailJson = await sanneClient.GetStringAsync($"/api/shelves/{shelfId}");
        using (var doc = JsonDocument.Parse(rawDetailJson))
        {
            var recEl = doc.RootElement.GetProperty("records")[0];
            Assert.False(recEl.TryGetProperty("rating", out _));
            Assert.False(recEl.TryGetProperty("note", out _));
            Assert.False(recEl.GetProperty("game").TryGetProperty("boxImageUrl", out _));
        }

        // PUT on a non-existent shelf gives 404
        var missingUpdate = await sanneClient.PutAsJsonAsync("/api/shelves/99999", new
        {
            name = "Bestaat niet",
            description = "",
            isPublic = true,
        });
        Assert.Equal(HttpStatusCode.NotFound, missingUpdate.StatusCode);

        // Deleting a shelf also deletes the links on the collection record
        var deleteResp = await sanneClient.DeleteAsync($"/api/shelves/{shelfId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
            var remainingRecord = await db.CollectionRecords.Include(record => record.Shelves).SingleAsync(record => record.Id == recordId);
            Assert.Empty(remainingRecord.Shelves);
        }
    }

    [Fact]
    public async Task Removing_collection_record_removes_it_from_public_shelf_viewed_by_other_member()
    {
        await using var factory = new ShelvesApiFactory();
        var (sanne, daan, _, wingspan, _) = await SeedBaseDataAsync(factory);

        int recordId = 0;
        int shelfId = 0;
        await factory.SeedAsync(db =>
        {
            var rec = new CollectionRecord { OwnerId = sanne.Id, GameId = wingspan.Id, Status = RecordStatus.Played, Plays = 2, Rating = 4 };
            var shelf = new Shelf { OwnerId = sanne.Id, Name = "Clubfavorieten", Description = "Openbaar", IsPublic = true, Records = [rec] };
            db.CollectionRecords.Add(rec);
            db.Shelves.Add(shelf);
            return Task.CompletedTask;
        });

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
            recordId = await db.CollectionRecords.Select(record => record.Id).SingleAsync();
            shelfId = await db.Shelves.Select(shelf => shelf.Id).SingleAsync();
        }

        var sanneClient = factory.CreateAuthenticatedClient(sanne.Id);
        var daanClient = factory.CreateAuthenticatedClient(daan.Id);

        var deleteRecord = await sanneClient.DeleteAsync($"/api/collection/{recordId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteRecord.StatusCode);

        var shelfAfter = await daanClient.GetFromJsonAsync<ShelfDetailDto>($"/api/shelves/{shelfId}", JsonOptions);
        Assert.NotNull(shelfAfter);
        Assert.Empty(shelfAfter.RecordIds);
        Assert.Empty(shelfAfter.Records);
    }
}
