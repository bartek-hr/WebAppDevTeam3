using GameShelf.Server.Data;
using GameShelf.Server.Features.Auth;
using GameShelf.Server.Models;
using GameShelf.Server.Tests.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameShelf.Server.Tests.Infrastructure;

public class DevSeederTests
{
    private static async Task SeedAsync(IServiceProvider services) => await DevSeeder.SeedAsync(
        services.GetRequiredService<GameShelfDbContext>(),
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
        Assert.Equal(2, await db.Games.CountAsync(g => g.Title == "Catan"));
    }

    [Fact]
    public async Task Seeding_twice_adds_nothing_and_keeps_own_data()
    {
        using var factory = new AuthTestFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();

        await SeedAsync(scope.ServiceProvider);
        db.Games.Add(new Game { Title = "Eigen game", Publisher = "Zelf", ReleaseYear = 2026 });
        await db.SaveChangesAsync();
        var members = await db.Users.CountAsync();
        var games = await db.Games.CountAsync();
        var records = await db.CollectionRecords.CountAsync();
        var shelves = await db.Shelves.CountAsync();

        await SeedAsync(scope.ServiceProvider);

        Assert.Equal(members, await db.Users.CountAsync());
        Assert.Equal(games, await db.Games.CountAsync());
        Assert.Equal(records, await db.CollectionRecords.CountAsync());
        Assert.Equal(shelves, await db.Shelves.CountAsync());
    }

    [Fact]
    public async Task Seeds_collections_with_three_campaigns_and_public_and_private_shelves()
    {
        using var factory = new AuthTestFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();

        await SeedAsync(scope.ServiceProvider);

        var daan = await db.Users.SingleAsync(u => u.UserName == "daan");
        Assert.Equal(3, await db.CollectionRecords.CountAsync(
            r => r.OwnerId == daan.Id && r.Status == RecordStatus.InProgress));

        var shelves = await db.Shelves.Include(s => s.Records).Where(s => s.OwnerId == daan.Id).ToListAsync();
        Assert.Contains(shelves, s => s.IsPublic);
        Assert.Contains(shelves, s => !s.IsPublic);
        Assert.Equal(3, shelves.Single(s => s.Name == "Campagnes").Records.Count);
        Assert.All(shelves.SelectMany(s => s.Records), r => Assert.Equal(daan.Id, r.OwnerId));
    }
}
