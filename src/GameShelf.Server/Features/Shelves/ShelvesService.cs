using GameShelf.Server.Models;
using GameShelf.Server.Repositories;
using GameShelf.Server.Shared;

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

public sealed class ShelvesService(
    IShelfRepository shelfRepository,
    ICollectionRecordRepository recordRepository,
    IMemberRepository memberRepository) : IShelvesService
{
    public async Task<ServiceResult<List<ShelfDto>>> GetOwnShelvesAsync(
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var shelves = await shelfRepository.GetVisibleByOwnerAsync(callerId, callerId, cancellationToken);

        return ServiceResult<List<ShelfDto>>.Ok(shelves.Select(shelf => shelf.ToShelfDto()).ToList());
    }

    public async Task<ServiceResult<List<ShelfDto>>> GetMemberShelvesAsync(
        string memberId,
        string callerId,
        CancellationToken cancellationToken = default)
    {
        if (!await memberRepository.ExistsAsync(memberId, cancellationToken))
            return ServiceResult<List<ShelfDto>>.NotFound("Lid niet gevonden.");

        var shelves = await shelfRepository.GetVisibleByOwnerAsync(memberId, callerId, cancellationToken);

        return ServiceResult<List<ShelfDto>>.Ok(shelves.Select(shelf => shelf.ToShelfDto()).ToList());
    }

    public async Task<ServiceResult<ShelfDetailDto>> GetByIdAsync(
        int shelfId,
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var shelf = await shelfRepository.GetVisibleWithGamesAsync(shelfId, callerId, cancellationToken);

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

        await shelfRepository.AddAsync(shelf, cancellationToken);

        return ServiceResult<ShelfDto>.Created(shelf.ToShelfDto(), $"/api/shelves/{shelf.Id}");
    }

    public async Task<ServiceResult<ShelfDto>> UpdateAsync(
        int shelfId,
        string callerId,
        SaveShelfRequest request,
        CancellationToken cancellationToken = default)
    {
        var shelf = await shelfRepository.FindOwnedAsync(shelfId, callerId, cancellationToken);

        if (shelf is null)
            return ServiceResult<ShelfDto>.NotFound("Plank niet gevonden.");

        shelf.Name = request.Name!.Trim();
        shelf.Description = (request.Description ?? string.Empty).Trim();
        shelf.IsPublic = request.IsPublic;

        await shelfRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<ShelfDto>.Ok(shelf.ToShelfDto());
    }

    public async Task<ServiceResult> DeleteAsync(
        int shelfId,
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var shelf = await shelfRepository.FindOwnedAsync(shelfId, callerId, cancellationToken);

        if (shelf is null)
            return ServiceResult.NotFound("Plank niet gevonden.");

        await shelfRepository.DeleteAsync(shelf, cancellationToken);

        return ServiceResult.NoContent();
    }

    public async Task<ServiceResult<ShelfDto>> AddRecordAsync(
        int shelfId,
        int recordId,
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var shelf = await shelfRepository.FindOwnedAsync(shelfId, callerId, cancellationToken);

        if (shelf is null)
            return ServiceResult<ShelfDto>.NotFound("Plank niet gevonden.");

        var record = await recordRepository.FindOwnedAsync(recordId, callerId, cancellationToken);

        if (record is null)
            return ServiceResult<ShelfDto>.BadRequest("Kies een game uit je eigen collectie.");

        if (shelf.Records.Any(existing => existing.Id == record.Id))
            return ServiceResult<ShelfDto>.Conflict("Deze game staat al op de plank.");

        shelf.Records.Add(record);
        await shelfRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<ShelfDto>.Ok(shelf.ToShelfDto());
    }

    public async Task<ServiceResult> RemoveRecordAsync(
        int shelfId,
        int recordId,
        string callerId,
        CancellationToken cancellationToken = default)
    {
        var shelf = await shelfRepository.FindOwnedAsync(shelfId, callerId, cancellationToken);

        if (shelf is null)
            return ServiceResult.NotFound("Plank niet gevonden.");

        var record = shelf.Records.FirstOrDefault(existing => existing.Id == recordId);
        if (record is null)
            return ServiceResult.NotFound("Game staat niet op deze plank.");

        shelf.Records.Remove(record);
        await shelfRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult.NoContent();
    }
}
