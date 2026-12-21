using GameShelf.Server.Features.Auth;
using GameShelf.Server.Models;
using GameShelf.Server.Repositories;
using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Identity;

namespace GameShelf.Server.Data;

// Fills the database once with test and demo data in Development. If a demo member already exists,
// nothing happens: changed and deleted data stays as it is.
public static class DevSeeder
{
    // All demo members log in with this. Only for local development and the demo.
    public const string DemoPassword = "Spelavond2026!";

    // User name and whether the member is on the committee; the e-mail is <name>@gameshelf.test
    private static readonly (string UserName, bool IsCommittee)[] Members =
    [
        ("sanne", true), ("daan", false), ("noor", false), ("thijs", false), ("lotte", true),
        ("milan", false), ("emma", false), ("lars", false), ("sophie", false), ("jesse", false),
        ("fleur", false), ("ruben", false), ("iris", false), ("bram", false),
    ];

    // Catan and Codenames appear twice: the Dutch and the English box are separate games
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

    // Owner, game (title and publisher), status, times played, rating and note.
    // daan is at the club maximum with three campaigns, noor has one.
    private static readonly (string Owner, string Title, string Publisher, RecordStatus Status, int Plays, int? Rating, string? Note)[] Records =
    [
        ("sanne", "Catan", "999 Games", RecordStatus.Played, 23, 4, "Uitbreiding 5-6 spelers zit in de doos."),
        ("sanne", "Wingspan", "Stonemaier Games", RecordStatus.Played, 8, 5, null),
        ("sanne", "Dixit", "Libellud", RecordStatus.Played, 11, 4, "Twee konijnen-pionnen kwijt, vervangen door knopen."),
        ("sanne", "Twilight Imperium (4e editie)", "Fantasy Flight Games", RecordStatus.NotPlayed, 0, null, "Nog op zoek naar een vrije zaterdag."),
        ("daan", "Gloomhaven", "Cephalofair Games", RecordStatus.InProgress, 14, null, "Campagne met de dinsdaggroep, scenario 21."),
        ("daan", "Pandemic Legacy: Season 1", "Z-Man Games", RecordStatus.InProgress, 7, null, "Legacy: niet zelf de doos openen!"),
        ("daan", "Gloomhaven: Jaws of the Lion", "Cephalofair Games", RecordStatus.InProgress, 3, null, null),
        ("daan", "Codenames", "White Goblin Games", RecordStatus.Played, 30, 5, "Huisregel: de spymaster mag één keer per potje passen."),
        ("daan", "Patchwork", "Lookout Games", RecordStatus.Played, 6, 3, null),
        ("daan", "Azul", "Next Move Games", RecordStatus.NotPlayed, 0, null, null),
        ("daan", "Carcassonne", "999 Games", RecordStatus.Played, 12, 4, "Uitbreiding Kroegen & Kathedralen erbij."),
        ("noor", "Pandemic Legacy: Season 2", "Z-Man Games", RecordStatus.InProgress, 2, null, "Pas te beginnen als season 1 uit is."),
        ("noor", "7 Wonders Duel", "Repos Production", RecordStatus.Played, 19, 5, null),
        ("noor", "Ticket to Ride: Europe", "Days of Wonder", RecordStatus.Played, 4, 3, "Eén trein ontbreekt (blauw)."),
        ("noor", "Mysterium", "Libellud", RecordStatus.NotPlayed, 0, null, null),
        ("thijs", "Catan", "Catan Studio", RecordStatus.Played, 2, 2, "Engelse editie, regelboekje zit los."),
        ("thijs", "Codenames", "Czech Games Edition", RecordStatus.NotPlayed, 0, null, null),
    ];

    // Owner, name, description, public or private, and the titles from their own collection on the shelf
    private static readonly (string Owner, string Name, string Description, bool IsPublic, string[] Titles)[] Shelves =
    [
        ("sanne", "Favorieten", "Games die altijd op tafel mogen.", true, ["Catan", "Wingspan", "Dixit"]),
        ("sanne", "Voor later", "Nog eens uitzoeken.", false, ["Wingspan", "Twilight Imperium (4e editie)"]),
        ("daan", "Campagnes", "Met de dinsdaggroep.", true, ["Gloomhaven", "Pandemic Legacy: Season 1", "Gloomhaven: Jaws of the Lion"]),
        ("daan", "Partyspellen", "Voor een gezellige clubavond.", true, ["Codenames", "Carcassonne"]),
        ("daan", "Mijn geheime favorieten", "Alleen voor mij.", false, ["Codenames", "Patchwork"]),
        ("noor", "Voor twee", "Een rustige avond samen.", true, ["7 Wonders Duel", "Ticket to Ride: Europe"]),
    ];

