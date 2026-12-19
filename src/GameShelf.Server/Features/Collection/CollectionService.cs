using GameShelf.Server.Models;
using GameShelf.Server.Repositories;
using GameShelf.Server.Shared;

namespace GameShelf.Server.Features.Collection;

public interface ICollectionService
{
    Task<IReadOnlyList<CollectionRecordDto>> GetMyCollectionAsync(
        string ownerId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<CollectionRecordDto>> AddAsync(
        string ownerId,
        AddCollectionRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<CollectionRecordDto>> UpdateAsync(
        string ownerId,
        int recordId,
        UpdateCollectionRecordRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> DeleteAsync(
        string ownerId,
        int recordId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<ShelfSummaryDto>>> GetShelvesForRecordAsync(
        string ownerId,
        int recordId,
        CancellationToken cancellationToken = default);
}

public sealed class CollectionService(
    ICollectionRecordRepository recordRepository,
    IGameRepository gameRepository,
    IShelfRepository shelfRepository) : ICollectionService
{
    public const int MaxInProgress = 3;
    public const int MinRating = 1;
    public const int MaxRating = 5;
    public const int MaxNoteLength = 2000;

    public async Task<IReadOnlyList<CollectionRecordDto>> GetMyCollectionAsync(
        string ownerId,
        CancellationToken cancellationToken = default)
    {
        var records = await recordRepository.GetByOwnerAsync(ownerId, cancellationToken);

        return records.Select(record => record.ToDto()).ToList();
    }

    public async Task<ServiceResult<CollectionRecordDto>> AddAsync(
        string ownerId,
        AddCollectionRequest request,
        CancellationToken cancellationToken = default)
    {
        var game = await gameRepository.GetByIdAsync(request.GameId, cancellationToken);
        if (game is null)
            return ServiceResult<CollectionRecordDto>.BadRequest("Kies een bestaande game.");

        if (await recordRepository.OwnsGameAsync(ownerId, request.GameId, cancellationToken))
            return ServiceResult<CollectionRecordDto>.Conflict("Deze game staat al in je collectie.");

        var record = new CollectionRecord
        {
            OwnerId = ownerId,
            GameId = game.Id,
            Status = RecordStatus.NotPlayed,
            Plays = 0,
        };

        if (!await recordRepository.TryAddAsync(record, cancellationToken))
            return ServiceResult<CollectionRecordDto>.Conflict("Deze game staat al in je collectie.");

        return ServiceResult<CollectionRecordDto>.Created(
            record.ToDto(game),
            $"/api/collection/{record.Id}");
    }

    public async Task<ServiceResult<CollectionRecordDto>> UpdateAsync(
        string ownerId,
        int recordId,
        UpdateCollectionRecordRequest request,
        CancellationToken cancellationToken = default)
    {
        var record = await recordRepository.FindOwnedAsync(recordId, ownerId, cancellationToken);
        if (record is null)
            return ServiceResult<CollectionRecordDto>.NotFound("Record niet gevonden.");

        if (!Enum.IsDefined(request.Status))
        {
            return ServiceResult<CollectionRecordDto>.BadRequest(
                "Controleer status, aantal, beoordeling en notitie.");
        }

        if (request.Plays < 0 || request.Plays < record.Plays)
        {
            return ServiceResult<CollectionRecordDto>.BadRequest(
                "Het aantal keer gespeeld mag niet omlaag.");
        }

        if (request.Rating is < MinRating or > MaxRating)
        {
            return ServiceResult<CollectionRecordDto>.BadRequest(
                "Controleer status, aantal, beoordeling en notitie.");
        }

        var trimmedNote = request.Note?.Trim();
        if (trimmedNote?.Length > MaxNoteLength)
        {
            return ServiceResult<CollectionRecordDto>.BadRequest(
                "Gebruik maximaal 2000 tekens.");
        }

        // Playing for the first time sets the status to Played automatically (case)
        var effectiveStatus = record.Plays == 0 && request.Plays > 0
            ? RecordStatus.Played
            : request.Status;

        if (request.Rating is not null && effectiveStatus != RecordStatus.Played)
        {
            return ServiceResult<CollectionRecordDto>.BadRequest(
                "Eerst spelen, dan beoordelen.");
        }

        // Club rule from the case: at most 3 campaigns in progress at the same time
        if (effectiveStatus == RecordStatus.InProgress)
        {
            var otherInProgressCount = await recordRepository.CountOtherInProgressAsync(
                ownerId, record.Id, cancellationToken);
            if (otherInProgressCount >= MaxInProgress)
            {
                return ServiceResult<CollectionRecordDto>.BadRequest(
                    "Maak eerst een campagne af: maximaal 3 campagnes tegelijk.");
            }
        }

        record.Status = effectiveStatus;
        record.Plays = request.Plays;
        record.Rating = request.Rating;
        record.Note = string.IsNullOrEmpty(trimmedNote) ? null : trimmedNote;

        await recordRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<CollectionRecordDto>.Ok(record.ToDto());
    }

    public async Task<ServiceResult> DeleteAsync(
        string ownerId,
        int recordId,
        CancellationToken cancellationToken = default)
    {
        var record = await recordRepository.FindOwnedAsync(recordId, ownerId, cancellationToken);
        if (record is null)
            return ServiceResult.NotFound("Record niet gevonden.");

        await recordRepository.DeleteAsync(record, cancellationToken);

        return ServiceResult.NoContent();
    }

    public async Task<ServiceResult<IReadOnlyList<ShelfSummaryDto>>> GetShelvesForRecordAsync(
        string ownerId,
        int recordId,
        CancellationToken cancellationToken = default)
    {
        if (!await recordRepository.IsOwnedAsync(recordId, ownerId, cancellationToken))
            return ServiceResult<IReadOnlyList<ShelfSummaryDto>>.NotFound("Record niet gevonden.");

        var shelves = await shelfRepository.GetByRecordAsync(recordId, ownerId, cancellationToken);

        return ServiceResult<IReadOnlyList<ShelfSummaryDto>>.Ok(
            shelves.Select(shelf => shelf.ToSummaryDto()).ToList());
    }
}
