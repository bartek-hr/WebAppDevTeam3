using System.Net;
using System.Net.Http.Json;
using GameShelf.Server.Features.Sessions;
using GameShelf.Server.Models;
using GameShelf.Server.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using static GameShelf.Server.Tests.Infrastructure.TestApi;

namespace GameShelf.Server.Tests.Features;

public class SessionsTests
{
    private const string HostId = "m1";
    private const string SecondHostId = "m2";
    private const string ThirdMemberId = "m3";
    private const string CommitteeId = "m4";

    private sealed record Scenario(
        GameSession Session,
        Member Host,
        Member SecondHost,
        Member ThirdMember,
        Member Committee);

    private static async Task<Scenario> SeedScenarioAsync(TestApiFactory factory)
    {
        var host = new Member
        {
            Id = HostId,
            UserName = "eva",
            Email = "eva@gameshelf.test"
        };

        var secondHost = new Member
        {
            Id = SecondHostId,
            UserName = "bas",
            Email = "bas@gameshelf.test"
        };

        var thirdMember = new Member
        {
            Id = ThirdMemberId,
            UserName = "carl",
            Email = "carl@gameshelf.test"
        };

        var committee = new Member
        {
            Id = CommitteeId,
            UserName = "dora",
            Email = "dora@gameshelf.test"
        };

        var session = new GameSession
        {
            HostId = HostId,
            Title = "Board Game Night",
            StartsAt = new DateTime(2027, 7, 15, 19, 0, 0),
            Place = "Clubhouse",
            Capacity = 10,
            IsCancelled = false
        };

        await factory.SeedAsync(async db =>
        {
            db.Users.AddRange(host, secondHost, thirdMember, committee);

            var role = await db.Roles.FirstOrDefaultAsync(
                r => r.NormalizedName == "COMMITTEE");

            if (role is null)
            {
                role = new IdentityRole
                {
                    Id = "role-committee",
                    Name = "Committee",
                    NormalizedName = "COMMITTEE"
                };

                db.Roles.Add(role);
            }

            db.UserRoles.Add(new IdentityUserRole<string>
            {
                UserId = CommitteeId,
                RoleId = role.Id
            });

            db.GameSessions.Add(session);
        });

        return new Scenario(
            session,
            host,
            secondHost,
            thirdMember,
            committee);
    }

    private static Task<GameSession> LoadSessionAsync(
        TestApiFactory factory,
        int id)
    {
        return factory.QueryAsync(db =>
            db.GameSessions.AsNoTracking()
                .SingleAsync(s => s.Id == id));
    }

    // ---------- Authentication ----------

