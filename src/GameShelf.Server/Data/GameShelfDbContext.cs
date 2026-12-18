using GameShelf.Server.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Data;

public class GameShelfDbContext(DbContextOptions<GameShelfDbContext> options)
    : IdentityDbContext<Member>(options)
{
    public DbSet<Game> Games => Set<Game>();
    public DbSet<CollectionRecord> CollectionRecords => Set<CollectionRecord>();
    public DbSet<Shelf> Shelves => Set<Shelf>();
    public DbSet<Box> Boxes => Set<Box>();
    public DbSet<LoanRequest> LoanRequests => Set<LoanRequest>();
    public DbSet<Loan> Loans => Set<Loan>();
    public DbSet<GameSession> GameSessions => Set<GameSession>();
    public DbSet<Signup> Signups => Set<Signup>();
    public DbSet<WishlistItem> WishlistItems => Set<WishlistItem>();
    public DbSet<Offer> Offers => Set<Offer>();

    // Statussen als tekst opslaan, gelijk aan wat de frontend verstuurt
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<RecordStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<LoanRequestStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<OfferStatus>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Een plank bevat records uit de collectie. De koppeltabel houdt cascade delete: een record
        // uit de collectie halen haalt het van elke plank (casus).
        builder.Entity<Shelf>().HasMany(shelf => shelf.Records).WithMany(record => record.Shelves);

        // Verder nergens automatisch meeverwijderen: SQL Server weigert meerdere cascade-paden
        // (lid -> plank -> koppeltabel en lid -> record -> koppeltabel) en wat er met aanvragen,
        // leningen of biedingen gebeurt is een regel uit de casus, geen databasegedrag.
        var ownForeignKeys = builder.Model.GetEntityTypes()
            .Where(type => type.ClrType.Namespace == typeof(Game).Namespace)
            .SelectMany(type => type.GetForeignKeys());
        foreach (var foreignKey in ownForeignKeys)
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;

        // One loan per request; loans without a request (LoanRequestId is null) are not limited
        builder.Entity<Loan>()
            .HasIndex(loan => loan.LoanRequestId)
            .IsUnique()
            .HasFilter("[LoanRequestId] IS NOT NULL");

        // At most one accepted offer per wishlist item, also when two accepts race. The plain foreign key
        // index is declared too, otherwise EF replaces it with this filtered one.
        builder.Entity<Offer>().HasIndex(offer => offer.WishlistItemId);
        builder.Entity<Offer>()
            .HasIndex(offer => offer.WishlistItemId, "IX_Offers_WishlistItemId_Accepted")
            .IsUnique()
            .HasFilter("[Status] = 'Accepted'");
    }
}
