using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameShelf.Server.Features.Lending;
using GameShelf.Server.Models;
using GameShelf.Server.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using static GameShelf.Server.Tests.Infrastructure.TestApi;

namespace GameShelf.Server.Tests.Features;

public class LendingTests
{
    private const string Owner = "owner";
    private const string Borrower = "borrower";
    private const string Other = "other";
    private const string Outsider = "outsider";

    private const string BoxNotListed = "Deze doos staat niet op de uitleenlijst.";
    private const string ApprovedAwaitingLoan = "Er is al een aanvraag goedgekeurd die nog geen lening is.";

    private static readonly DateOnly Today = TestApiFactory.StartDate;

    private static Box NewBox(string ownerId, Game game, string condition = "Compleet") =>
        new() { OwnerId = ownerId, Game = game, Condition = condition };

    private static LoanRequest NewRequest(
        Box box,
        string requesterId,
        LoanRequestStatus status = LoanRequestStatus.Pending,
        DateOnly? createdOn = null) =>
        new() { Box = box, RequesterId = requesterId, Status = status, CreatedOn = createdOn ?? Today };

    private static Loan NewLoan(Box box, string borrowerId, LoanRequest? request = null, DateOnly? returnedOn = null) =>
        new()
        {
            Box = box,
            BorrowerId = borrowerId,
            LoanRequest = request,
            StartDate = Today.AddDays(-14),
            ReturnDate = Today.AddDays(14),
            ReturnedOn = returnedOn,
        };

    private static async Task SeedMembersAsync(TestApiFactory factory) =>
        await factory.SeedAsync(db =>
        {
            foreach (var id in new[] { Owner, Borrower, Other, Outsider })
                db.Users.Add(new Member { Id = id, UserName = id, Email = $"{id}@gameshelf.test" });
            return Task.CompletedTask;
        });

    private static StringContent Json(object body) =>
        new(JsonSerializer.Serialize(body, JsonOptions), Encoding.UTF8, "application/json");

    private static async Task<List<LoanRequest>> LoadRequestsAsync(TestApiFactory factory) =>
        await factory.QueryAsync(db => db.LoanRequests.AsNoTracking().OrderBy(request => request.Id).ToListAsync());

    // ----- Authentication -----

