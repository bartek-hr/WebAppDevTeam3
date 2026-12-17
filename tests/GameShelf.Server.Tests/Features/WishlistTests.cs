
using GameShelf.Server.Data;
using GameShelf.Server.Features.Wishlist;
using GameShelf.Server.Models;
using GameShelf.Server.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GameShelf.Server.Tests.Features;

public class WishlistTests
{
    private readonly GameShelfDbContext _context;
    private readonly WishlistService _service;

    public WishlistTests()
    {
        var options = new DbContextOptionsBuilder<GameShelfDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _context = new GameShelfDbContext(options);
        _service = new WishlistService(new WishlistItemRepository(_context), new GameRepository(_context));
    }

    private async Task SetupDatabase()
    {
        var member = new Member
        {
            Id = "member123",
            UserName = "TestUser"
        };

        var game = new Game
        {
            Id = 1,
            Title = "Minecraft"
        };

        _context.Users.Add(member);
        _context.Games.Add(game);

        await _context.SaveChangesAsync();
    }

    [Fact]
    public async Task CreateAsync_ShouldCreateWishlistItem()
    {
        await SetupDatabase();

        var dto = new CreateWishlistItemDto
        {
            GameId = 1,
            Priority = 5,
            Note = "Looking for Minecraft"
        };

        var result = await _service.CreateAsync("member123", dto);

        Assert.NotNull(result);
        Assert.Equal(1, result.GameId);
        Assert.Equal(5, result.Priority);
        Assert.Equal("Looking for Minecraft", result.Note);
        Assert.False(result.IsFulfilled);
    }

    [Fact]
    public async Task CreateAsync_ShouldRejectInvalidPriority()
    {
        await SetupDatabase();

        var dto = new CreateWishlistItemDto
        {
            GameId = 1,
            Priority = 10
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync("member123", dto));
    }

    [Fact]
    public async Task CreateAsync_ShouldRejectNonExistingGame()
    {
        await SetupDatabase();

        var dto = new CreateWishlistItemDto
        {
            GameId = 999,
            Priority = 3
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync("member123", dto));
    }

    [Fact]
    public async Task GetMyWishlistAsync_ShouldReturnOwnItems()
    {
        await SetupDatabase();

        await _service.CreateAsync("member123",
            new CreateWishlistItemDto
            {
                GameId = 1,
                Priority = 4
            });

        var result = await _service.GetMyWishlistAsync("member123");

        Assert.Single(result);
    }

    [Fact]
    public async Task GetByIdAsync_ShouldReturnWishlistItem()
    {
        await SetupDatabase();

        var created = await _service.CreateAsync("member123",
            new CreateWishlistItemDto
            {
                GameId = 1,
                Priority = 3
            });

        var result = await _service.GetByIdAsync(created.Id);

        Assert.NotNull(result);
        Assert.Equal(created.Id, result.Id);
    }

