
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
    private const string FourthMemberId = "m5";

    private sealed record Scenario(
        GameSession Session,
        Member Host,
        Member SecondHost,
        Member ThirdMember,
        Member Committee,
        Member FourthMember);

    private static async Task<Scenario> SeedScenarioAsync(
        TestApiFactory factory,
        int capacity = 10)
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

        var fourthMember = new Member
        {
            Id = FourthMemberId,
            UserName = "emma",
            Email = "emma@gameshelf.test"
        };

        var session = new GameSession
        {
            HostId = HostId,
            Title = "Board Game Night",
            StartsAt = new DateTime(2027, 7, 15, 19, 0, 0),
            Place = "Clubhouse",
            Capacity = capacity,
            IsCancelled = false
        };

        await factory.SeedAsync(async db =>
        {
            db.Users.AddRange(
                host,
                secondHost,
                thirdMember,
                committee,
                fourthMember);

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
            committee,
            fourthMember);
    }

    private static Task<GameSession> LoadSessionAsync(
        TestApiFactory factory,
        int id)
    {
        return factory.QueryAsync(db =>
            db.GameSessions.AsNoTracking()
                .SingleAsync(s => s.Id == id));
    }

    private static Task<List<Signup>> LoadSignupsAsync(
        TestApiFactory factory,
        int sessionId)
    {
        return factory.QueryAsync(db =>
            db.Signups.AsNoTracking()
                .Where(s => s.SessionId == sessionId)
                .OrderBy(s => s.CreatedAt)
                .ThenBy(s => s.Id)
                .ToListAsync());
    }

    private static async Task<int> SeedGameAsync(
        TestApiFactory factory,
        string title = "Catan",
        int minPlayers = 3,
        int maxPlayers = 4)
    {
        var game = new Game
        {
            Title = title,
            Publisher = "Test Publisher",
            ReleaseYear = 2020,
            Category = "Strategy",
            MinPlayers = minPlayers,
            MaxPlayers = maxPlayers,
            PlayingTimeMinutes = 60
        };

        await factory.SeedAsync(db =>
        {
            db.Games.Add(game);
            return Task.CompletedTask;
        });

        return game.Id;
    }

    private static async Task SeedSignupAsync(
        TestApiFactory factory,
        int sessionId,
        string memberId,
        bool confirmed,
        DateTime createdAt,
        int? broughtGameId = null)
    {
        await factory.SeedAsync(db =>
        {
            db.Signups.Add(new Signup
            {
                SessionId = sessionId,
                MemberId = memberId,
                IsConfirmed = confirmed,
                CreatedAt = createdAt,
                BroughtGameId = broughtGameId
            });

            return Task.CompletedTask;
        });
    }

    private static async Task SeedSignupsAsync(
        TestApiFactory factory,
        int sessionId,
        params (string MemberId, bool IsConfirmed, DateTime CreatedAt)[] signups)
    {
        await factory.SeedAsync(db =>
        {
            db.Signups.AddRange(signups.Select(s => new Signup
            {
                SessionId = sessionId,
                MemberId = s.MemberId,
                IsConfirmed = s.IsConfirmed,
                CreatedAt = s.CreatedAt
            }));

            return Task.CompletedTask;
        });
    }

    private static async Task<SessionSignupsDto?> GetSignupsAsync(
        HttpClient client,
        int sessionId)
    {
        return await client.GetFromJsonAsync<SessionSignupsDto>(
            $"/api/sessions/{sessionId}/signups",
            JsonOptions);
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
            await client.PutAsync("/api/sessions/1/cancel", null),
            await client.GetAsync("/api/sessions/1/signups"),
            await client.PostAsync("/api/sessions/1/signup", null),
            await client.DeleteAsync("/api/sessions/1/signup"),
            await client.PutAsJsonAsync(
                "/api/sessions/1/host",
                new { memberId = SecondHostId }),
            await client.PutAsJsonAsync(
                "/api/sessions/1/signup/game",
                new { gameId = 1 })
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
                title = "Hacked",
                startsAt = "2027-08-20T20:00:00",
                place = "Different Place",
                capacity = 20
            });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var stored = await LoadSessionAsync(factory, scenario.Session.Id);

        Assert.Equal("Board Game Night", stored.Title);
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

    [Fact]
    public async Task Lowering_capacity_moves_latest_confirmed_to_waiting_list()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory, capacity: 3);

        await SeedSignupsAsync(
            factory,
            scenario.Session.Id,
            (HostId, true, new DateTime(2026, 6, 1)),
            (SecondHostId, true, new DateTime(2026, 6, 1)),
            (ThirdMemberId, true, new DateTime(2026, 6, 1)));

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}",
            new
            {
                title = "Board Game Night",
                startsAt = "2027-08-20T20:00:00",
                place = "Clubhouse",
                capacity = 2
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var signups = await GetSignupsAsync(client, scenario.Session.Id);

        Assert.NotNull(signups);
        Assert.Equal(2, signups.ConfirmedCount);
        Assert.Equal(1, signups.WaitingCount);

        Assert.True(signups.Signups.Single(s =>
            s.MemberId == HostId).IsConfirmed);

        Assert.True(signups.Signups.Single(s =>
            s.MemberId == SecondHostId).IsConfirmed);

        Assert.False(signups.Signups.Single(s =>
            s.MemberId == ThirdMemberId).IsConfirmed);
    }
        // ---------- Cancel ----------

    [Fact]
    public async Task Host_can_cancel_own_session()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PutAsync(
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

        var response = await client.PutAsync(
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

        var response = await client.PutAsync(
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

        var response = await client.PutAsync(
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

        var response = await client.PutAsync(
            $"/api/sessions/{scenario.Session.Id}/cancel",
            null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ---------- Signup ----------

    [Fact]
    public async Task Member_can_signup_for_session()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(SecondHostId);

        var response = await client.PostAsync(
            $"/api/sessions/{scenario.Session.Id}/signup",
            null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var signups = await GetSignupsAsync(client, scenario.Session.Id);

        Assert.NotNull(signups);
        Assert.Single(signups.Signups);
        Assert.True(signups.Signups[0].IsConfirmed);
    }

    [Fact]
    public async Task Signup_when_session_is_full_adds_member_to_waiting_list()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        await factory.SeedAsync(async db =>
        {
            var session = await db.GameSessions.FindAsync(
                scenario.Session.Id);

            Assert.NotNull(session);
            session.Capacity = 1;
        });

        await SeedSignupsAsync(
            factory,
            scenario.Session.Id,
            (HostId, true, new DateTime(2026, 6, 1)));

        var client = factory.CreateAuthenticatedClient(SecondHostId);

        var response = await client.PostAsync(
            $"/api/sessions/{scenario.Session.Id}/signup",
            null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var signups = await GetSignupsAsync(client, scenario.Session.Id);

        Assert.NotNull(signups);
        Assert.Equal(1, signups.ConfirmedCount);
        Assert.Equal(1, signups.WaitingCount);

        Assert.Contains(
            signups.Signups,
            s => s.MemberId == SecondHostId && !s.IsConfirmed);
    }

    [Fact]
    public async Task Member_cannot_signup_twice()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(SecondHostId);

        await client.PostAsync(
            $"/api/sessions/{scenario.Session.Id}/signup",
            null);

        var response = await client.PostAsync(
            $"/api/sessions/{scenario.Session.Id}/signup",
            null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Member_cannot_signup_for_cancelled_session()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        await factory.SeedAsync(async db =>
        {
            var session = await db.GameSessions.FindAsync(
                scenario.Session.Id);

            Assert.NotNull(session);
            session.IsCancelled = true;
        });

        var client = factory.CreateAuthenticatedClient(SecondHostId);

        var response = await client.PostAsync(
            $"/api/sessions/{scenario.Session.Id}/signup",
            null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task First_members_get_confirmed_signups()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory, capacity: 2);

        var client = factory.CreateAuthenticatedClient(HostId);

        var first = await client.PostAsync(
            $"/api/sessions/{scenario.Session.Id}/signup",
            null);

        var second = await factory.CreateAuthenticatedClient(SecondHostId)
            .PostAsync(
                $"/api/sessions/{scenario.Session.Id}/signup",
                null);

        var third = await factory.CreateAuthenticatedClient(ThirdMemberId)
            .PostAsync(
                $"/api/sessions/{scenario.Session.Id}/signup",
                null);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(HttpStatusCode.Created, third.StatusCode);

        var signups = await GetSignupsAsync(client, scenario.Session.Id);

        Assert.NotNull(signups);
        Assert.Equal(2, signups.ConfirmedCount);
        Assert.Equal(1, signups.WaitingCount);
    }

    [Fact]
    public async Task Duplicate_signup_returns_conflict()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(HostId);

        await client.PostAsync(
            $"/api/sessions/{scenario.Session.Id}/signup",
            null);

        var response = await client.PostAsync(
            $"/api/sessions/{scenario.Session.Id}/signup",
            null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Signup_for_cancelled_session_returns_conflict()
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
            $"/api/sessions/{scenario.Session.Id}/signup",
            null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Signup_unknown_session_returns_404()
    {
        await using var factory = new TestApiFactory();

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PostAsync(
            "/api/sessions/9999/signup",
            null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Unsignup ----------

    [Fact]
    public async Task Unsignup_promotes_first_waiting_member()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory, capacity: 2);

        // Insert the later waiting signup first so promotion must follow CreatedAt, not insertion order
        await SeedSignupsAsync(
            factory,
            scenario.Session.Id,
            (HostId, true, new DateTime(2026, 6, 1)),
            (SecondHostId, true, new DateTime(2026, 6, 1)),
            (ThirdMemberId, false, new DateTime(2026, 6, 3)),
            (CommitteeId, false, new DateTime(2026, 6, 2)));

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.DeleteAsync(
            $"/api/sessions/{scenario.Session.Id}/signup");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var signups = await GetSignupsAsync(client, scenario.Session.Id);

        Assert.NotNull(signups);
        Assert.Equal(2, signups.ConfirmedCount);
        Assert.Equal(1, signups.WaitingCount);

        Assert.True(signups.Signups.Single(s =>
            s.MemberId == CommitteeId).IsConfirmed);

        Assert.False(signups.Signups.Single(s =>
            s.MemberId == ThirdMemberId).IsConfirmed);
    }

    [Fact]
    public async Task Unsignup_waiting_member_does_not_promote_anyone()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory, capacity: 1);

        await SeedSignupsAsync(
            factory,
            scenario.Session.Id,
            (HostId, true, new DateTime(2026, 6, 1)),
            (SecondHostId, false, new DateTime(2026, 6, 1)),
            (ThirdMemberId, false, new DateTime(2026, 6, 1)));

        var client = factory.CreateAuthenticatedClient(SecondHostId);

        var response = await client.DeleteAsync(
            $"/api/sessions/{scenario.Session.Id}/signup");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var signups = await GetSignupsAsync(client, scenario.Session.Id);

        Assert.NotNull(signups);
        Assert.Equal(1, signups.ConfirmedCount);
        Assert.Equal(1, signups.WaitingCount);
    }

    [Fact]
    public async Task Unsignup_unknown_member_returns_404()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        var client = factory.CreateAuthenticatedClient(ThirdMemberId);

        var response = await client.DeleteAsync(
            $"/api/sessions/{scenario.Session.Id}/signup");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
    
    // ---------- Host transfer ----------

    [Fact]
    public async Task Host_can_transfer_host_to_confirmed_member()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        await SeedSignupsAsync(
            factory,
            scenario.Session.Id,
            (SecondHostId, true, new DateTime(2026, 6, 1)));

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}/host",
            new
            {
                memberId = SecondHostId
            });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var stored = await LoadSessionAsync(factory, scenario.Session.Id);

        Assert.Equal(SecondHostId, stored.HostId);
    }

    [Fact]
    public async Task Host_cannot_transfer_host_to_waiting_member()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        await SeedSignupsAsync(
            factory,
            scenario.Session.Id,
            (SecondHostId, false, new DateTime(2026, 6, 1)));

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}/host",
            new
            {
                memberId = SecondHostId
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var stored = await LoadSessionAsync(factory, scenario.Session.Id);

        Assert.Equal(HostId, stored.HostId);
    }

    [Fact]
    public async Task Non_host_cannot_transfer_host()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        await SeedSignupsAsync(
            factory,
            scenario.Session.Id,
            (ThirdMemberId, true, new DateTime(2026, 6, 1)));

        var client = factory.CreateAuthenticatedClient(SecondHostId);

        var response = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}/host",
            new
            {
                memberId = ThirdMemberId
            });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---------- Capacity and waiting list ----------

    [Fact]
    public async Task Reducing_capacity_moves_latest_confirmed_members_to_waiting_list()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        await SeedSignupsAsync(
            factory,
            scenario.Session.Id,
            (HostId, true, new DateTime(2026, 6, 1)),
            (SecondHostId, true, new DateTime(2026, 6, 2)),
            (ThirdMemberId, true, new DateTime(2026, 6, 3)),
            (CommitteeId, true, new DateTime(2026, 6, 4)));

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}",
            new
            {
                title = "Board Game Night",
                startsAt = "2027-08-20T20:00:00",
                place = "Clubhouse",
                capacity = 2
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var signups = await GetSignupsAsync(client, scenario.Session.Id);

        Assert.NotNull(signups);
        Assert.Equal(2, signups.ConfirmedCount);
        Assert.Equal(2, signups.WaitingCount);

        Assert.Contains(
            signups.Signups,
            s => s.MemberId == HostId && s.IsConfirmed);

        Assert.Contains(
            signups.Signups,
            s => s.MemberId == SecondHostId && s.IsConfirmed);

        Assert.Contains(
            signups.Signups,
            s => s.MemberId == ThirdMemberId && !s.IsConfirmed);

        Assert.Contains(
            signups.Signups,
            s => s.MemberId == CommitteeId && !s.IsConfirmed);
    }

    [Fact]
    public async Task Increasing_capacity_promotes_waiting_members_in_order()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        await factory.SeedAsync(async db =>
        {
            var session = await db.GameSessions.FindAsync(scenario.Session.Id);
            Assert.NotNull(session);
            session.Capacity = 1;
        });

        // Insert the later waiting signup first so promotion must follow CreatedAt, not insertion order
        await SeedSignupsAsync(
            factory,
            scenario.Session.Id,
            (HostId, true, new DateTime(2026, 6, 1)),
            (SecondHostId, false, new DateTime(2026, 6, 3)),
            (ThirdMemberId, false, new DateTime(2026, 6, 2)));

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}",
            new
            {
                title = "Board Game Night",
                startsAt = "2027-08-20T20:00:00",
                place = "Clubhouse",
                capacity = 2
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var signups = await GetSignupsAsync(client, scenario.Session.Id);

        Assert.NotNull(signups);
        Assert.Equal(2, signups.ConfirmedCount);
        Assert.Equal(1, signups.WaitingCount);

        Assert.Equal(
            [HostId, ThirdMemberId, SecondHostId],
            signups.Signups.Select(s => s.MemberId).ToArray());

        Assert.True(signups.Signups.Single(s => s.MemberId == HostId).IsConfirmed);
        Assert.True(signups.Signups.Single(s => s.MemberId == ThirdMemberId).IsConfirmed);
        Assert.False(signups.Signups.Single(s => s.MemberId == SecondHostId).IsConfirmed);
    }
    // ---------- Brought game ----------

    [Fact]
    public async Task Member_can_set_brought_game_and_fit_is_calculated()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory, capacity: 4);

        await SeedSignupsAsync(
            factory,
            scenario.Session.Id,
            (HostId, true, new DateTime(2026, 6, 1)),
            (SecondHostId, true, new DateTime(2026, 6, 1)));

        var gameId = await SeedGameAsync(
            factory,
            minPlayers: 2,
            maxPlayers: 4);

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}/signup/game",
            new { gameId });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var dto = await response.Content.ReadFromJsonAsync<SignupDto>(
            JsonOptions);

        Assert.NotNull(dto);
        Assert.Equal(gameId, dto.BroughtGameId);
        Assert.True(dto.BroughtGameFits);
    }

    [Fact]
    public async Task Brought_game_does_not_fit_when_confirmed_count_is_too_low()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory, capacity: 4);

        await SeedSignupsAsync(
            factory,
            scenario.Session.Id,
            (HostId, true, new DateTime(2026, 6, 1)));

        var gameId = await SeedGameAsync(
            factory,
            minPlayers: 3,
            maxPlayers: 4);

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}/signup/game",
            new { gameId });

        var dto = await response.Content.ReadFromJsonAsync<SignupDto>(
            JsonOptions);

        Assert.NotNull(dto);
        Assert.False(dto.BroughtGameFits);
    }

    [Fact]
    public async Task Member_can_remove_brought_game()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        await SeedSignupsAsync(
            factory,
            scenario.Session.Id,
            (HostId, true, new DateTime(2026, 6, 1)));

        var gameId = await SeedGameAsync(factory);

        var client = factory.CreateAuthenticatedClient(HostId);

        await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}/signup/game",
            new { gameId });

        var response = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}/signup/game",
            new { gameId = (int?)null });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var dto = await response.Content.ReadFromJsonAsync<SignupDto>(
            JsonOptions);

        Assert.NotNull(dto);
        Assert.Null(dto.BroughtGameId);
        Assert.Null(dto.BroughtGameFits);
    }

    [Fact]
    public async Task Setting_unknown_game_returns_404()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        await SeedSignupsAsync(
            factory,
            scenario.Session.Id,
            (HostId, true, new DateTime(2026, 6, 1)));

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}/signup/game",
            new { gameId = 9999 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Member_must_be_signed_up_to_set_brought_game()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        var gameId = await SeedGameAsync(factory);

        var client = factory.CreateAuthenticatedClient(HostId);

        var response = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}/signup/game",
            new { gameId });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Additional core-rule edge cases ----------

    [Fact]
    public async Task Cancelled_session_rejects_update_and_host_transfer()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);

        await factory.SeedAsync(async db =>
        {
            var session = await db.GameSessions.SingleAsync(s => s.Id == scenario.Session.Id);
            session.IsCancelled = true;
        });

        await SeedSignupsAsync(
            factory,
            scenario.Session.Id,
            (SecondHostId, true, new DateTime(2026, 6, 1)));

        var client = factory.CreateAuthenticatedClient(HostId);

        var updateResponse = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}",
            new
            {
                title = "Updated Night",
                startsAt = "2027-08-20T20:00:00",
                place = "Clubhouse",
                capacity = 10
            });

        var transferResponse = await client.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}/host",
            new { memberId = SecondHostId });

        Assert.Equal(HttpStatusCode.Conflict, updateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, transferResponse.StatusCode);
        Assert.Equal(HostId, (await LoadSessionAsync(factory, scenario.Session.Id)).HostId);
    }

    [Fact]
    public async Task Re_signup_after_unsignup_joins_back_of_waiting_list()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory, capacity: 1);

        var hostClient = factory.CreateAuthenticatedClient(HostId);
        var secondClient = factory.CreateAuthenticatedClient(SecondHostId);

        Assert.Equal(HttpStatusCode.Created, (await hostClient.PostAsync($"/api/sessions/{scenario.Session.Id}/signup", null)).StatusCode);
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.Created, (await secondClient.PostAsync($"/api/sessions/{scenario.Session.Id}/signup", null)).StatusCode);

        // Host leaves -> second member gets the confirmed spot
        Assert.Equal(HttpStatusCode.NoContent, (await hostClient.DeleteAsync($"/api/sessions/{scenario.Session.Id}/signup")).StatusCode);

        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var reSignup = await hostClient.PostAsync($"/api/sessions/{scenario.Session.Id}/signup", null);
        Assert.Equal(HttpStatusCode.Created, reSignup.StatusCode);

        var signups = await GetSignupsAsync(hostClient, scenario.Session.Id);
        Assert.NotNull(signups);
        Assert.Equal(1, signups.ConfirmedCount);
        Assert.Equal(1, signups.WaitingCount);
        Assert.Equal([SecondHostId, HostId], signups.Signups.Select(s => s.MemberId).ToArray());
        Assert.True(signups.Signups[0].IsConfirmed);
        Assert.False(signups.Signups[1].IsConfirmed);
    }

    [Fact]
    public async Task Brought_game_fit_updates_when_confirmed_count_changes()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory, capacity: 4);
        var gameId = await SeedGameAsync(factory, minPlayers: 2, maxPlayers: 3);

        var hostClient = factory.CreateAuthenticatedClient(HostId);
        var secondClient = factory.CreateAuthenticatedClient(SecondHostId);
        var thirdClient = factory.CreateAuthenticatedClient(ThirdMemberId);
        var fourthClient = factory.CreateAuthenticatedClient(FourthMemberId);

        await hostClient.PostAsync($"/api/sessions/{scenario.Session.Id}/signup", null);
        var setGame = await hostClient.PutAsJsonAsync(
            $"/api/sessions/{scenario.Session.Id}/signup/game",
            new { gameId });
        Assert.Equal(HttpStatusCode.OK, setGame.StatusCode);
        Assert.False((await setGame.Content.ReadFromJsonAsync<SignupDto>(JsonOptions))!.BroughtGameFits);

        async Task<bool?> GetHostGameFitsAsync()
        {
            var signups = await GetSignupsAsync(hostClient, scenario.Session.Id);
            return signups!.Signups.Single(s => s.MemberId == HostId).BroughtGameFits;
        }

        await secondClient.PostAsync($"/api/sessions/{scenario.Session.Id}/signup", null);
        Assert.True(await GetHostGameFitsAsync());

        await thirdClient.PostAsync($"/api/sessions/{scenario.Session.Id}/signup", null);
        Assert.True(await GetHostGameFitsAsync());

        await fourthClient.PostAsync($"/api/sessions/{scenario.Session.Id}/signup", null);
        Assert.False(await GetHostGameFitsAsync());

        await fourthClient.DeleteAsync($"/api/sessions/{scenario.Session.Id}/signup");
        Assert.True(await GetHostGameFitsAsync());

        await thirdClient.DeleteAsync($"/api/sessions/{scenario.Session.Id}/signup");
        await secondClient.DeleteAsync($"/api/sessions/{scenario.Session.Id}/signup");
        Assert.False(await GetHostGameFitsAsync());
    }
}