    [Theory]
    [InlineData("GET", "/api/boxes")]
    [InlineData("POST", "/api/boxes")]
    [InlineData("PUT", "/api/boxes/1")]
    [InlineData("DELETE", "/api/boxes/1")]
    [InlineData("GET", "/api/requests")]
    [InlineData("POST", "/api/boxes/1/requests")]
    [InlineData("POST", "/api/requests/1/approve")]
    [InlineData("POST", "/api/requests/1/reject")]
    public async Task Every_endpoint_requires_authentication(string method, string url)
    {
        await using var factory = new TestApiFactory();
        var client = factory.CreateClient();

        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method is "POST" or "PUT")
            request.Content = Json(new { });

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Log in om verder te gaan.", await ReadErrorAsync(response));
    }

    // ----- Offer a box -----

    [Fact]
    public async Task Offering_a_box_works_without_the_game_in_the_collection_and_trims_the_condition()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var game = NewGame("Wingspan");
        await factory.SeedAsync(db => { db.Games.Add(game); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsJsonAsync("/api/boxes", new { gameId = game.Id, condition = "  Als nieuw  " }, JsonOptions);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(response.Headers.Location);
        var box = await response.Content.ReadFromJsonAsync<BoxDto>(JsonOptions);
        Assert.NotNull(box);
        Assert.Equal(Owner, box.OwnerId);
        Assert.Equal("Als nieuw", box.Condition);
        Assert.False(box.IsOnLoan);
        Assert.Equal("Wingspan", box.Game.Title);
        Assert.Equal(game.Id, box.Game.Id);

        var stored = await factory.QueryAsync(db => db.Boxes.AsNoTracking().SingleAsync());
        Assert.Equal("Als nieuw", stored.Condition);
        Assert.False(stored.IsRemoved);
        Assert.Equal(0, await factory.QueryAsync(db => db.CollectionRecords.CountAsync()));
    }

    [Fact]
    public async Task Offering_a_box_accepts_exactly_500_characters_after_trimming()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var game = NewGame("Wingspan");
        await factory.SeedAsync(db => { db.Games.Add(game); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);
        var condition = new string('a', LendingService.MaxConditionLength);

        var response = await client.PostAsJsonAsync("/api/boxes", new { gameId = game.Id, condition = $"  {condition}  " }, JsonOptions);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var box = await response.Content.ReadFromJsonAsync<BoxDto>(JsonOptions);
        Assert.Equal(condition, box!.Condition);
    }

    [Fact]
    public async Task Offering_a_box_rejects_a_condition_over_500_characters_after_trimming()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var game = NewGame("Wingspan");
        await factory.SeedAsync(db => { db.Games.Add(game); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsJsonAsync(
            "/api/boxes",
            new { gameId = game.Id, condition = $" {new string('a', LendingService.MaxConditionLength + 1)} " },
            JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Maximaal 500 tekens", await ReadErrorAsync(response));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Offering_a_box_rejects_an_empty_condition(string condition)
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var game = NewGame("Wingspan");
        await factory.SeedAsync(db => { db.Games.Add(game); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsJsonAsync("/api/boxes", new { gameId = game.Id, condition }, JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Beschrijf de staat van de doos", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Offering_a_box_rejects_a_missing_condition()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var game = NewGame("Wingspan");
        await factory.SeedAsync(db => { db.Games.Add(game); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsJsonAsync("/api/boxes", new { gameId = game.Id }, JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Beschrijf de staat van de doos", await ReadErrorAsync(response));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task Offering_a_box_rejects_a_missing_or_non_positive_game_id(int? gameId)
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var client = factory.CreateAuthenticatedClient(Owner);

        // The game check comes first: the empty condition is not reported
        var response = await client.PostAsJsonAsync("/api/boxes", new { gameId, condition = "" }, JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Kies een game", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Offering_a_box_without_a_game_id_property_is_rejected()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsJsonAsync("/api/boxes", new { condition = "Compleet" }, JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Kies een game", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Offering_a_box_with_an_unknown_game_returns_404_after_condition_validation()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var client = factory.CreateAuthenticatedClient(Owner);

        var invalidCondition = await client.PostAsJsonAsync("/api/boxes", new { gameId = 9999, condition = " " }, JsonOptions);
        var unknownGame = await client.PostAsJsonAsync("/api/boxes", new { gameId = 9999, condition = "Compleet" }, JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, invalidCondition.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownGame.StatusCode);
        Assert.Equal("Deze game staat niet in de catalogus.", await ReadErrorAsync(unknownGame));
        Assert.Equal(0, await factory.QueryAsync(db => db.Boxes.CountAsync()));
    }

    // ----- List boxes -----

    [Fact]
    public async Task Any_member_sees_the_lending_list_ordered_by_title_then_id()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var wingspan = NewGame("Wingspan");
        var azul = NewGame("Azul");
        var wingspanFirst = NewBox(Owner, wingspan);
        var azulBox = NewBox(Borrower, azul);
        var wingspanSecond = NewBox(Other, wingspan);
        await factory.SeedAsync(db =>
        {
            db.Boxes.AddRange(wingspanFirst, azulBox, wingspanSecond);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(Outsider);

        var response = await client.GetAsync("/api/boxes");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var boxes = await response.Content.ReadFromJsonAsync<List<BoxDto>>(JsonOptions);
        Assert.Equal([azulBox.Id, wingspanFirst.Id, wingspanSecond.Id], boxes!.Select(box => box.Id).ToArray());
        Assert.Equal(["Azul", "Wingspan", "Wingspan"], boxes!.Select(box => box.Game.Title).ToArray());
    }

    [Fact]
    public async Task Is_on_loan_is_true_only_for_active_loans()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var game = NewGame("Wingspan");
        var activeLoanBox = NewBox(Owner, game);
        var returnedLoanBox = NewBox(Owner, game);
        var noLoanBox = NewBox(Owner, game);
        await factory.SeedAsync(db =>
        {
            db.Loans.Add(NewLoan(activeLoanBox, Borrower));
            db.Loans.Add(NewLoan(returnedLoanBox, Borrower, returnedOn: Today.AddDays(-1)));
            db.Boxes.Add(noLoanBox);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(Borrower);

        var boxes = await client.GetFromJsonAsync<List<BoxDto>>("/api/boxes", JsonOptions);

        Assert.True(boxes!.Single(box => box.Id == activeLoanBox.Id).IsOnLoan);
        Assert.False(boxes!.Single(box => box.Id == returnedLoanBox.Id).IsOnLoan);
        Assert.False(boxes!.Single(box => box.Id == noLoanBox.Id).IsOnLoan);
    }

    [Fact]
    public async Task A_box_with_an_active_loan_next_to_a_returned_one_is_on_loan()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db =>
        {
            db.Loans.Add(NewLoan(box, Borrower, returnedOn: Today.AddDays(-20)));
            db.Loans.Add(NewLoan(box, Other));
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(Borrower);

        var boxes = await client.GetFromJsonAsync<List<BoxDto>>("/api/boxes", JsonOptions);

        Assert.True(Assert.Single(boxes!).IsOnLoan);
    }

    [Fact]
    public async Task Removed_boxes_are_not_listed()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var game = NewGame("Wingspan");
        var listed = NewBox(Owner, game);
        var removed = NewBox(Owner, game);
        removed.IsRemoved = true;
        await factory.SeedAsync(db =>
        {
            db.Boxes.AddRange(listed, removed);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(Owner);

        var boxes = await client.GetFromJsonAsync<List<BoxDto>>("/api/boxes", JsonOptions);

        Assert.Equal(listed.Id, Assert.Single(boxes!).Id);
    }

    // ----- Update a box -----

    [Fact]
    public async Task Owner_updates_the_condition_trimmed()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db => { db.Boxes.Add(box); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PutAsJsonAsync($"/api/boxes/{box.Id}", new { condition = "  Hoekje beschadigd " }, JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<BoxDto>(JsonOptions);
        Assert.Equal("Hoekje beschadigd", dto!.Condition);
        Assert.False(dto.IsOnLoan);
        Assert.Equal("Wingspan", dto.Game.Title);
        var stored = await factory.QueryAsync(db => db.Boxes.AsNoTracking().SingleAsync());
        Assert.Equal("Hoekje beschadigd", stored.Condition);
    }

    [Fact]
    public async Task Updating_a_missing_or_removed_box_returns_404()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var removed = NewBox(Owner, NewGame("Wingspan"));
        removed.IsRemoved = true;
        await factory.SeedAsync(db => { db.Boxes.Add(removed); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var missing = await client.PutAsJsonAsync("/api/boxes/9999", new { condition = "" }, JsonOptions);
        var gone = await client.PutAsJsonAsync($"/api/boxes/{removed.Id}", new { condition = "Compleet" }, JsonOptions);

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(BoxNotListed, await ReadErrorAsync(missing));
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task Updating_someone_elses_box_returns_403_before_validation()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db => { db.Boxes.Add(box); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Borrower);

        var response = await client.PutAsJsonAsync($"/api/boxes/{box.Id}", new { condition = "" }, JsonOptions);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Je kunt alleen je eigen dozen aanpassen.", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Updating_a_box_on_loan_returns_409_before_validation()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db => { db.Loans.Add(NewLoan(box, Borrower)); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PutAsJsonAsync($"/api/boxes/{box.Id}", new { condition = "" }, JsonOptions);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Deze doos is uitgeleend en kan pas worden aangepast als hij terug is.", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Updating_a_box_that_was_returned_is_allowed()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db =>
        {
            db.Loans.Add(NewLoan(box, Borrower, returnedOn: Today.AddDays(-1)));
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PutAsJsonAsync($"/api/boxes/{box.Id}", new { condition = "Nu met sleeves" }, JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("", "Beschrijf de staat van de doos")]
    [InlineData("   ", "Beschrijf de staat van de doos")]
    [InlineData(null, "Beschrijf de staat van de doos")]
    public async Task Updating_with_an_invalid_condition_returns_400(string? condition, string message)
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"), "Oud");
        await factory.SeedAsync(db => { db.Boxes.Add(box); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PutAsJsonAsync($"/api/boxes/{box.Id}", new { condition }, JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(message, await ReadErrorAsync(response));
        var stored = await factory.QueryAsync(db => db.Boxes.AsNoTracking().SingleAsync());
        Assert.Equal("Oud", stored.Condition);
    }

    [Fact]
    public async Task Updating_with_a_too_long_condition_returns_400()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db => { db.Boxes.Add(box); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PutAsJsonAsync(
            $"/api/boxes/{box.Id}",
            new { condition = new string('a', LendingService.MaxConditionLength + 1) },
            JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Maximaal 500 tekens", await ReadErrorAsync(response));
    }

    // ----- Remove a box (soft delete) -----

    [Fact]
    public async Task Removing_a_box_hides_it_keeps_the_row_and_rejects_pending_requests()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var otherBox = NewBox(Owner, NewGame("Azul"));
        var pending = NewRequest(box, Borrower);
        var otherPending = NewRequest(box, Other);
        var untouched = NewRequest(otherBox, Borrower);
        await factory.SeedAsync(db =>
        {
            db.LoanRequests.AddRange(pending, otherPending, untouched);
            return Task.CompletedTask;
        });
        var ownerClient = factory.CreateAuthenticatedClient(Owner);
        var borrowerClient = factory.CreateAuthenticatedClient(Borrower);

        var response = await ownerClient.DeleteAsync($"/api/boxes/{box.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var boxes = await ownerClient.GetFromJsonAsync<List<BoxDto>>("/api/boxes", JsonOptions);
        Assert.Equal(otherBox.Id, Assert.Single(boxes!).Id);

        var stored = await factory.QueryAsync(db => db.Boxes.AsNoTracking().SingleAsync(candidate => candidate.Id == box.Id));
        Assert.True(stored.IsRemoved);

        var requests = await LoadRequestsAsync(factory);
        Assert.Equal(LoanRequestStatus.Rejected, requests.Single(request => request.Id == pending.Id).Status);
        Assert.Equal(LoanRequestStatus.Rejected, requests.Single(request => request.Id == otherPending.Id).Status);
        Assert.Equal(LoanRequestStatus.Pending, requests.Single(request => request.Id == untouched.Id).Status);

        // The requester still sees the rejected request, with the game and owner of the removed box
        var visible = await borrowerClient.GetFromJsonAsync<List<LoanRequestDto>>("/api/requests", JsonOptions);
        var rejected = visible!.Single(request => request.Id == pending.Id);
        Assert.Equal(LoanRequestStatus.Rejected, rejected.Status);
        Assert.Equal("Wingspan", rejected.Game.Title);
        Assert.Equal(Owner, rejected.OwnerId);
        Assert.True(rejected.IsBoxRemoved);
        Assert.False(visible!.Single(request => request.Id == untouched.Id).IsBoxRemoved);
    }

    [Fact]
    public async Task A_removed_box_answers_404_to_delete_update_and_request()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db => { db.Boxes.Add(box); return Task.CompletedTask; });
        var ownerClient = factory.CreateAuthenticatedClient(Owner);
        var borrowerClient = factory.CreateAuthenticatedClient(Borrower);
        Assert.Equal(HttpStatusCode.NoContent, (await ownerClient.DeleteAsync($"/api/boxes/{box.Id}")).StatusCode);

        var secondDelete = await ownerClient.DeleteAsync($"/api/boxes/{box.Id}");
        var update = await ownerClient.PutAsJsonAsync($"/api/boxes/{box.Id}", new { condition = "Compleet" }, JsonOptions);
        var request = await borrowerClient.PostAsync($"/api/boxes/{box.Id}/requests", null);

        Assert.Equal(HttpStatusCode.NotFound, secondDelete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, request.StatusCode);
        Assert.Equal(BoxNotListed, await ReadErrorAsync(request));
    }

    [Fact]
    public async Task Removing_a_missing_box_returns_404()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.DeleteAsync("/api/boxes/9999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(BoxNotListed, await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Removing_someone_elses_box_returns_403()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db => { db.Boxes.Add(box); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Borrower);

        var response = await client.DeleteAsync($"/api/boxes/{box.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Je kunt alleen je eigen dozen aanpassen.", await ReadErrorAsync(response));
        Assert.False((await factory.QueryAsync(db => db.Boxes.AsNoTracking().SingleAsync())).IsRemoved);
    }

    [Fact]
    public async Task Removing_a_box_on_loan_returns_409()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db => { db.Loans.Add(NewLoan(box, Borrower)); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.DeleteAsync($"/api/boxes/{box.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Deze doos is uitgeleend en kan pas van de lijst als hij terug is.", await ReadErrorAsync(response));
        Assert.False((await factory.QueryAsync(db => db.Boxes.AsNoTracking().SingleAsync())).IsRemoved);
    }

    [Fact]
    public async Task Removing_a_box_with_an_approved_request_awaiting_handover_returns_409()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var approved = NewRequest(box, Borrower, LoanRequestStatus.Approved);
        var pending = NewRequest(box, Other);
        await factory.SeedAsync(db => { db.LoanRequests.AddRange(approved, pending); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.DeleteAsync($"/api/boxes/{box.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ApprovedAwaitingLoan, await ReadErrorAsync(response));
        Assert.False((await factory.QueryAsync(db => db.Boxes.AsNoTracking().SingleAsync())).IsRemoved);
        Assert.Equal(LoanRequestStatus.Pending, (await LoadRequestsAsync(factory)).Single(request => request.Id == pending.Id).Status);
    }

    [Fact]
    public async Task Removing_a_box_with_only_a_returned_loan_succeeds_and_keeps_the_loan()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var approved = NewRequest(box, Borrower, LoanRequestStatus.Approved, Today.AddDays(-15));
        var loan = NewLoan(box, Borrower, approved, Today.AddDays(-1));
        await factory.SeedAsync(db => { db.Loans.Add(loan); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.DeleteAsync($"/api/boxes/{box.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var storedLoan = await factory.QueryAsync(db => db.Loans.AsNoTracking().SingleAsync());
        Assert.Equal(approved.Id, storedLoan.LoanRequestId);
        Assert.Equal(box.Id, storedLoan.BoxId);
        Assert.True((await factory.QueryAsync(db => db.Boxes.AsNoTracking().SingleAsync())).IsRemoved);
    }

    // ----- Requests -----

    [Fact]
    public async Task Requesting_a_box_creates_a_pending_request_dated_by_the_clock()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db => { db.Boxes.Add(box); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Borrower);

        var response = await client.PostAsync($"/api/boxes/{box.Id}/requests", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(response.Headers.Location);
        var dto = await response.Content.ReadFromJsonAsync<LoanRequestDto>(JsonOptions);
        Assert.Equal(box.Id, dto!.BoxId);
        Assert.Equal(Borrower, dto.RequesterId);
        Assert.Equal(LoanRequestStatus.Pending, dto.Status);
        Assert.Equal(Today, dto.CreatedOn);
        var stored = await factory.QueryAsync(db => db.LoanRequests.AsNoTracking().SingleAsync());
        Assert.Equal(dto.Id, stored.Id);
        Assert.Equal(Today, stored.CreatedOn);
    }

    [Fact]
    public async Task Requesting_an_unknown_box_returns_404()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var client = factory.CreateAuthenticatedClient(Borrower);

        var response = await client.PostAsync("/api/boxes/9999/requests", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(BoxNotListed, await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Requesting_your_own_box_returns_403()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db => { db.Boxes.Add(box); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsync($"/api/boxes/{box.Id}/requests", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Je kunt je eigen doos niet aanvragen.", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Requesting_a_box_on_loan_returns_409()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db => { db.Loans.Add(NewLoan(box, Other)); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Borrower);

        var response = await client.PostAsync($"/api/boxes/{box.Id}/requests", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Deze doos is uitgeleend en kan pas worden aangevraagd als hij terug is.", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Requesting_a_box_twice_while_pending_returns_409()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db => { db.Boxes.Add(box); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Borrower);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsync($"/api/boxes/{box.Id}/requests", null)).StatusCode);

        var response = await client.PostAsync($"/api/boxes/{box.Id}/requests", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Je hebt deze doos al aangevraagd.", await ReadErrorAsync(response));
        Assert.Single(await LoadRequestsAsync(factory));
    }

    [Fact]
    public async Task Requesting_a_box_while_your_approval_awaits_handover_returns_409()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var approved = NewRequest(box, Borrower, LoanRequestStatus.Approved);
        await factory.SeedAsync(db => { db.LoanRequests.Add(approved); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Borrower);

        var response = await client.PostAsync($"/api/boxes/{box.Id}/requests", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Je hebt deze doos al aangevraagd.", await ReadErrorAsync(response));
        Assert.Single(await LoadRequestsAsync(factory));
    }

    [Fact]
    public async Task A_box_can_be_requested_again_after_the_request_was_rejected()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var rejected = NewRequest(box, Borrower, LoanRequestStatus.Rejected, Today.AddDays(-2));
        await factory.SeedAsync(db => { db.LoanRequests.Add(rejected); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Borrower);

        var response = await client.PostAsync($"/api/boxes/{box.Id}/requests", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(2, (await LoadRequestsAsync(factory)).Count);
    }

    [Fact]
    public async Task Requests_list_contains_requests_made_or_received_ordered_by_date_then_id()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var game = NewGame("Wingspan");
        var ownersBox = NewBox(Owner, game);
        var borrowersBox = NewBox(Borrower, game);
        var received = NewRequest(ownersBox, Borrower, createdOn: Today.AddDays(-1));
        var receivedOlder = NewRequest(ownersBox, Other, createdOn: Today.AddDays(-3));
        var made = NewRequest(borrowersBox, Owner, createdOn: Today.AddDays(-3));
        var unrelated = NewRequest(borrowersBox, Other, createdOn: Today.AddDays(-2));
        await factory.SeedAsync(db =>
        {
            db.LoanRequests.AddRange(received, receivedOlder, made, unrelated);
            return Task.CompletedTask;
        });
        var ownerClient = factory.CreateAuthenticatedClient(Owner);
        var outsiderClient = factory.CreateAuthenticatedClient(Outsider);

        var ownerRequests = await ownerClient.GetFromJsonAsync<List<LoanRequestDto>>("/api/requests", JsonOptions);
        var outsiderResponse = await outsiderClient.GetAsync("/api/requests");

        Assert.Equal([receivedOlder.Id, made.Id, received.Id], ownerRequests!.Select(request => request.Id).ToArray());
        Assert.Equal(HttpStatusCode.OK, outsiderResponse.StatusCode);
        Assert.Empty((await outsiderResponse.Content.ReadFromJsonAsync<List<LoanRequestDto>>(JsonOptions))!);
    }

    // ----- Approve -----

    [Fact]
    public async Task Approving_a_missing_request_returns_404()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsync("/api/requests/9999/approve", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Deze aanvraag bestaat niet.", await ReadErrorAsync(response));
    }

    [Theory]
    [InlineData("approve")]
    [InlineData("reject")]
    public async Task Only_the_box_owner_can_decide_a_request(string action)
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var request = NewRequest(box, Borrower);
        await factory.SeedAsync(db => { db.LoanRequests.Add(request); return Task.CompletedTask; });

        // Neither the requester nor an outsider may decide
        var asRequester = await factory.CreateAuthenticatedClient(Borrower).PostAsync($"/api/requests/{request.Id}/{action}", null);
        var asOutsider = await factory.CreateAuthenticatedClient(Outsider).PostAsync($"/api/requests/{request.Id}/{action}", null);

        Assert.Equal(HttpStatusCode.Forbidden, asRequester.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, asOutsider.StatusCode);
        Assert.Equal(
            "Alleen de eigenaar van de doos kan deze aanvraag goedkeuren of afwijzen.",
            await ReadErrorAsync(asRequester));
        Assert.Equal(LoanRequestStatus.Pending, (await LoadRequestsAsync(factory)).Single().Status);
    }

    [Theory]
    [InlineData("approve", LoanRequestStatus.Approved)]
    [InlineData("approve", LoanRequestStatus.Rejected)]
    [InlineData("reject", LoanRequestStatus.Rejected)]
    public async Task Deciding_an_already_decided_request_returns_409(string action, LoanRequestStatus status)
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var request = NewRequest(box, Borrower, status);
        await factory.SeedAsync(db =>
        {
            db.LoanRequests.Add(request);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsync($"/api/requests/{request.Id}/{action}", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Over deze aanvraag is al beslist.", await ReadErrorAsync(response));
        Assert.Equal(status, (await LoadRequestsAsync(factory)).Single().Status);
    }

    [Fact]
    public async Task Approving_a_request_for_a_box_on_loan_returns_409()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var request = NewRequest(box, Borrower);
        await factory.SeedAsync(db =>
        {
            db.LoanRequests.Add(request);
            db.Loans.Add(NewLoan(box, Other));
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsync($"/api/requests/{request.Id}/approve", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Deze doos is uitgeleend en kan pas weer worden uitgeleend als hij terug is.", await ReadErrorAsync(response));
        Assert.Equal(LoanRequestStatus.Pending, (await LoadRequestsAsync(factory)).Single().Status);
    }

    [Fact]
    public async Task Approving_while_another_approved_request_awaits_handover_returns_409()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var awaiting = NewRequest(box, Other, LoanRequestStatus.Approved);
        var pending = NewRequest(box, Borrower);
        await factory.SeedAsync(db => { db.LoanRequests.AddRange(awaiting, pending); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsync($"/api/requests/{pending.Id}/approve", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ApprovedAwaitingLoan, await ReadErrorAsync(response));
        Assert.Equal(LoanRequestStatus.Pending, (await LoadRequestsAsync(factory)).Single(request => request.Id == pending.Id).Status);
    }

    [Fact]
    public async Task Approving_a_request_for_a_removed_box_returns_404()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        box.IsRemoved = true;
        var request = NewRequest(box, Borrower);
        await factory.SeedAsync(db => { db.LoanRequests.Add(request); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsync($"/api/requests/{request.Id}/approve", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(BoxNotListed, await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Approving_succeeds_when_an_earlier_approval_became_a_returned_loan_even_on_the_same_day()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var earlier = NewRequest(box, Other, LoanRequestStatus.Approved, Today);
        var loan = new Loan
        {
            Box = box,
            BorrowerId = Other,
            LoanRequest = earlier,
            StartDate = Today,
            ReturnDate = Today.AddDays(14),
            ReturnedOn = Today,
        };
        var request = NewRequest(box, Borrower, createdOn: Today);
        await factory.SeedAsync(db =>
        {
            db.Loans.Add(loan);
            db.LoanRequests.Add(request);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsync($"/api/requests/{request.Id}/approve", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<LoanRequestDto>(JsonOptions);
        Assert.Equal(LoanRequestStatus.Approved, dto!.Status);
        Assert.Equal(LoanRequestStatus.Approved, (await LoadRequestsAsync(factory)).Single(candidate => candidate.Id == request.Id).Status);
    }

    [Fact]
    public async Task Approving_one_request_rejects_the_other_pending_requests_of_the_same_box_only()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var secondBox = NewBox(Owner, NewGame("Azul"));
        var first = NewRequest(box, Borrower);
        var target = NewRequest(box, Other);
        var third = NewRequest(box, Outsider);
        var previouslyRejected = NewRequest(box, Borrower, LoanRequestStatus.Rejected, Today.AddDays(-5));
        var onSecondBox = NewRequest(secondBox, Borrower);
        await factory.SeedAsync(db =>
        {
            db.LoanRequests.AddRange(first, target, third, previouslyRejected, onSecondBox);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsync($"/api/requests/{target.Id}/approve", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<LoanRequestDto>(JsonOptions);
        Assert.Equal(LoanRequestStatus.Approved, dto!.Status);
        Assert.Equal(target.Id, dto.Id);

        var requests = await LoadRequestsAsync(factory);
        Assert.Equal(LoanRequestStatus.Approved, requests.Single(request => request.Id == target.Id).Status);
        Assert.Equal(LoanRequestStatus.Rejected, requests.Single(request => request.Id == first.Id).Status);
        Assert.Equal(LoanRequestStatus.Rejected, requests.Single(request => request.Id == third.Id).Status);
        Assert.Equal(LoanRequestStatus.Rejected, requests.Single(request => request.Id == previouslyRejected.Id).Status);
        Assert.Equal(LoanRequestStatus.Pending, requests.Single(request => request.Id == onSecondBox.Id).Status);
    }

    // ----- Reject -----

    [Fact]
    public async Task Rejecting_a_missing_request_returns_404()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsync("/api/requests/9999/reject", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Deze aanvraag bestaat niet.", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Rejecting_a_pending_request_leaves_the_other_pending_requests_alone()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var target = NewRequest(box, Borrower);
        var other = NewRequest(box, Other);
        await factory.SeedAsync(db => { db.LoanRequests.AddRange(target, other); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsync($"/api/requests/{target.Id}/reject", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<LoanRequestDto>(JsonOptions);
        Assert.Equal(LoanRequestStatus.Rejected, dto!.Status);
        var requests = await LoadRequestsAsync(factory);
        Assert.Equal(LoanRequestStatus.Rejected, requests.Single(request => request.Id == target.Id).Status);
        Assert.Equal(LoanRequestStatus.Pending, requests.Single(request => request.Id == other.Id).Status);
    }

    [Fact]
    public async Task Rejecting_an_approved_request_without_a_loan_revokes_it_and_frees_the_box()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var approved = NewRequest(box, Borrower, LoanRequestStatus.Approved);
        var later = NewRequest(box, Other);
        await factory.SeedAsync(db => { db.LoanRequests.AddRange(approved, later); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsync($"/api/requests/{approved.Id}/reject", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<LoanRequestDto>(JsonOptions);
        Assert.Equal(LoanRequestStatus.Rejected, dto!.Status);
        Assert.Equal("Wingspan", dto.Game.Title);

        // Nothing awaits handover any more: another request can be approved and the box can leave the list
        var approveLater = await client.PostAsync($"/api/requests/{later.Id}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approveLater.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/requests/{later.Id}/reject", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/boxes/{box.Id}")).StatusCode);
    }

    [Fact]
    public async Task Rejecting_an_approved_request_that_became_a_loan_returns_409()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var approved = NewRequest(box, Borrower, LoanRequestStatus.Approved);
        await factory.SeedAsync(db =>
        {
            db.Loans.Add(NewLoan(box, Borrower, approved, returnedOn: Today));
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsync($"/api/requests/{approved.Id}/reject", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Deze aanvraag is al een lening en kan niet meer worden ingetrokken.", await ReadErrorAsync(response));
        Assert.Equal(LoanRequestStatus.Approved, (await LoadRequestsAsync(factory)).Single().Status);
    }

    [Fact]
    public async Task Rejecting_a_request_for_a_removed_box_returns_404()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        box.IsRemoved = true;
        var request = NewRequest(box, Borrower);
        await factory.SeedAsync(db => { db.LoanRequests.Add(request); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsync($"/api/requests/{request.Id}/reject", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(BoxNotListed, await ReadErrorAsync(response));
        Assert.Equal(LoanRequestStatus.Pending, (await LoadRequestsAsync(factory)).Single().Status);
    }

    // A loan only hands over the request it points to; there is no guessing on borrower and dates
    [Fact]
    public async Task A_loan_without_a_request_link_does_not_hand_over_an_approved_request()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        var approved = NewRequest(box, Borrower, LoanRequestStatus.Approved, Today.AddDays(-20));
        var pending = NewRequest(box, Other);
        await factory.SeedAsync(db =>
        {
            db.LoanRequests.AddRange(approved, pending);
            db.Loans.Add(NewLoan(box, Borrower, returnedOn: Today.AddDays(-1)));
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(Owner);

        var response = await client.PostAsync($"/api/requests/{pending.Id}/approve", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ApprovedAwaitingLoan, await ReadErrorAsync(response));
    }

    // ----- JSON contract -----

    [Fact]
    public async Task Requests_serialize_dates_as_iso_dates_and_statuses_as_text()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db => { db.Boxes.Add(box); return Task.CompletedTask; });
        var ownerClient = factory.CreateAuthenticatedClient(Owner);
        var borrowerClient = factory.CreateAuthenticatedClient(Borrower);
        var otherClient = factory.CreateAuthenticatedClient(Other);

        var created = await borrowerClient.PostAsync($"/api/boxes/{box.Id}/requests", null);
        var createdJson = await created.Content.ReadAsStringAsync();
        var secondJson = await (await otherClient.PostAsync($"/api/boxes/{box.Id}/requests", null)).Content.ReadAsStringAsync();
        using var createdDoc = JsonDocument.Parse(createdJson);
        using var secondDoc = JsonDocument.Parse(secondJson);
        var firstId = createdDoc.RootElement.GetProperty("id").GetInt32();
        var secondId = secondDoc.RootElement.GetProperty("id").GetInt32();

        Assert.Equal("2026-06-15", createdDoc.RootElement.GetProperty("createdOn").GetString());
        Assert.Equal(JsonValueKind.String, createdDoc.RootElement.GetProperty("status").ValueKind);
        Assert.Equal("Pending", createdDoc.RootElement.GetProperty("status").GetString());
        Assert.Equal(Owner, createdDoc.RootElement.GetProperty("ownerId").GetString());
        Assert.Equal("Wingspan", createdDoc.RootElement.GetProperty("game").GetProperty("title").GetString());
        Assert.False(createdDoc.RootElement.GetProperty("isBoxRemoved").GetBoolean());

        var approvedJson = await (await ownerClient.PostAsync($"/api/requests/{firstId}/approve", null)).Content.ReadAsStringAsync();
        using var approvedDoc = JsonDocument.Parse(approvedJson);
        Assert.Equal("Approved", approvedDoc.RootElement.GetProperty("status").GetString());

        // The owner sees both requests
        var listJson = await ownerClient.GetStringAsync("/api/requests");
        using var listDoc = JsonDocument.Parse(listJson);
        var statuses = listDoc.RootElement.EnumerateArray()
            .ToDictionary(item => item.GetProperty("id").GetInt32(), item => item.GetProperty("status").GetString());
        Assert.Equal("Approved", statuses[firstId]);
        Assert.Equal("Rejected", statuses[secondId]);
    }

    [Fact]
    public async Task Boxes_serialize_with_a_nested_game_and_is_on_loan_flag()
    {
        await using var factory = new TestApiFactory();
        await SeedMembersAsync(factory);
        var box = NewBox(Owner, NewGame("Wingspan"));
        await factory.SeedAsync(db => { db.Boxes.Add(box); return Task.CompletedTask; });
        var client = factory.CreateAuthenticatedClient(Borrower);

        using var doc = JsonDocument.Parse(await client.GetStringAsync("/api/boxes"));

        var item = Assert.Single(doc.RootElement.EnumerateArray());
        Assert.Equal(Owner, item.GetProperty("ownerId").GetString());
        Assert.Equal("Compleet", item.GetProperty("condition").GetString());
        Assert.False(item.GetProperty("isOnLoan").GetBoolean());
        Assert.Equal("Wingspan", item.GetProperty("game").GetProperty("title").GetString());
    }
}
