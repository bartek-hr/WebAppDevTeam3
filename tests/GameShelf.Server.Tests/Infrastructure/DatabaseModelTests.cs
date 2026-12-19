using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Tests.Infrastructure;

public class DatabaseModelTests
{
    // Building and validating the model does not connect to the database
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

    [Fact]
    public void A_loan_request_becomes_at_most_one_loan()
    {
        using var context = CreateContext();

        var index = context.Model.FindEntityType(typeof(Loan))!.GetIndexes()
            .Single(index => index.Properties.Single().Name == nameof(Loan.LoanRequestId));
        Assert.True(index.IsUnique);
        Assert.Equal("[LoanRequestId] IS NOT NULL", index.GetFilter());
    }

    [Theory]
    [InlineData(typeof(LoanRequest))]
    [InlineData(typeof(Offer))]
    [InlineData(typeof(WishlistItem))]
    public void Rows_changed_by_approve_or_accept_have_a_row_version(Type entity)
    {
        using var context = CreateContext();

        var rowVersion = context.Model.FindEntityType(entity)!.FindProperty("RowVersion")!;
        Assert.True(rowVersion.IsConcurrencyToken);
        Assert.Equal("rowversion", rowVersion.GetColumnType());
    }
}
