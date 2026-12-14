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

        await SeedAsync(scope.ServiceProvider);

        Assert.Equal(members, await db.Users.CountAsync());
        Assert.Equal(games, await db.Games.CountAsync());
    }
}
