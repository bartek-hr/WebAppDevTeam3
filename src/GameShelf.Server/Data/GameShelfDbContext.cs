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

    // Store statuses as text, the same as what the frontend sends
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<RecordStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<LoanRequestStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<OfferStatus>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // A shelf holds records from the collection. The join table keeps cascade delete: removing a record
        // from the collection takes it off every shelf (case).
        builder.Entity<Shelf>().HasMany(shelf => shelf.Records).WithMany(record => record.Shelves);

        // No automatic cascading anywhere else: SQL Server refuses multiple cascade paths
        // (member -> shelf -> join table and member -> record -> join table), and what happens to requests,
        // loans or offers is a rule from the case, not database behaviour.
        var ownForeignKeys = builder.Model.GetEntityTypes()
            .Where(type => type.ClrType.Namespace == typeof(Game).Namespace)
            .SelectMany(type => type.GetForeignKeys());
        foreach (var foreignKey in ownForeignKeys)
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;

        // One loan per request
        builder.Entity<Loan>()
            .HasIndex(loan => loan.LoanRequestId)
            .IsUnique()
            .HasFilter("[LoanRequestId] IS NOT NULL");
    }
}
