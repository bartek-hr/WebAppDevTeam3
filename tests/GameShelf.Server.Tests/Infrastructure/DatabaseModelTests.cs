using GameShelf.Server.Data;
using GameShelf.Server.Models;
using GameShelf.Server.Repositories;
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

    [Fact]
    public void A_loan_request_becomes_at_most_one_loan()
    {
        using var context = CreateContext();

        var index = context.Model.FindEntityType(typeof(Loan))!.GetIndexes()
            .Single(i => i.Properties.Single().Name == nameof(Loan.LoanRequestId));
        Assert.True(index.IsUnique);
        Assert.Equal("[LoanRequestId] IS NOT NULL", index.GetFilter());
    }

    [Fact]
    public void A_wishlist_item_has_at_most_one_accepted_offer_and_keeps_its_foreign_key_index()
    {
        using var context = CreateContext();

        var indexes = context.Model.FindEntityType(typeof(Offer))!.GetIndexes()
            .Where(i => i.Properties.Single().Name == nameof(Offer.WishlistItemId))
            .ToList();
        var accepted = Assert.Single(indexes, i => i.IsUnique);
        Assert.Equal("[Status] = 'Accepted'", accepted.GetFilter());
        Assert.Contains(indexes, i => !i.IsUnique && i.GetFilter() is null);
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

    [Fact]
    public void Approved_awaiting_loan_query_translates_to_sql_server()
    {
        using var context = CreateContext();

        var sql = new LoanRequestRepository(context).ApprovedAwaitingLoan(1).ToQueryString();

        Assert.Contains("NOT EXISTS", sql);
        Assert.Contains("[LoanRequestId]", sql);
        Assert.Contains("N'Approved'", sql);
    }
}