    [Fact]
    public async Task GetByIdAsync_ShouldReturnNullWhenNotFound()
    {
        var result = await _service.GetByIdAsync(999);

        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateAsync_ShouldUpdateOwnWishlistItem()
    {
        await SetupDatabase();

        var created = await _service.CreateAsync("member123",
            new CreateWishlistItemDto
            {
                GameId = 1,
                Priority = 2,
                Note = "Old note"
            });

        var updateDto = new UpdateWishlistItemDto
        {
            GameId = 1,
            Priority = 5,
            Note = "Updated note"
        };

        var result = await _service.UpdateAsync(
            created.Id, "member123", updateDto);

        Assert.NotNull(result);
        Assert.Equal(5, result.Priority);
        Assert.Equal("Updated note", result.Note);
    }

    [Fact]
    public async Task UpdateAsync_ShouldNotUpdateAnotherMembersItem()
    {
        await SetupDatabase();

        var created = await _service.CreateAsync("member123",
            new CreateWishlistItemDto
            {
                GameId = 1,
                Priority = 3
            });

        var dto = new UpdateWishlistItemDto
        {
            GameId = 1,
            Priority = 5
        };

        var result = await _service.UpdateAsync(
            created.Id, "anotherMember", dto);

        Assert.Null(result);
    }

    [Fact]
    public async Task DeleteAsync_ShouldDeleteOwnWishlistItem()
    {
        await SetupDatabase();

        var created = await _service.CreateAsync("member123",
            new CreateWishlistItemDto
            {
                GameId = 1,
                Priority = 3
            });

        var result = await _service.DeleteAsync(
            created.Id, "member123");

        Assert.True(result);

        var deleted = await _service.GetByIdAsync(created.Id);

        Assert.Null(deleted);
    }

    [Fact]
    public async Task DeleteAsync_ShouldNotDeleteAnotherMembersItem()
    {
        await SetupDatabase();

        var created = await _service.CreateAsync("member123",
            new CreateWishlistItemDto
            {
                GameId = 1,
                Priority = 3
            });

        var result = await _service.DeleteAsync(
            created.Id, "anotherMember");

        Assert.False(result);
    }

    [Fact]
    public async Task CanReceiveOffersAsync_ShouldReturnTrueWhenNotFulfilled()
    {
        await SetupDatabase();

        var created = await _service.CreateAsync("member123",
            new CreateWishlistItemDto
            {
                GameId = 1,
                Priority = 3
            });

        var result = await _service.CanReceiveOffersAsync(created.Id);

        Assert.True(result);
    }

    [Fact]
    public async Task CanReceiveOffersAsync_ShouldReturnFalseWhenFulfilled()
    {
        await SetupDatabase();

        var created = await _service.CreateAsync("member123",
            new CreateWishlistItemDto
            {
                GameId = 1,
                Priority = 3
            });

        var item = await _context.WishlistItems
            .FindAsync(created.Id);

        item!.IsFulfilled = true;

        await _context.SaveChangesAsync();

        var result = await _service.CanReceiveOffersAsync(created.Id);

        Assert.False(result);
    }

    [Fact]
    public async Task CanReceiveOffersAsync_ShouldReturnFalseWhenNotFound()
    {
        var result = await _service.CanReceiveOffersAsync(999);

        Assert.False(result);
    }

    [Fact]
    public async Task UpdateAsync_ShouldRejectFulfilledItem()
    {
        await SetupDatabase();

        var created = await _service.CreateAsync("member123",
            new CreateWishlistItemDto
            {
                GameId = 1,
                Priority = 3
            });

        var item = await _context.WishlistItems.FindAsync(created.Id);

        item!.IsFulfilled = true;

        await _context.SaveChangesAsync();

        var dto = new UpdateWishlistItemDto
        {
            GameId = 1,
            Priority = 5
        };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.UpdateAsync(
                created.Id, "member123", dto));
    }

    private async Task<int> CreateItemWithOfferAsync()
    {
        _context.Users.Add(new Member { Id = "bidder456", UserName = "Bidder" });
        _context.Games.Add(new Game { Id = 2, Title = "Catan" });
        await _context.SaveChangesAsync();

        var created = await _service.CreateAsync("member123",
            new CreateWishlistItemDto
            {
                GameId = 1,
                Priority = 3,
                Note = "Old note"
            });

        _context.Offers.Add(new Offer
        {
            WishlistItemId = created.Id,
            OfferedById = "bidder456",
            AskedGameId = 2,
            CreatedOn = DateOnly.FromDateTime(DateTime.Today),
            Status = OfferStatus.Open
        });
        await _context.SaveChangesAsync();

        return created.Id;
    }

    [Fact]
    public async Task DeleteAsync_ShouldRejectItemWithOffers()
    {
        await SetupDatabase();
        var itemId = await CreateItemWithOfferAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.DeleteAsync(itemId, "member123"));

        Assert.True(await _context.WishlistItems.AnyAsync(item => item.Id == itemId));
    }

    [Fact]
    public async Task UpdateAsync_ShouldRejectGameChangeWhenItemHasOffers()
    {
        await SetupDatabase();
        var itemId = await CreateItemWithOfferAsync();

        var dto = new UpdateWishlistItemDto
        {
            GameId = 2,
            Priority = 3
        };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.UpdateAsync(itemId, "member123", dto));
    }

    [Fact]
    public async Task UpdateAsync_ShouldAllowPriorityAndNoteChangeWhenItemHasOffers()
    {
        await SetupDatabase();
        var itemId = await CreateItemWithOfferAsync();

        var dto = new UpdateWishlistItemDto
        {
            GameId = 1,
            Priority = 5,
            Note = "Updated note"
        };

        var result = await _service.UpdateAsync(itemId, "member123", dto);

        Assert.NotNull(result);
        Assert.Equal(1, result.GameId);
        Assert.Equal(5, result.Priority);
        Assert.Equal("Updated note", result.Note);
    }
}
