using GameShelf.Server.Data;
using GameShelf.Server.Features.Auth;
using GameShelf.Server.Models;
using GameShelf.Server.Repositories;
using GameShelf.Server.Shared;
using GameShelf.Server.Tests.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameShelf.Server.Tests.Infrastructure;

public class DevSeederTests
{
    private static async Task SeedAsync(IServiceProvider services) => await DevSeeder.SeedAsync(
        services.GetRequiredService<ISeedRepository>(),
        services.GetRequiredService<IGameRepository>(),
        services.GetRequiredService<UserManager<Member>>(),
        services.GetRequiredService<RoleManager<IdentityRole>>());

    [Fact]
    public async Task Seeds_members_with_committee_and_both_editions_of_a_game()
    {
        using var factory = new AuthTestFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Member>>();

        await SeedAsync(scope.ServiceProvider);

        var sanne = await userManager.FindByNameAsync("sanne");
        Assert.NotNull(sanne);
        Assert.True(await userManager.IsInRoleAsync(sanne, AuthRoles.Committee));
        Assert.True(await userManager.CheckPasswordAsync(sanne, DevSeeder.DemoPassword));
        var daan = await userManager.FindByNameAsync("daan");
        Assert.False(await userManager.IsInRoleAsync(daan!, AuthRoles.Committee));
        Assert.Equal(2, await db.Games.CountAsync(game => game.Title == "Catan"));
    }

    [Fact]
    public async Task Seeding_twice_adds_nothing_and_does_not_restore_deleted_data()
    {
        using var factory = new AuthTestFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();

        await SeedAsync(scope.ServiceProvider);
        db.Games.Add(new Game { Title = "Eigen game", Publisher = "Zelf", ReleaseYear = 2026 });
        db.CollectionRecords.Remove(await db.CollectionRecords.FirstAsync(record => record.Status == RecordStatus.InProgress));
        db.Shelves.Remove(await db.Shelves.FirstAsync());
        db.WishlistItems.Remove(await db.WishlistItems.FirstAsync(item => item.Offers.Count == 0));
        await db.SaveChangesAsync();
        var members = await db.Users.CountAsync();
        var games = await db.Games.CountAsync();
        var records = await db.CollectionRecords.CountAsync();
        var shelves = await db.Shelves.CountAsync();
        var boxes = await db.Boxes.CountAsync();
        var loans = await db.Loans.CountAsync();
        var signups = await db.Signups.CountAsync();
        var offers = await db.Offers.CountAsync();
        var wishes = await db.WishlistItems.CountAsync();

        await SeedAsync(scope.ServiceProvider);

        Assert.Equal(members, await db.Users.CountAsync());
        Assert.Equal(games, await db.Games.CountAsync());
        Assert.Equal(records, await db.CollectionRecords.CountAsync());
        Assert.Equal(shelves, await db.Shelves.CountAsync());
        Assert.Equal(boxes, await db.Boxes.CountAsync());
        Assert.Equal(loans, await db.Loans.CountAsync());
        Assert.Equal(signups, await db.Signups.CountAsync());
        Assert.Equal(offers, await db.Offers.CountAsync());
        Assert.Equal(wishes, await db.WishlistItems.CountAsync());
    }

    [Fact]
    public async Task Seeds_a_late_loan_a_full_session_with_waiting_list_and_an_expired_offer()
    {
        using var factory = new AuthTestFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
        var today = TimeProvider.System.ClubToday();

        await SeedAsync(scope.ServiceProvider);

        // The box at the cousin's: gone since 2019 and never returned
        var lateLoan = await db.Loans.SingleAsync(loan => loan.ReturnedOn == null && loan.ReturnDate < today);
        Assert.Equal(2019, lateLoan.ReturnDate.Year);

        // 12 signups for 5 spots: the first five are confirmed
        var session = await db.GameSessions.Include(gameSession => gameSession.Signups).SingleAsync();
        Assert.Equal(5, session.Capacity);
        Assert.Equal(12, session.Signups.Count);
        var inOrder = session.Signups.OrderBy(signup => signup.CreatedAt).ToList();
        Assert.All(inOrder.Take(5), signup => Assert.True(signup.IsConfirmed));
        Assert.All(inOrder.Skip(5), signup => Assert.False(signup.IsConfirmed));
        Assert.True(session.StartsAt > DateTime.Now);

        // An open offer older than 14 days has expired
        Assert.Contains(await db.Offers.ToListAsync(),
            offer => offer.Status == OfferStatus.Open && offer.CreatedOn < today.AddDays(-14));
    }

    [Fact]
    public async Task Seeds_collections_with_three_campaigns_and_public_and_private_shelves()
    {
        using var factory = new AuthTestFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();

        await SeedAsync(scope.ServiceProvider);

        var daan = await db.Users.SingleAsync(user => user.UserName == "daan");
        Assert.Equal(3, await db.CollectionRecords.CountAsync(
            record => record.OwnerId == daan.Id && record.Status == RecordStatus.InProgress));

        var shelves = await db.Shelves.Include(shelf => shelf.Records).Where(shelf => shelf.OwnerId == daan.Id).ToListAsync();
        Assert.Contains(shelves, shelf => shelf.IsPublic);
        Assert.Contains(shelves, shelf => !shelf.IsPublic);
        Assert.Equal(3, shelves.Single(shelf => shelf.Name == "Campagnes").Records.Count);
        Assert.All(shelves.SelectMany(shelf => shelf.Records), record => Assert.Equal(daan.Id, record.OwnerId));
    }
}
