using GameShelf.Server.Data;
using GameShelf.Server.Dtos;
using GameShelf.Server.Features.Collection;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Services;

public class ShelfService(GameShelfDbContext db) : IShelfService
{
    public async Task<List<ShelfDto>> GetOwnShelvesAsync(string callerId, CancellationToken cancellationToken = default)
    {
        return await QueryShelfDtosAsync(
            db.Shelves.AsNoTracking().Where(s => s.OwnerId == callerId),
            cancellationToken);
    }

    public async Task<ShelfResult<List<ShelfDto>>> GetMemberShelvesAsync(
        string memberId,
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var memberExists = await db.Users.AnyAsync(m => m.Id == memberId, cancellationToken);
        if (!memberExists)
            return ShelfResult<List<ShelfDto>>.Fail(ShelfErrorKind.NotFound, "Lid niet gevonden.");

        var shelves = await QueryShelfDtosAsync(
            db.Shelves.AsNoTracking().Where(s => s.OwnerId == memberId && (s.IsPublic || s.OwnerId == callerId)),
            cancellationToken);

        return ShelfResult<List<ShelfDto>>.Ok(shelves);
    }

    public async Task<ShelfDetailDto?> GetByIdAsync(
        int shelfId,
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var shelf = await db.Shelves
            .AsNoTracking()
            .Include(s => s.Records)
            .ThenInclude(r => r.Game)
            .FirstOrDefaultAsync(
                s => s.Id == shelfId && (s.OwnerId == callerId || s.IsPublic),
                cancellationToken);

        if (shelf is null)
            return null;

        var records = shelf.Records
            .OrderBy(r => r.Id)
            .Select(r => r.ToDto())
            .ToList();

        return new ShelfDetailDto(
            shelf.Id,
            shelf.OwnerId,
            shelf.Name,
            shelf.Description,
            shelf.IsPublic,
            records.Select(r => r.Id).ToList(),
            records);
    }

    public async Task<ShelfDto> CreateAsync(
        string callerId,
        SaveShelfRequest request,
        CancellationToken cancellationToken = default)
    {
        var shelf = new Shelf
        {
            OwnerId = callerId,
            Name = request.Name!.Trim(),
            Description = (request.Description ?? string.Empty).Trim(),
            IsPublic = request.IsPublic,
        };

        db.Shelves.Add(shelf);
        await db.SaveChangesAsync(cancellationToken);

        return new ShelfDto(shelf.Id, shelf.OwnerId, shelf.Name, shelf.Description, shelf.IsPublic, []);
    }

    public async Task<ShelfDto?> UpdateAsync(
        int shelfId,
        string callerId,
        SaveShelfRequest request,
        CancellationToken cancellationToken = default)
    {
        var shelf = await db.Shelves
            .Include(s => s.Records)
            .FirstOrDefaultAsync(s => s.Id == shelfId && s.OwnerId == callerId, cancellationToken);

        if (shelf is null)
            return null;

        shelf.Name = request.Name!.Trim();
        shelf.Description = (request.Description ?? string.Empty).Trim();
        shelf.IsPublic = request.IsPublic;

        await db.SaveChangesAsync(cancellationToken);

        return ToDto(shelf);
    }

    public async Task<bool> DeleteAsync(
        int shelfId,
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var shelf = await db.Shelves
            .Include(s => s.Records)
            .FirstOrDefaultAsync(s => s.Id == shelfId && s.OwnerId == callerId, cancellationToken);

        if (shelf is null)
            return false;

        // Koppelingen expliciet leegmaken zodat ze zowel op SQL Server als in EF InMemory verdwijnen
        shelf.Records.Clear();
        db.Shelves.Remove(shelf);
        await db.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<ShelfResult<ShelfDto>> AddRecordAsync(
        int shelfId,
        int recordId,
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var shelf = await db.Shelves
            .Include(s => s.Records)
            .FirstOrDefaultAsync(s => s.Id == shelfId && s.OwnerId == callerId, cancellationToken);

        if (shelf is null)
            return ShelfResult<ShelfDto>.Fail(ShelfErrorKind.NotFound, "Plank niet gevonden.");

        var record = await db.CollectionRecords
            .FirstOrDefaultAsync(r => r.Id == recordId && r.OwnerId == callerId, cancellationToken);

        if (record is null)
            return ShelfResult<ShelfDto>.Fail(ShelfErrorKind.BadRequest, "Kies een game uit je eigen collectie.");

        if (shelf.Records.Any(r => r.Id == record.Id))
            return ShelfResult<ShelfDto>.Fail(ShelfErrorKind.Conflict, "Deze game staat al op de plank.");

        shelf.Records.Add(record);
        await db.SaveChangesAsync(cancellationToken);

        return ShelfResult<ShelfDto>.Ok(ToDto(shelf));
    }

    public async Task<ShelfResult> RemoveRecordAsync(
        int shelfId,
        int recordId,
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var shelf = await db.Shelves
            .Include(s => s.Records)
            .FirstOrDefaultAsync(s => s.Id == shelfId && s.OwnerId == callerId, cancellationToken);

        if (shelf is null)
            return ShelfResult.Fail(ShelfErrorKind.NotFound, "Plank niet gevonden.");

        var record = shelf.Records.FirstOrDefault(r => r.Id == recordId);
        if (record is null)
            return ShelfResult.Fail(ShelfErrorKind.NotFound, "Game staat niet op deze plank.");

        shelf.Records.Remove(record);
        await db.SaveChangesAsync(cancellationToken);

        return ShelfResult.Ok();
    }

    private static async Task<List<ShelfDto>> QueryShelfDtosAsync(
        IQueryable<Shelf> query,
        CancellationToken cancellationToken)
    {
        var shelves = await query
            .OrderBy(s => s.Id)
            .Select(s => new
            {
                s.Id,
                s.OwnerId,
                s.Name,
                s.Description,
                s.IsPublic,
                RecordIds = s.Records.OrderBy(r => r.Id).Select(r => r.Id).ToList(),
            })
            .ToListAsync(cancellationToken);

        return shelves
            .Select(s => new ShelfDto(s.Id, s.OwnerId, s.Name, s.Description, s.IsPublic, s.RecordIds))
            .ToList();
    }

    private static ShelfDto ToDto(Shelf shelf) =>
        new(
            shelf.Id,
            shelf.OwnerId,
            shelf.Name,
            shelf.Description,
            shelf.IsPublic,
            shelf.Records.OrderBy(r => r.Id).Select(r => r.Id).ToList());
}