    // At startup: an unreachable or not yet migrated database does not stop the server
    public static async Task TrySeedAsync(IServiceProvider services, ILogger logger)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            var seedRepository = scope.ServiceProvider.GetRequiredService<ISeedRepository>();
            // The tests replace the database with an empty in-memory one; that one stays empty
            if (!seedRepository.IsRelational || !await seedRepository.CanConnectAsync())
                return;

            // All or nothing: after a half-finished attempt the next start would skip seeding
            await seedRepository.InTransactionAsync(() => SeedAsync(
                seedRepository,
                scope.ServiceProvider.GetRequiredService<IGameRepository>(),
                scope.ServiceProvider.GetRequiredService<UserManager<Member>>(),
                scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>()));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Demodata kon niet worden toegevoegd. Is 'dotnet ef database update' gedraaid?");
        }
    }

    public static async Task SeedAsync(
        ISeedRepository seedRepository,
        IGameRepository gameRepository,
        UserManager<Member> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        await AuthRoleSeeder.EnsureRolesAsync(roleManager);
        foreach (var (userName, _) in Members)
        {
            if (await userManager.FindByNameAsync(userName) is not null)
                return;
        }

        var memberIds = await SeedMembersAsync(userManager);
        var gameIds = await SeedGamesAsync(seedRepository, gameRepository);

        // The demo members are new, so nothing below can exist yet
        var records = NewRecords(memberIds, gameIds);
        await seedRepository.AddRangeAsync([
            .. records.Values,
            .. NewShelves(memberIds, records),
            .. NewLending(memberIds, gameIds),
            NewFullSession(memberIds, gameIds),
            .. NewTrading(memberIds, gameIds),
        ]);
    }

    // Returns the id of each demo member by user name
    private static async Task<Dictionary<string, string>> SeedMembersAsync(UserManager<Member> userManager)
    {
        var memberIds = new Dictionary<string, string>();
        foreach (var (userName, isCommittee) in Members)
        {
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
            memberIds[userName] = member.Id;
        }
        return memberIds;
    }

    // A game is the same box when title, publisher and year match (as the catalogue defines it)
    private static async Task<Dictionary<(string Title, string Publisher), int>> SeedGamesAsync(
        ISeedRepository seedRepository,
        IGameRepository gameRepository)
    {
        var existing = (await gameRepository.SearchAsync())
            .Select(game => (game.Title, game.Publisher, game.ReleaseYear))
            .ToHashSet();

        await seedRepository.AddRangeAsync(Games
            .Where(game => !existing.Contains((game.Title, game.Publisher, game.ReleaseYear)))
            .Select(game => NewGame(game.Title, game.Publisher, game.ReleaseYear, game.Category, game.MinPlayers, game.MaxPlayers, game.PlayingTimeMinutes)));

        return (await gameRepository.SearchAsync())
            .GroupBy(game => (game.Title, game.Publisher))
            .ToDictionary(group => group.Key, group => group.First().Id);
    }

    private static Dictionary<(string Owner, string Title), CollectionRecord> NewRecords(
        Dictionary<string, string> memberIds,
        Dictionary<(string Title, string Publisher), int> gameIds) =>
        Records.ToDictionary(
            record => (record.Owner, record.Title),
            record => new CollectionRecord
            {
                OwnerId = memberIds[record.Owner],
                GameId = gameIds[(record.Title, record.Publisher)],
                Status = record.Status,
                Plays = record.Plays,
                Rating = record.Rating,
                Note = record.Note,
            });

    private static IEnumerable<Shelf> NewShelves(
        Dictionary<string, string> memberIds,
        Dictionary<(string Owner, string Title), CollectionRecord> records) =>
        Shelves.Select(shelf => new Shelf
        {
            OwnerId = memberIds[shelf.Owner],
            Name = shelf.Name,
            Description = shelf.Description,
            IsPublic = shelf.IsPublic,
            Records = shelf.Titles.Select(title => records[(shelf.Owner, title)]).ToList(),
        });

    // Lending list with "the box at the cousin's": on loan since 2019 and never returned
    private static object[] NewLending(
        Dictionary<string, string> memberIds,
        Dictionary<(string Title, string Publisher), int> gameIds)
    {
        var today = TimeProvider.System.ClubToday();
        var cousinBox = new Box
        {
            OwnerId = memberIds["thijs"],
            GameId = gameIds[("Pandemic Legacy: Season 1", "Z-Man Games")],
            Condition = "Kaarten gesleeved, één stickervel mist",
        };
        var catanBox = new Box
        {
            OwnerId = memberIds["daan"],
            GameId = gameIds[("Catan", "999 Games")],
            Condition = "Compleet, doos iets ingedeukt",
        };

        var cousinRequest = new LoanRequest
        {
            Box = cousinBox,
            RequesterId = memberIds["milan"],
            Status = LoanRequestStatus.Approved,
            CreatedOn = new DateOnly(2019, 3, 1),
        };

        return
        [
            cousinBox,
            cousinRequest,
            // Fixed dates: this loan is always late
            new Loan
            {
                Box = cousinBox,
                LoanRequest = cousinRequest,
                BorrowerId = memberIds["milan"],
                StartDate = new DateOnly(2019, 3, 7),
                ReturnDate = new DateOnly(2019, 4, 4),
            },
            catanBox,
            new LoanRequest
            {
                Box = catanBox, RequesterId = memberIds["noor"], Status = LoanRequestStatus.Pending, CreatedOn = today.AddDays(-3),
            },
            new LoanRequest
            {
                Box = catanBox, RequesterId = memberIds["emma"], Status = LoanRequestStatus.Pending, CreatedOn = today.AddDays(-1),
            },
            new Box
            {
                OwnerId = memberIds["noor"],
                GameId = gameIds[("Codenames", "White Goblin Games")],
                Condition = "Tien jaar oud, alles zit erin, hoeken met tape gerepareerd",
            },
        ];
    }

    // A full night: 12 signups for 5 spots, so 5 confirmed and 7 on the waiting list
    private static GameSession NewFullSession(
        Dictionary<string, string> memberIds,
        Dictionary<(string Title, string Publisher), int> gameIds)
    {
        var firstSignup = DateTime.Now.AddDays(-2);
        return new GameSession
        {
            HostId = memberIds["sanne"],
            Title = "Grote spelavond in de clubruimte",
            StartsAt = DateTime.Today.AddDays(7).AddHours(19.5),
            Place = "Clubruimte",
            Capacity = 5,
            // In order of signing up: the first five get a spot, the rest wait
            Signups = Members
                .Select(member => member.UserName)
                .Where(userName => userName != "sanne")
                .Take(12)
                .Select((userName, index) => new Signup
                {
                    MemberId = memberIds[userName],
                    IsConfirmed = index < 5,
                    CreatedAt = firstSignup.AddMinutes(10 * index),
                    BroughtGameId = index == 0 ? gameIds[("Catan", "999 Games")] : null,
                })
                .ToList(),
        };
    }

    // Wishlists with, on one wish, an expired offer (older than the validity period) and a valid one
    private static object[] NewTrading(
        Dictionary<string, string> memberIds,
        Dictionary<(string Title, string Publisher), int> gameIds)
    {
        var today = TimeProvider.System.ClubToday();
        var wish = new WishlistItem
        {
            OwnerId = memberIds["sanne"],
            GameId = gameIds[("Gloomhaven", "Cephalofair Games")],
            Priority = 1,
            Note = "Compleet, taal maakt niet uit.",
        };

        return
        [
            wish,
            new Offer
            {
                WishlistItem = wish,
                OfferedById = memberIds["noor"],
                AskedGameId = gameIds[("Wingspan", "Stonemaier Games")],
                CreatedOn = today.AddDays(-20),
                Status = OfferStatus.Open,
            },
            new Offer
            {
                WishlistItem = wish,
                OfferedById = memberIds["daan"],
                AskedGameId = gameIds[("Dixit", "Libellud")],
                CreatedOn = today.AddDays(-1),
                Status = OfferStatus.Open,
            },
            new WishlistItem { OwnerId = memberIds["daan"], GameId = gameIds[("Wingspan", "Stonemaier Games")], Priority = 1 },
            new WishlistItem
            {
                OwnerId = memberIds["noor"],
                GameId = gameIds[("Catan", "999 Games")],
                Priority = 2,
                Note = "Liefst de Nederlandse editie.",
            },
        ];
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
                $"Demolid '{userName}' kon niet worden aangemaakt: {string.Join(", ", result.Errors.Select(error => error.Description))}");
    }
}
