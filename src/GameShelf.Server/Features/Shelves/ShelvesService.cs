using GameShelf.Server.Data;
using GameShelf.Server.Models;
using GameShelf.Server.Shared;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Features.Shelves;

public interface IShelvesService
{
    Task<ServiceResult<List<ShelfDto>>> GetOwnShelvesAsync(string callerId, CancellationToken cancellationToken = default);
    Task<ServiceResult<List<ShelfDto>>> GetMemberShelvesAsync(string memberId, string callerId, CancellationToken cancellationToken = default);
    Task<ServiceResult<ShelfDetailDto>> GetByIdAsync(int shelfId, string callerId, CancellationToken cancellationToken = default);
    Task<ServiceResult<ShelfDto>> CreateAsync(string callerId, SaveShelfRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<ShelfDto>> UpdateAsync(int shelfId, string callerId, SaveShelfRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult> DeleteAsync(int shelfId, string callerId, CancellationToken cancellationToken = default);
    Task<ServiceResult<ShelfDto>> AddRecordAsync(int shelfId, int recordId, string callerId, CancellationToken cancellationToken = default);
    Task<ServiceResult> RemoveRecordAsync(int shelfId, int recordId, string callerId, CancellationToken cancellationToken = default);
}

public sealed class ShelvesService(GameShelfDbContext db) : IShelvesService
{
    public async Task<ServiceResult<List<ShelfDto>>> GetOwnShelvesAsync(
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var shelves = await QueryShelfDtosAsync(
            db.Shelves.AsNoTracking().Where(s => s.OwnerId == callerId),
            cancellationToken);

        return ServiceResult<List<ShelfDto>>.Ok(shelves);
    }

    public async Task<ServiceResult<List<ShelfDto>>> GetMemberShelvesAsync(
        string memberId,
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var memberExists = await db.Users.AnyAsync(m => m.Id == memberId, cancellationToken);
        if (!memberExists)
            return ServiceResult<List<ShelfDto>>.NotFound("Lid niet gevonden.");

        var shelves = await QueryShelfDtosAsync(
            db.Shelves.AsNoTracking().Where(s => s.OwnerId == memberId && (s.IsPublic || s.OwnerId == callerId)),
            cancellationToken);

        return ServiceResult<List<ShelfDto>>.Ok(shelves);
    }

    public async Task<ServiceResult<ShelfDetailDto>> GetByIdAsync(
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
            return ServiceResult<ShelfDetailDto>.NotFound("Plank niet gevonden.");

        return ServiceResult<ShelfDetailDto>.Ok(shelf.ToShelfDetailDto());
    }

    public async Task<ServiceResult<ShelfDto>> CreateAsync(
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

        var dto = new ShelfDto(shelf.Id, shelf.OwnerId, shelf.Name, shelf.Description, shelf.IsPublic, []);
        return ServiceResult<ShelfDto>.Created(dto, $"/api/shelves/{shelf.Id}");
    }

    public async Task<ServiceResult<ShelfDto>> UpdateAsync(
        int shelfId,
        string callerId,
        SaveShelfRequest request,
        CancellationToken cancellationToken = default)
    {
        var shelf = await db.Shelves
            .Include(s => s.Records)
            .FirstOrDefaultAsync(s => s.Id == shelfId && s.OwnerId == callerId, cancellationToken);

        if (shelf is null)
            return ServiceResult<ShelfDto>.NotFound("Plank niet gevonden.");

        shelf.Name = request.Name!.Trim();
        shelf.Description = (request.Description ?? string.Empty).Trim();
        shelf.IsPublic = request.IsPublic;

        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<ShelfDto>.Ok(shelf.ToShelfDto());
    }

    public async Task<ServiceResult> DeleteAsync(
        int shelfId,
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var shelf = await db.Shelves
            .Include(s => s.Records)
            .FirstOrDefaultAsync(s => s.Id == shelfId && s.OwnerId == callerId, cancellationToken);

        if (shelf is null)
            return ServiceResult.NotFound("Plank niet gevonden.");

        // Koppelingen expliciet leegmaken zodat ze zowel op SQL Server als in EF InMemory verdwijnen
        shelf.Records.Clear();
        db.Shelves.Remove(shelf);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult.NoContent();
    }

    public async Task<ServiceResult<ShelfDto>> AddRecordAsync(
        int shelfId,
        int recordId,
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var shelf = await db.Shelves
            .Include(s => s.Records)
            .FirstOrDefaultAsync(s => s.Id == shelfId && s.OwnerId == callerId, cancellationToken);

        if (shelf is null)
            return ServiceResult<ShelfDto>.NotFound("Plank niet gevonden.");

        var record = await db.CollectionRecords
            .FirstOrDefaultAsync(r => r.Id == recordId && r.OwnerId == callerId, cancellationToken);

        if (record is null)
            return ServiceResult<ShelfDto>.BadRequest("Kies een game uit je eigen collectie.");

        if (shelf.Records.Any(r => r.Id == record.Id))
            return ServiceResult<ShelfDto>.Conflict("Deze game staat al op de plank.");

        shelf.Records.Add(record);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<ShelfDto>.Ok(shelf.ToShelfDto());
    }

    public async Task<ServiceResult> RemoveRecordAsync(
        int shelfId,
        int recordId,
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var shelf = await db.Shelves
            .Include(s => s.Records)
            .FirstOrDefaultAsync(s => s.Id == shelfId && s.OwnerId == callerId, cancellationToken);

        if (shelf is null)
            return ServiceResult.NotFound("Plank niet gevonden.");

        var record = shelf.Records.FirstOrDefault(r => r.Id == recordId);
        if (record is null)
            return ServiceResult.NotFound("Game staat niet op deze plank.");

        shelf.Records.Remove(record);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult.NoContent();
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
}
