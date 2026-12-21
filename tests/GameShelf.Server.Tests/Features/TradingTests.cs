using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameShelf.Server.Features.Trading;
using GameShelf.Server.Models;
using GameShelf.Server.Shared;
using GameShelf.Server.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using static GameShelf.Server.Tests.Infrastructure.TestApi;

namespace GameShelf.Server.Tests.Features;

public class TradingTests
{
    private const string OwnerId = "m1";
    private const string BidderId = "m2";
    private const string ThirdId = "m3";
    private const string CommitteeId = "m4";

    // m1 owns Wingspan wishlist item W1, m4 (committee via Identity role) owns W2 (Wingspan), m3 owns W3 (Azul)
    private sealed record Scenario(
        WishlistItem OwnerWingspan,
        WishlistItem CommitteeWingspan,
        WishlistItem ThirdAzul,
        Game Wingspan,
        Game Azul,
        Game Catan);

    private static async Task<Scenario> SeedScenarioAsync(TestApiFactory factory)
    {
        // The legacy IsCommittee flag is set on the bidder and unset on the committee member on purpose:
        // only the Identity role may decide isCommittee
        var owner = new Member { Id = OwnerId, UserName = "eva", Email = "eva@gameshelf.test" };
        var bidder = new Member { Id = BidderId, UserName = "bas", Email = "bas@gameshelf.test", IsCommittee = true };
        var third = new Member { Id = ThirdId, UserName = "carl", Email = "carl@gameshelf.test" };
        var committee = new Member { Id = CommitteeId, UserName = "dora", Email = "dora@gameshelf.test", IsCommittee = false };
        var wingspan = NewGame("Wingspan", "999 Games", 2019);
        var azul = NewGame("Azul", "Next Move Games", 2017);
        var catan = NewGame("Catan", "Kosmos", 1995);
        var w1 = new WishlistItem { OwnerId = OwnerId, Game = wingspan, Priority = 3 };
        var w2 = new WishlistItem { OwnerId = CommitteeId, Game = wingspan, Priority = 2, Note = "Graag" };
        var w3 = new WishlistItem { OwnerId = ThirdId, Game = azul, Priority = 1 };

        await factory.SeedAsync(async db =>
        {
            db.Users.AddRange(owner, bidder, third, committee);
            var role = await db.Roles.FirstOrDefaultAsync(r => r.NormalizedName == "COMMITTEE");
            if (role is null)
            {
                role = new IdentityRole { Id = "role-committee", Name = "Committee", NormalizedName = "COMMITTEE" };
                db.Roles.Add(role);
            }
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = committee.Id, RoleId = role.Id });
            db.Games.AddRange(wingspan, azul, catan);
            db.WishlistItems.AddRange(w1, w2, w3);
        });

        return new Scenario(w1, w2, w3, wingspan, azul, catan);
    }

    private static Offer NewOffer(
        WishlistItem item,
        string bidderId,
        Game askedGame,
        DateOnly createdOn,
        OfferStatus status = OfferStatus.Open) => new()
    {
        // Foreign keys only: navigations would make EF insert the already seeded entities again
        WishlistItemId = item.Id,
        OfferedById = bidderId,
        AskedGameId = askedGame.Id,
        CreatedOn = createdOn,
        Status = status,
    };

    private static Task<Offer> LoadOfferAsync(TestApiFactory factory, int id) =>
        factory.QueryAsync(db => db.Offers.AsNoTracking().SingleAsync(offer => offer.Id == id));

    private static Task<WishlistItem> LoadItemAsync(TestApiFactory factory, int id) =>
        factory.QueryAsync(db => db.WishlistItems.AsNoTracking().SingleAsync(item => item.Id == id));

    // ---------- Auth ----------

    [Fact]
    public async Task Every_endpoint_requires_authentication()
    {
        await using var factory = new TestApiFactory();
        var client = factory.CreateClient();

        var responses = new[]
        {
            await client.GetAsync("/api/offers"),
            await client.PostAsJsonAsync("/api/wishlist-items/1/offers", new CreateOfferRequest(1)),
            await client.PostAsync("/api/offers/1/accept", null),
            await client.PostAsync("/api/offers/1/reject", null),
            await client.PostAsync("/api/offers/1/cancel", null),
        };

        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("Log in om verder te gaan.", await ReadErrorAsync(response));
        }
    }

    // ---------- Create ----------

    [Fact]
    public async Task Create_offer_returns_201_without_location_and_needs_no_collection_record()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var client = factory.CreateAuthenticatedClient(BidderId);

        var response = await client.PostAsJsonAsync(
            $"/api/wishlist-items/{scenario.OwnerWingspan.Id}/offers",
            new CreateOfferRequest(scenario.Catan.Id));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(response.Headers.Location);

        var dto = await response.Content.ReadFromJsonAsync<OfferDto>(JsonOptions);
        Assert.NotNull(dto);
        Assert.Equal(scenario.OwnerWingspan.Id, dto.WishlistItemId);
        Assert.Equal(BidderId, dto.OfferedById);
        Assert.Equal(scenario.Catan.Id, dto.AskedGame.Id);
        Assert.Equal("Catan", dto.AskedGame.Title);
        Assert.Equal(factory.Clock.ClubToday(), dto.CreatedOn);
        Assert.Equal(OfferStatus.Open, dto.Status);
        Assert.True(dto.IsValid);

        var stored = await LoadOfferAsync(factory, dto.Id);
        Assert.Equal(OfferStatus.Open, stored.Status);
        Assert.Equal(BidderId, stored.OfferedById);
        Assert.Equal(0, await factory.QueryAsync(db => db.CollectionRecords.CountAsync()));
    }

    [Fact]
    public async Task Create_offer_allows_asking_the_same_game_on_several_wishlist_items()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var client = factory.CreateAuthenticatedClient(BidderId);

        var first = await client.PostAsJsonAsync(
            $"/api/wishlist-items/{scenario.OwnerWingspan.Id}/offers", new CreateOfferRequest(scenario.Catan.Id));
        var second = await client.PostAsJsonAsync(
            $"/api/wishlist-items/{scenario.CommitteeWingspan.Id}/offers", new CreateOfferRequest(scenario.Catan.Id));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(2, await factory.QueryAsync(db => db.Offers.CountAsync()));
    }

    [Fact]
    public async Task Create_offer_for_unknown_wishlist_item_returns_404_even_with_empty_body()
    {
        await using var factory = new TestApiFactory();
        await SeedScenarioAsync(factory);
        var client = factory.CreateAuthenticatedClient(BidderId);

        var response = await client.PostAsJsonAsync("/api/wishlist-items/9999/offers", new { });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Dit verlanglijstitem bestaat niet.", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Create_offer_on_own_wishlist_item_returns_403_even_with_empty_body()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var client = factory.CreateAuthenticatedClient(OwnerId);

        var response = await client.PostAsJsonAsync($"/api/wishlist-items/{scenario.OwnerWingspan.Id}/offers", new { });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Je kunt geen bod doen op je eigen verlanglijstitem.", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Create_offer_on_fulfilled_wishlist_item_returns_409_even_with_empty_body()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        await factory.SeedAsync(async db =>
        {
            var item = await db.WishlistItems.SingleAsync(i => i.Id == scenario.OwnerWingspan.Id);
            item.IsFulfilled = true;
        });
        var client = factory.CreateAuthenticatedClient(BidderId);

        var response = await client.PostAsJsonAsync($"/api/wishlist-items/{scenario.OwnerWingspan.Id}/offers", new { });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Dit item is al vervuld en neemt geen biedingen meer aan.", await ReadErrorAsync(response));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"askedGameId":null}""")]
    [InlineData("""{"askedGameId":0}""")]
    [InlineData("""{"askedGameId":-3}""")]
    public async Task Create_offer_without_positive_asked_game_returns_400(string body)
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var client = factory.CreateAuthenticatedClient(BidderId);

        var response = await client.PostAsync(
            $"/api/wishlist-items/{scenario.OwnerWingspan.Id}/offers",
            new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Kies de game die je terugvraagt", await ReadErrorAsync(response));
        Assert.Equal(0, await factory.QueryAsync(db => db.Offers.CountAsync()));
    }

    [Fact]
    public async Task Create_offer_for_unknown_asked_game_returns_404()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var client = factory.CreateAuthenticatedClient(BidderId);

        var response = await client.PostAsJsonAsync(
            $"/api/wishlist-items/{scenario.OwnerWingspan.Id}/offers", new CreateOfferRequest(9999));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Deze game staat niet in de catalogus.", await ReadErrorAsync(response));
    }

    // ---------- Overview ----------

    [Fact]
    public async Task Overview_returns_received_and_sent_offers_with_nested_details_and_hides_third_party_offers()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var today = factory.Clock.ClubToday();
        var received = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, today);
        var sent = NewOffer(scenario.CommitteeWingspan, OwnerId, scenario.Azul, today);
        var thirdParty = NewOffer(scenario.CommitteeWingspan, ThirdId, scenario.Catan, today);
        await factory.SeedAsync(db =>
        {
            db.Offers.AddRange(received, sent, thirdParty);
            return Task.CompletedTask;
        });

        var client = factory.CreateAuthenticatedClient(OwnerId);
        var offers = await client.GetFromJsonAsync<List<OfferOverviewDto>>("/api/offers", JsonOptions);

        Assert.NotNull(offers);
        Assert.Equal(2, offers.Count);
        Assert.DoesNotContain(offers, o => o.Id == thirdParty.Id);

        var receivedDto = offers.Single(o => o.Id == received.Id);
        Assert.Equal(scenario.OwnerWingspan.Id, receivedDto.WishlistItemId);
        Assert.Equal("Catan", receivedDto.AskedGame.Title);
        Assert.Equal("Wingspan", receivedDto.WishlistItem.Game.Title);
        Assert.Equal(OwnerId, receivedDto.WishlistItem.OwnerId);
        Assert.Equal(3, receivedDto.WishlistItem.Priority);
        Assert.False(receivedDto.WishlistItem.IsFulfilled);
        Assert.Equal(BidderId, receivedDto.OfferedBy.Id);
        Assert.Equal("bas", receivedDto.OfferedBy.UserName);
        // Legacy Member.IsCommittee is true for the bidder, but without the Identity role it must be false
        Assert.False(receivedDto.OfferedBy.IsCommittee);
        Assert.Equal(OwnerId, receivedDto.Owner.Id);
        Assert.False(receivedDto.Owner.IsCommittee);

        var sentDto = offers.Single(o => o.Id == sent.Id);
        Assert.Equal(OwnerId, sentDto.OfferedById);
        Assert.Equal(CommitteeId, sentDto.Owner.Id);
        Assert.Equal("Graag", sentDto.WishlistItem.Note);
        // Committee through the Identity role, although the legacy flag is false
        Assert.True(sentDto.Owner.IsCommittee);
        Assert.False(sentDto.OfferedBy.IsCommittee);
    }

    [Fact]
    public async Task Overview_orders_newest_first_then_by_highest_id()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var today = factory.Clock.ClubToday();
        var oldest = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, today.AddDays(-2));
        var newerFirst = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Azul, today);
        var newerSecond = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Wingspan, today);
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(oldest);
            db.Offers.Add(newerFirst);
            db.Offers.Add(newerSecond);
            return Task.CompletedTask;
        });

        var client = factory.CreateAuthenticatedClient(BidderId);
        var offers = await client.GetFromJsonAsync<List<OfferOverviewDto>>("/api/offers", JsonOptions);

        Assert.NotNull(offers);
        Assert.Equal([newerSecond.Id, newerFirst.Id, oldest.Id], offers.Select(o => o.Id).ToArray());
    }

    [Fact]
    public async Task Overview_computes_is_valid_for_every_status()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var today = factory.Clock.ClubToday();
        var openValid = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, today);
        var openExpired = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Azul, today.AddDays(-15));
        var accepted = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, today, OfferStatus.Accepted);
        var rejected = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, today, OfferStatus.Rejected);
        var cancelled = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, today, OfferStatus.Cancelled);
        await factory.SeedAsync(db =>
        {
            db.Offers.AddRange(openValid, openExpired, accepted, rejected, cancelled);
            return Task.CompletedTask;
        });

        var client = factory.CreateAuthenticatedClient(OwnerId);
        var offers = await client.GetFromJsonAsync<List<OfferOverviewDto>>("/api/offers", JsonOptions);

        Assert.NotNull(offers);
        bool IsValid(Offer offer) => offers.Single(o => o.Id == offer.Id).IsValid;
        Assert.True(IsValid(openValid));
        Assert.False(IsValid(openExpired));
        Assert.False(IsValid(accepted));
        Assert.False(IsValid(rejected));
        Assert.False(IsValid(cancelled));
        Assert.Equal(OfferStatus.Accepted, offers.Single(o => o.Id == accepted.Id).Status);
    }

    [Fact]
    public async Task Open_offer_on_a_fulfilled_item_is_not_valid()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var offer = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday());
        await factory.SeedAsync(async db =>
        {
            db.Offers.Add(offer);
            (await db.WishlistItems.SingleAsync(item => item.Id == scenario.OwnerWingspan.Id)).IsFulfilled = true;
        });

        var offers = await factory.CreateAuthenticatedClient(BidderId)
            .GetFromJsonAsync<List<OfferOverviewDto>>("/api/offers", JsonOptions);

        var dto = offers!.Single(o => o.Id == offer.Id);
        Assert.Equal(OfferStatus.Open, dto.Status);
        Assert.False(dto.IsValid);
    }

    // ---------- Expiry boundary ----------

    [Theory]
    [InlineData(14, true)]
    [InlineData(15, false)]
    public async Task Offer_is_valid_through_day_14_and_expired_from_day_15(int daysAfterCreation, bool expectedValid)
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var createdOn = factory.Clock.ClubToday();
        var offer = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, createdOn);
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(offer);
            return Task.CompletedTask;
        });
        factory.Clock.Advance(TimeSpan.FromDays(daysAfterCreation));
        Assert.Equal(createdOn.AddDays(daysAfterCreation), factory.Clock.ClubToday());

        var client = factory.CreateAuthenticatedClient(OwnerId);
        var overview = await client.GetFromJsonAsync<List<OfferOverviewDto>>("/api/offers", JsonOptions);
        Assert.Equal(expectedValid, overview!.Single().IsValid);

        var response = await client.PostAsync($"/api/offers/{offer.Id}/accept", null);

        if (expectedValid)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(OfferStatus.Accepted, (await LoadOfferAsync(factory, offer.Id)).Status);
            Assert.True((await LoadItemAsync(factory, scenario.OwnerWingspan.Id)).IsFulfilled);
        }
        else
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Contains("verlopen", await ReadErrorAsync(response));
            Assert.Equal(OfferStatus.Open, (await LoadOfferAsync(factory, offer.Id)).Status);
            Assert.False((await LoadItemAsync(factory, scenario.OwnerWingspan.Id)).IsFulfilled);
        }
    }

    // ---------- Accept ----------

    [Fact]
    public async Task Accept_unknown_offer_returns_404()
    {
        await using var factory = new TestApiFactory();
        await SeedScenarioAsync(factory);
        var client = factory.CreateAuthenticatedClient(OwnerId);

        var response = await client.PostAsync("/api/offers/9999/accept", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Dit bod bestaat niet.", await ReadErrorAsync(response));
    }

    [Theory]
    [InlineData(BidderId)]
    [InlineData(ThirdId)]
    public async Task Accept_by_non_owner_returns_403(string callerId)
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var offer = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday());
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(offer);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(callerId);

        var response = await client.PostAsync($"/api/offers/{offer.Id}/accept", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Alleen de eigenaar van het verlanglijstitem kan een bod accepteren.", await ReadErrorAsync(response));
        Assert.Equal(OfferStatus.Open, (await LoadOfferAsync(factory, offer.Id)).Status);
    }

    [Theory]
    [InlineData(OfferStatus.Accepted)]
    [InlineData(OfferStatus.Rejected)]
    [InlineData(OfferStatus.Cancelled)]
    public async Task Accept_non_open_offer_returns_409(OfferStatus status)
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var offer = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday(), status);
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(offer);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(OwnerId);

        var response = await client.PostAsync($"/api/offers/{offer.Id}/accept", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Alleen een open bod kan worden geaccepteerd.", await ReadErrorAsync(response));
        Assert.False((await LoadItemAsync(factory, scenario.OwnerWingspan.Id)).IsFulfilled);
    }

    [Fact]
    public async Task Accept_offer_on_already_fulfilled_item_returns_409()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var offer = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday());
        await factory.SeedAsync(async db =>
        {
            db.Offers.Add(offer);
            var item = await db.WishlistItems.SingleAsync(i => i.Id == scenario.OwnerWingspan.Id);
            item.IsFulfilled = true;
        });
        var client = factory.CreateAuthenticatedClient(OwnerId);

        var response = await client.PostAsync($"/api/offers/{offer.Id}/accept", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Dit verlanglijstitem is al vervuld.", await ReadErrorAsync(response));
        Assert.Equal(OfferStatus.Open, (await LoadOfferAsync(factory, offer.Id)).Status);
    }

    [Fact]
    public async Task Accept_fulfills_item_cancels_the_bidders_competing_offers_and_rejects_other_bidders()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var today = factory.Clock.ClubToday();
        var target = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, today);
        // Same bidder, same wishlist item
        var sameItem = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Azul, today);
        // Same bidder, another member's wishlist item for the same wanted game (Wingspan)
        var sameGameElsewhere = NewOffer(scenario.CommitteeWingspan, BidderId, scenario.Catan, today);
        // Same bidder, but another wanted game (Azul)
        var otherGame = NewOffer(scenario.ThirdAzul, BidderId, scenario.Catan, today);
        // Another bidder on the same wishlist item
        var otherBidder = NewOffer(scenario.OwnerWingspan, ThirdId, scenario.Catan, today);
        // Another bidder offering on a different member's wishlist item for the same game
        var otherBidderSameGameElsewhere = NewOffer(scenario.CommitteeWingspan, ThirdId, scenario.Catan, today);
        await factory.SeedAsync(db =>
        {
            db.Offers.AddRange(target, sameItem, sameGameElsewhere, otherGame, otherBidder, otherBidderSameGameElsewhere);
            return Task.CompletedTask;
        });
        var ownerClient = factory.CreateAuthenticatedClient(OwnerId);

        var response = await ownerClient.PostAsync($"/api/offers/{target.Id}/accept", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<OfferDto>(JsonOptions);
        Assert.NotNull(dto);
        Assert.Equal(target.Id, dto.Id);
        Assert.Equal(OfferStatus.Accepted, dto.Status);
        Assert.False(dto.IsValid);

        Assert.Equal(OfferStatus.Accepted, (await LoadOfferAsync(factory, target.Id)).Status);
        Assert.True((await LoadItemAsync(factory, scenario.OwnerWingspan.Id)).IsFulfilled);
        Assert.Equal(OfferStatus.Cancelled, (await LoadOfferAsync(factory, sameItem.Id)).Status);
        Assert.Equal(OfferStatus.Cancelled, (await LoadOfferAsync(factory, sameGameElsewhere.Id)).Status);
        Assert.Equal(OfferStatus.Open, (await LoadOfferAsync(factory, otherGame.Id)).Status);
        Assert.Equal(OfferStatus.Open, (await LoadOfferAsync(factory, otherBidderSameGameElsewhere.Id)).Status);
        // The item is fulfilled, so another bidder's open offer on it is rejected and no longer valid
        Assert.Equal(OfferStatus.Rejected, (await LoadOfferAsync(factory, otherBidder.Id)).Status);
        var bidderView = await factory.CreateAuthenticatedClient(ThirdId)
            .GetFromJsonAsync<List<OfferOverviewDto>>("/api/offers", JsonOptions);
        Assert.False(bidderView!.Single(o => o.Id == otherBidder.Id).IsValid);

        var retry = await ownerClient.PostAsync($"/api/offers/{otherBidder.Id}/accept", null);
        Assert.Equal(HttpStatusCode.Conflict, retry.StatusCode);
        Assert.Equal(OfferStatus.Rejected, (await LoadOfferAsync(factory, otherBidder.Id)).Status);
    }

    // ---------- Reject ----------

    [Fact]
    public async Task Reject_unknown_offer_returns_404()
    {
        await using var factory = new TestApiFactory();
        await SeedScenarioAsync(factory);
        var client = factory.CreateAuthenticatedClient(OwnerId);

        var response = await client.PostAsync("/api/offers/9999/reject", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Dit bod bestaat niet.", await ReadErrorAsync(response));
    }

    [Theory]
    [InlineData(BidderId)]
    [InlineData(ThirdId)]
    public async Task Reject_by_non_owner_returns_403(string callerId)
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var offer = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday());
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(offer);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(callerId);

        var response = await client.PostAsync($"/api/offers/{offer.Id}/reject", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Alleen de eigenaar van het verlanglijstitem kan een bod afwijzen.", await ReadErrorAsync(response));
        Assert.Equal(OfferStatus.Open, (await LoadOfferAsync(factory, offer.Id)).Status);
    }

    [Theory]
    [InlineData(OfferStatus.Accepted)]
    [InlineData(OfferStatus.Rejected)]
    [InlineData(OfferStatus.Cancelled)]
    public async Task Reject_non_open_offer_returns_409(OfferStatus status)
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var offer = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday(), status);
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(offer);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(OwnerId);

        var response = await client.PostAsync($"/api/offers/{offer.Id}/reject", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Alleen een open bod kan worden afgewezen.", await ReadErrorAsync(response));
        Assert.Equal(status, (await LoadOfferAsync(factory, offer.Id)).Status);
    }

    [Fact]
    public async Task Reject_open_offer_by_owner_marks_it_rejected_and_keeps_item_unfulfilled()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var offer = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday());
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(offer);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(OwnerId);

        var response = await client.PostAsync($"/api/offers/{offer.Id}/reject", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<OfferDto>(JsonOptions);
        Assert.NotNull(dto);
        Assert.Equal(OfferStatus.Rejected, dto.Status);
        Assert.False(dto.IsValid);
        Assert.Equal(OfferStatus.Rejected, (await LoadOfferAsync(factory, offer.Id)).Status);
        Assert.False((await LoadItemAsync(factory, scenario.OwnerWingspan.Id)).IsFulfilled);
    }

    // ---------- Cancel ----------

    [Fact]
    public async Task Cancel_unknown_offer_returns_404()
    {
        await using var factory = new TestApiFactory();
        await SeedScenarioAsync(factory);
        var client = factory.CreateAuthenticatedClient(BidderId);

        var response = await client.PostAsync("/api/offers/9999/cancel", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Dit bod bestaat niet.", await ReadErrorAsync(response));
    }

    [Theory]
    [InlineData(OwnerId)]
    [InlineData(ThirdId)]
    public async Task Cancel_by_non_bidder_returns_403(string callerId)
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var offer = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday());
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(offer);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(callerId);

        var response = await client.PostAsync($"/api/offers/{offer.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Alleen de bieder kan dit bod annuleren.", await ReadErrorAsync(response));
        Assert.Equal(OfferStatus.Open, (await LoadOfferAsync(factory, offer.Id)).Status);
    }

    [Theory]
    [InlineData(OfferStatus.Accepted)]
    [InlineData(OfferStatus.Rejected)]
    [InlineData(OfferStatus.Cancelled)]
    public async Task Cancel_non_open_offer_returns_409(OfferStatus status)
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var offer = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday(), status);
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(offer);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(BidderId);

        var response = await client.PostAsync($"/api/offers/{offer.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Alleen een open bod kan worden geannuleerd.", await ReadErrorAsync(response));
        Assert.Equal(status, (await LoadOfferAsync(factory, offer.Id)).Status);
    }

    [Fact]
    public async Task Cancel_open_offer_by_bidder_marks_it_cancelled()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var offer = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday());
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(offer);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(BidderId);

        var response = await client.PostAsync($"/api/offers/{offer.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<OfferDto>(JsonOptions);
        Assert.NotNull(dto);
        Assert.Equal(OfferStatus.Cancelled, dto.Status);
        Assert.False(dto.IsValid);
        Assert.Equal(OfferStatus.Cancelled, (await LoadOfferAsync(factory, offer.Id)).Status);
        Assert.False((await LoadItemAsync(factory, scenario.OwnerWingspan.Id)).IsFulfilled);
    }

    // ---------- JSON contract & wishlist guard ----------

    [Fact]
    public async Task Json_contract_uses_date_only_strings_string_enums_and_omits_null_note()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        var offer = NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday());
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(offer);
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(OwnerId);

        using var overview = JsonDocument.Parse(await client.GetStringAsync("/api/offers"));
        var first = overview.RootElement[0];
        Assert.Equal("2026-06-15", first.GetProperty("createdOn").GetString());
        Assert.Equal("Open", first.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.True, first.GetProperty("isValid").ValueKind);
        // W1 has no note, so the property is omitted instead of null
        Assert.False(first.GetProperty("wishlistItem").TryGetProperty("note", out _));
        Assert.Equal("Wingspan", first.GetProperty("wishlistItem").GetProperty("game").GetProperty("title").GetString());

        var accept = await client.PostAsync($"/api/offers/{offer.Id}/accept", null);
        using var accepted = JsonDocument.Parse(await accept.Content.ReadAsStringAsync());
        Assert.Equal("Accepted", accepted.RootElement.GetProperty("status").GetString());
        Assert.Equal("2026-06-15", accepted.RootElement.GetProperty("createdOn").GetString());
    }

    [Fact]
    public async Task Changing_the_game_of_a_wishlist_item_with_offers_returns_409()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday()));
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(OwnerId);

        var response = await client.PutAsJsonAsync(
            $"/api/wishlist/{scenario.OwnerWingspan.Id}",
            new { gameId = scenario.Azul.Id, priority = 1 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(await ReadErrorAsync(response)));
        Assert.Equal(scenario.Wingspan.Id, (await LoadItemAsync(factory, scenario.OwnerWingspan.Id)).GameId);
    }

    [Fact]
    public async Task Deleting_a_wishlist_item_with_only_closed_offers_deletes_them_too()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday(), OfferStatus.Rejected));
            db.Offers.Add(NewOffer(scenario.OwnerWingspan, ThirdId, scenario.Catan, factory.Clock.ClubToday(), OfferStatus.Cancelled));
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(OwnerId);

        var response = await client.DeleteAsync($"/api/wishlist/{scenario.OwnerWingspan.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(await factory.QueryAsync(db => db.Offers.AnyAsync(o => o.WishlistItemId == scenario.OwnerWingspan.Id)));
    }

    [Fact]
    public async Task A_fulfilled_wishlist_item_can_be_deleted_with_its_accepted_offer()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        await factory.SeedAsync(async db =>
        {
            db.Offers.Add(NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday(), OfferStatus.Accepted));
            (await db.WishlistItems.SingleAsync(item => item.Id == scenario.OwnerWingspan.Id)).IsFulfilled = true;
        });
        var client = factory.CreateAuthenticatedClient(OwnerId);

        var response = await client.DeleteAsync($"/api/wishlist/{scenario.OwnerWingspan.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(await factory.QueryAsync(db => db.Offers.AnyAsync(o => o.WishlistItemId == scenario.OwnerWingspan.Id)));
    }

    [Fact]
    public async Task Changing_the_game_of_a_wishlist_item_with_only_closed_offers_is_allowed()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday(), OfferStatus.Cancelled));
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(OwnerId);

        var response = await client.PutAsJsonAsync(
            $"/api/wishlist/{scenario.OwnerWingspan.Id}",
            new { gameId = scenario.Azul.Id, priority = 1 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(scenario.Azul.Id, (await LoadItemAsync(factory, scenario.OwnerWingspan.Id)).GameId);
    }

    [Fact]
    public async Task Can_receive_offers_is_404_for_an_unknown_item_and_409_for_a_fulfilled_one()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        await factory.SeedAsync(async db =>
            (await db.WishlistItems.SingleAsync(item => item.Id == scenario.OwnerWingspan.Id)).IsFulfilled = true);
        var client = factory.CreateAuthenticatedClient(BidderId);

        var unknown = await client.GetAsync("/api/wishlist/9999/can-receive-offers");
        var fulfilled = await client.GetAsync($"/api/wishlist/{scenario.OwnerWingspan.Id}/can-receive-offers");
        var open = await client.GetAsync($"/api/wishlist/{scenario.ThirdAzul.Id}/can-receive-offers");

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, fulfilled.StatusCode);
        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
    }

    [Fact]
    public async Task Deleting_a_wishlist_item_with_offers_returns_409()
    {
        await using var factory = new TestApiFactory();
        var scenario = await SeedScenarioAsync(factory);
        await factory.SeedAsync(db =>
        {
            db.Offers.Add(NewOffer(scenario.OwnerWingspan, BidderId, scenario.Catan, factory.Clock.ClubToday()));
            return Task.CompletedTask;
        });
        var client = factory.CreateAuthenticatedClient(OwnerId);

        var response = await client.DeleteAsync($"/api/wishlist/{scenario.OwnerWingspan.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(await ReadErrorAsync(response)));
        Assert.True(await factory.QueryAsync(db => db.WishlistItems.AnyAsync(i => i.Id == scenario.OwnerWingspan.Id)));
    }
}
