using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Features.Collection;

public sealed class CollectionService(GameShelfDbContext db) : ICollectionService
{
    public const int MaxInProgress = 3;
    public const int MinRating = 1;
    public const int MaxRating = 5;
    public const int MaxNoteLength = 2000;

    public async Task<IReadOnlyList<CollectionRecordDto>> GetMyCollectionAsync(
        string ownerId,
        CancellationToken cancellationToken = default)
    {
        var records = await db.CollectionRecords
            .AsNoTracking()
            .Include(record => record.Game)
            .Where(record => record.OwnerId == ownerId)
            .OrderBy(record => record.Id)
            .ToListAsync(cancellationToken);

        return records.Select(record => record.ToDto()).ToList();
    }

    public async Task<CollectionResult<CollectionRecordDto>> AddAsync(
        string ownerId,
        AddCollectionRequest request,
        CancellationToken cancellationToken = default)
    {
        var game = await db.Games
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.Id == request.GameId, cancellationToken);
        if (game is null)
            return CollectionResult<CollectionRecordDto>.BadRequest("Kies een bestaande game.");

        var alreadyOwned = await db.CollectionRecords
            .AnyAsync(
                record => record.OwnerId == ownerId && record.GameId == request.GameId,
                cancellationToken);
        if (alreadyOwned)
            return CollectionResult<CollectionRecordDto>.Conflict("Deze game staat al in je collectie.");

        var record = new CollectionRecord
        {
            OwnerId = ownerId,
            GameId = game.Id,
            Status = RecordStatus.NotPlayed,
            Plays = 0,
        };

        db.CollectionRecords.Add(record);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return CollectionResult<CollectionRecordDto>.Conflict("Deze game staat al in je collectie.");
        }

        return CollectionResult<CollectionRecordDto>.Success(record.ToDto(game));
    }

    public async Task<CollectionResult<CollectionRecordDto>> UpdateAsync(
        string ownerId,
        int recordId,
        UpdateCollectionRecordRequest request,
        CancellationToken cancellationToken = default)
    {
        var record = await db.CollectionRecords
            .Include(r => r.Game)
            .FirstOrDefaultAsync(
                r => r.Id == recordId && r.OwnerId == ownerId,
                cancellationToken);
        if (record is null)
            return CollectionResult<CollectionRecordDto>.NotFound("Record niet gevonden.");

        if (!Enum.IsDefined(request.Status))
        {
            return CollectionResult<CollectionRecordDto>.BadRequest(
                "Controleer status, aantal, beoordeling en notitie.");
        }

        if (request.Plays < 0 || request.Plays < record.Plays)
        {
            return CollectionResult<CollectionRecordDto>.BadRequest(
                "Het aantal keer gespeeld mag niet omlaag.");
        }

        if (request.Rating is < MinRating or > MaxRating)
        {
            return CollectionResult<CollectionRecordDto>.BadRequest(
                "Controleer status, aantal, beoordeling en notitie.");
        }

        var trimmedNote = request.Note?.Trim();
        if (trimmedNote?.Length > MaxNoteLength)
        {
            return CollectionResult<CollectionRecordDto>.BadRequest(
                "Gebruik maximaal 2000 tekens.");
        }

        // Eerste keer spelen zet de status automatisch op Played (casus)
        var effectiveStatus = record.Plays == 0 && request.Plays > 0
            ? RecordStatus.Played
            : request.Status;

        if (request.Rating is not null && effectiveStatus != RecordStatus.Played)
        {
            return CollectionResult<CollectionRecordDto>.BadRequest(
                "Eerst spelen, dan beoordelen.");
        }

        // Clubregel uit de casus: maximaal 3 campagnes tegelijk bezig
        if (effectiveStatus == RecordStatus.InProgress)
        {
            var otherInProgressCount = await db.CollectionRecords
                .CountAsync(
                    r => r.OwnerId == ownerId && r.Id != record.Id && r.Status == RecordStatus.InProgress,
                    cancellationToken);
            if (otherInProgressCount >= MaxInProgress)
            {
                return CollectionResult<CollectionRecordDto>.BadRequest(
                    "Maak eerst een campagne af: maximaal 3 campagnes tegelijk.");
            }
        }

        record.Status = effectiveStatus;
        record.Plays = request.Plays;
        record.Rating = request.Rating;
        record.Note = string.IsNullOrEmpty(trimmedNote) ? null : trimmedNote;

        await db.SaveChangesAsync(cancellationToken);

        return CollectionResult<CollectionRecordDto>.Success(record.ToDto());
    }

    public async Task<CollectionResult> DeleteAsync(
        string ownerId,
        int recordId,
        CancellationToken cancellationToken = default)
    {
        var record = await db.CollectionRecords
            .Include(r => r.Shelves)
            .FirstOrDefaultAsync(
                r => r.Id == recordId && r.OwnerId == ownerId,
                cancellationToken);
        if (record is null)
            return CollectionResult.NotFound("Record niet gevonden.");

        // Expliciet leegmaken zodat het record zowel in SQL Server als EF InMemory van elke plank verdwijnt
        record.Shelves.Clear();
        db.CollectionRecords.Remove(record);
        await db.SaveChangesAsync(cancellationToken);

        return CollectionResult.Success();
    }

    public async Task<CollectionResult<IReadOnlyList<ShelfSummaryDto>>> GetShelvesForRecordAsync(
        string ownerId,
        int recordId,
        CancellationToken cancellationToken = default)
    {
        var ownsRecord = await db.CollectionRecords
            .AnyAsync(r => r.Id == recordId && r.OwnerId == ownerId, cancellationToken);
        if (!ownsRecord)
            return CollectionResult<IReadOnlyList<ShelfSummaryDto>>.NotFound("Record niet gevonden.");

        var shelves = await db.Shelves
            .AsNoTracking()
            .Include(shelf => shelf.Records)
            .Where(shelf => shelf.OwnerId == ownerId && shelf.Records.Any(record => record.Id == recordId))
            .OrderBy(shelf => shelf.Id)
            .ToListAsync(cancellationToken);

        return CollectionResult<IReadOnlyList<ShelfSummaryDto>>.Success(
            shelves.Select(shelf => shelf.ToSummaryDto()).ToList());
    }
}