    [Fact]
    public async Task Every_endpoint_requires_authentication()
    {
        await using var factory = new TestApiFactory();
        var client = factory.CreateClient();

        var responses = new[]
        {
            await client.GetAsync("/api/sessions"),
            await client.GetAsync("/api/sessions/1"),
            await client.PostAsJsonAsync("/api/sessions", new { }),
            await client.PutAsJsonAsync("/api/sessions/1", new { }),
            await client.PostAsync("/api/sessions/1/cancel", null)
        };

        foreach (var response in responses)
        {
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                response.StatusCode);

            Assert.Equal(
                "Log in om verder te gaan.",
                await ReadErrorAsync(response));
        }
    }

    // ---------- Get all ----------

    [Fact]
    public async Task Get_all_returns_all_sessions()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        await factory.SeedAsync(db =>
        {
            db.GameSessions.Add(new GameSession
            {
                HostId = SecondHostId,
                Title = "Catan Evening",
                StartsAt = new DateTime(2027, 8, 1, 18, 0, 0),
                Place = "Game Room",
                Capacity = 8
            });

            return Task.CompletedTask;
        });

        var client = factory.CreateAuthenticatedClient(HostId);

        var sessions = await client.GetFromJsonAsync<List<SessionDto>>(
            "/api/sessions",
            JsonOptions);

        Assert.NotNull(sessions);
        Assert.Equal(2, sessions.Count);

        Assert.Contains(
            sessions,
            s => s.Id == scenario.Session.Id);

        Assert.Contains(
            sessions,
            s => s.Title == "Catan Evening");
    }

    // ---------- Get by id ----------

    [Fact]
    public async Task Get_by_id_returns_session()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.GetAsync(
            $"/api/sessions/{scenario.Session.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var dto = await response.Content.ReadFromJsonAsync<SessionDto>(
            JsonOptions);

        Assert.NotNull(dto);
        Assert.Equal(scenario.Session.Id, dto.Id);
        Assert.Equal("Board Game Night", dto.Title);
        Assert.Equal(HostId, dto.HostId);
        Assert.Equal("eva", dto.HostName);
        Assert.Equal("Clubhouse", dto.Place);
        Assert.Equal(10, dto.Capacity);
        Assert.False(dto.IsCancelled);
    }

    [Fact]
    public async Task Get_unknown_session_returns_404()
    {
        await using var factory = new TestApiFactory();
        await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.GetAsync("/api/sessions/9999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Create ----------

    [Fact]
    public async Task Create_session_automatically_sets_logged_in_member_as_host()
    {
        await using var factory = new TestApiFactory();
        await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(SecondHostId);

        var response = await client.PostAsJsonAsync(
            "/api/sessions",
            new
            {
                title = "New Game Night",
                startsAt = "2027-08-20T19:00:00",
                place = "Clubhouse",
                capacity = 12
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var dto = await response.Content.ReadFromJsonAsync<SessionDto>(
            JsonOptions);

        Assert.NotNull(dto);
        Assert.Equal("New Game Night", dto.Title);
        Assert.Equal(SecondHostId, dto.HostId);
        Assert.Equal("bas", dto.HostName);
        Assert.Equal("Clubhouse", dto.Place);
        Assert.Equal(12, dto.Capacity);
        Assert.False(dto.IsCancelled);

        var stored = await LoadSessionAsync(factory, dto.Id);

        Assert.Equal(SecondHostId, stored.HostId);
        Assert.Equal("New Game Night", stored.Title);
    }

    [Fact]
    public async Task Create_session_does_not_allow_client_to_choose_host()
    {
        await using var factory = new TestApiFactory();
        await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(SecondHostId);

        var response = await client.PostAsJsonAsync(
            "/api/sessions",
            new
            {
                hostId = HostId,
                title = "Another Game Night",
                startsAt = "2027-08-20T19:00:00",
                place = "Clubhouse",
                capacity = 8
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var dto = await response.Content.ReadFromJsonAsync<SessionDto>(
            JsonOptions);

        Assert.NotNull(dto);
        Assert.Equal(SecondHostId, dto.HostId);
    }

    [Theory]
    [InlineData("""{"title":"","startsAt":"2027-08-20T19:00:00","place":"Clubhouse","capacity":8}""")]
    [InlineData("""{"title":"Game Night","startsAt":"2027-08-20T19:00:00","place":"","capacity":8}""")]
    [InlineData("""{"title":"Game Night","startsAt":"2027-08-20T19:00:00","place":"Clubhouse","capacity":0}""")]
    [InlineData("""{"title":"Game Night","startsAt":"2027-08-20T19:00:00","place":"Clubhouse","capacity":-1}""")]
    public async Task Create_session_with_invalid_data_returns_400(string body)
    {
        await using var factory = new TestApiFactory();
        await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PostAsync(
            "/api/sessions",
            new StringContent(
                body,
                System.Text.Encoding.UTF8,
                "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        Assert.Equal(
            1,
            await factory.QueryAsync(db =>
                db.GameSessions.CountAsync()));
    }

    // ---------- Update ----------

    [Fact]
    public async Task Host_can_update_own_session()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}",
            new
            {
                title = "Updated Game Night",
                startsAt = "2027-08-20T20:00:00",
                place = "New Clubhouse",
                capacity = 15
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var dto = await response.Content.ReadFromJsonAsync<SessionDto>(
            JsonOptions);

        Assert.NotNull(dto);
        Assert.Equal("Updated Game Night", dto.Title);
        Assert.Equal("New Clubhouse", dto.Place);
        Assert.Equal(15, dto.Capacity);

        var stored = await LoadSessionAsync(factory, scenario.Session.Id);

        Assert.Equal("Updated Game Night", stored.Title);
        Assert.Equal("New Clubhouse", stored.Place);
        Assert.Equal(15, stored.Capacity);
        Assert.Equal(HostId, stored.HostId);
    }

    [Theory]
    [InlineData(SecondHostId)]
    [InlineData(ThirdMemberId)]
    [InlineData(CommitteeId)]
    public async Task Non_host_cannot_update_session(string callerId)
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(callerId);

        var response = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}",
            new
            {
                title = "Hacked Game Night",
                startsAt = "2027-08-20T20:00:00",
                place = "Different Place",
                capacity = 20
            });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var stored = await LoadSessionAsync(factory, scenario.Session.Id);

        Assert.Equal("Board Game Night", stored.Title);
        Assert.Equal("Clubhouse", stored.Place);
        Assert.Equal(10, stored.Capacity);
    }

    [Fact]
    public async Task Update_unknown_session_returns_404()
    {
        await using var factory = new TestApiFactory();
        await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PutAsJsonAsync(
            "/api/sessions/9999",
            new
            {
                title = "Updated",
                startsAt = "2027-08-20T20:00:00",
                place = "Clubhouse",
                capacity = 10
            });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("""{"title":"","startsAt":"2027-08-20T20:00:00","place":"Clubhouse","capacity":10}""")]
    [InlineData("""{"title":"Updated","startsAt":"2027-08-20T20:00:00","place":"","capacity":10}""")]
    [InlineData("""{"title":"Updated","startsAt":"2027-08-20T20:00:00","place":"Clubhouse","capacity":0}""")]
    public async Task Update_session_with_invalid_data_returns_400(string body)
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PutAsync(
            $"/api/sessions/{scenario.Session.Id}",
            new StringContent(
                body,
                System.Text.Encoding.UTF8,
                "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var stored = await LoadSessionAsync(factory, scenario.Session.Id);

        Assert.Equal("Board Game Night", stored.Title);
    }

    // ---------- Cancel ----------

    [Fact]
    public async Task Host_can_cancel_own_session()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PostAsync(
            $"/api/sessions/{scenario.Session.Id}/cancel",
            null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var stored = await LoadSessionAsync(factory, scenario.Session.Id);

        Assert.True(stored.IsCancelled);
    }

    [Fact]
    public async Task Committee_member_can_cancel_session()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(CommitteeId);

        var response = await client.PostAsync(
            $"/api/sessions/{scenario.Session.Id}/cancel",
            null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var stored = await LoadSessionAsync(factory, scenario.Session.Id);

        Assert.True(stored.IsCancelled);
    }

    [Theory]
    [InlineData(SecondHostId)]
    [InlineData(ThirdMemberId)]
    public async Task Non_host_and_non_committee_cannot_cancel_session(
        string callerId)
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(callerId);

        var response = await client.PostAsync(
            $"/api/sessions/{scenario.Session.Id}/cancel",
            null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var stored = await LoadSessionAsync(factory, scenario.Session.Id);

        Assert.False(stored.IsCancelled);
    }

    [Fact]
    public async Task Cancel_unknown_session_returns_404()
    {
        await using var factory = new TestApiFactory();
        await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PostAsync(
            "/api/sessions/9999/cancel",
            null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Already_cancelled_session_cannot_be_cancelled_again()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        await factory.SeedAsync(async db =>
        {
            var session = await db.GameSessions.SingleAsync(
                s => s.Id == scenario.Session.Id);

            session.IsCancelled = true;
        });

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PostAsync(
            $"/api/sessions/{scenario.Session.Id}/cancel",
            null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}