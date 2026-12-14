using GameShelf.Server.Features.Auth;
using GameShelf.Server.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Data;

// Vult de database in Development met test- en demodata. Idempotent: elke start voegt alleen toe
// wat nog ontbreekt, dus bestaande en zelf aangemaakte gegevens blijven staan.
public static class DevSeeder
{
    // Alle demoleden loggen hiermee in. Alleen voor lokale ontwikkeling en de demo.
    public const string DemoPassword = "Spelavond2026!";

    // Gebruikersnaam en of het lid in het bestuur zit; e-mail is <naam>@gameshelf.test
    private static readonly (string UserName, bool IsCommittee)[] Members =
    [
        ("sanne", true), ("daan", false), ("noor", false), ("thijs", false), ("lotte", true),
        ("milan", false), ("emma", false), ("lars", false), ("sophie", false), ("jesse", false),
        ("fleur", false), ("ruben", false), ("iris", false), ("bram", false),
    ];

    // Catan en Codenames staan er twee keer in: de Nederlandse en de Engelse doos zijn aparte games
    private static readonly Game[] Games =
    [
        NewGame("Catan", "999 Games", 1995, "Strategie", 3, 4, 75),
        NewGame("Catan", "Catan Studio", 2015, "Strategie", 3, 4, 75),
        NewGame("Codenames", "White Goblin Games", 2016, "Party", 2, 8, 15),
        NewGame("Codenames", "Czech Games Edition", 2015, "Party", 2, 8, 15),
        NewGame("Gloomhaven", "Cephalofair Games", 2017, "Campagne", 1, 4, 120),
        NewGame("Gloomhaven: Jaws of the Lion", "Cephalofair Games", 2020, "Campagne", 1, 4, 120),
        NewGame("Pandemic Legacy: Season 1", "Z-Man Games", 2015, "Campagne", 2, 4, 60),
        NewGame("Pandemic Legacy: Season 2", "Z-Man Games", 2017, "Campagne", 2, 4, 60),
        NewGame("Wingspan", "Stonemaier Games", 2019, "Strategie", 1, 5, 70),
        NewGame("Ticket to Ride", "Days of Wonder", 2004, "Familie", 2, 5, 60),
        NewGame("Ticket to Ride: Europe", "Days of Wonder", 2005, "Familie", 2, 5, 60),
        NewGame("Carcassonne", "999 Games", 2000, "Familie", 2, 5, 45),
        NewGame("Patchwork", "Lookout Games", 2014, "Voor twee", 2, 2, 30),
        NewGame("7 Wonders Duel", "Repos Production", 2015, "Voor twee", 2, 2, 30),
        NewGame("Dixit", "Libellud", 2008, "Party", 3, 6, 30),
        NewGame("Azul", "Next Move Games", 2017, "Abstract", 2, 4, 40),
        NewGame("Mysterium", "Libellud", 2015, "Coöperatief", 2, 7, 42),
        NewGame("Twilight Imperium (4e editie)", "Fantasy Flight Games", 2017, "Strategie", 3, 6, 480),
        NewGame("Dominion", "Rio Grande Games", 2008, "Kaartspel", 2, 4, 30),
    ];

    // Bij het opstarten: een onbereikbare of nog niet gemigreerde database houdt de server niet tegen
    public static async Task TrySeedAsync(IServiceProvider services, ILogger logger)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
            // Tests vervangen de database door een lege in-memory database; die blijft leeg
            if (!db.Database.IsRelational() || !await db.Database.CanConnectAsync())
                return;

            await SeedAsync(
                db,
                scope.ServiceProvider.GetRequiredService<UserManager<Member>>(),
                scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Demodata kon niet worden toegevoegd. Is 'dotnet ef database update' gedraaid?");
        }
    }

    public static async Task SeedAsync(
        GameShelfDbContext db,
        UserManager<Member> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        await AuthRoleSeeder.EnsureRolesAsync(roleManager);
        await SeedMembersAsync(userManager);
        await SeedGamesAsync(db);
    }

    private static async Task SeedMembersAsync(UserManager<Member> userManager)
    {
        foreach (var (userName, isCommittee) in Members)
        {
            if (await userManager.FindByNameAsync(userName) is not null)
                continue;

            var member = new Member
            {
                UserName = userName,
                Email = $"{userName}@gameshelf.test",
                EmailConfirmed = true,
                IsCommittee = isCommittee,
            };
            Ensure(await userManager.CreateAsync(member, DemoPassword), userName);
            if (isCommittee)
                Ensure(await userManager.AddToRoleAsync(member, AuthRoles.Committee), userName);
        }
    }

    // Een game is dezelfde doos bij dezelfde titel, uitgever en jaar (zoals de catalogus het bepaalt)
    private static async Task SeedGamesAsync(GameShelfDbContext db)
    {
        var existing = (await db.Games.Select(g => new { g.Title, g.Publisher, g.ReleaseYear }).ToListAsync())
            .Select(g => (g.Title, g.Publisher, g.ReleaseYear))
            .ToHashSet();

        db.Games.AddRange(Games
            .Where(g => !existing.Contains((g.Title, g.Publisher, g.ReleaseYear)))
            .Select(g => NewGame(g.Title, g.Publisher, g.ReleaseYear, g.Category, g.MinPlayers, g.MaxPlayers, g.PlayingTimeMinutes)));
        await db.SaveChangesAsync();
    }

    private static Game NewGame(
        string title, string publisher, int releaseYear, string category,
        int minPlayers, int maxPlayers, int playingTimeMinutes) => new()
    {
        Title = title,
        Publisher = publisher,
        ReleaseYear = releaseYear,
        Category = category,
        MinPlayers = minPlayers,
        MaxPlayers = maxPlayers,
        PlayingTimeMinutes = playingTimeMinutes,
    };

    private static void Ensure(IdentityResult result, string userName)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"Demolid '{userName}' kon niet worden aangemaakt: {string.Join(", ", result.Errors.Select(e => e.Description))}");
    }
}
