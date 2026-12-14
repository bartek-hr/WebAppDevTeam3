using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Tests.Infrastructure;

public class DatabaseModelTests
{
    // Het model bouwen en valideren maakt geen verbinding met de database
    private static GameShelfDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<GameShelfDbContext>().UseSqlServer("Server=unused").Options);

    [Fact]
    public void Model_is_valid_and_only_the_shelf_join_table_cascades()
    {
        using var context = CreateContext();

        var foreignKeys = context.Model.GetEntityTypes()
            .Where(type => type.ClrType.Namespace == typeof(Game).Namespace)
            .SelectMany(type => type.GetForeignKeys())
            .ToList();
        Assert.NotEmpty(foreignKeys);
        Assert.All(foreignKeys, fk => Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior));

        var joinTable = context.Model.FindEntityType(typeof(Shelf))!
            .FindSkipNavigation(nameof(Shelf.Records))!.JoinEntityType;
        Assert.All(joinTable.GetForeignKeys(), fk => Assert.Equal(DeleteBehavior.Cascade, fk.DeleteBehavior));
    }

    [Fact]
    public void Statuses_are_stored_as_text()
    {
        using var context = CreateContext();

        var status = context.Model.FindEntityType(typeof(Offer))!.FindProperty(nameof(Offer.Status))!;
        Assert.Equal(typeof(string), status.GetProviderClrType());
    }
}
