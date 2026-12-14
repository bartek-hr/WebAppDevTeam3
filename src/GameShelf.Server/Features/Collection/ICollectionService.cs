namespace GameShelf.Server.Features.Collection;

public interface ICollectionService
{
    Task<IReadOnlyList<CollectionRecordDto>> GetMyCollectionAsync(
        string ownerId,
        CancellationToken cancellationToken = default);

    Task<CollectionResult<CollectionRecordDto>> AddAsync(
        string ownerId,
        AddCollectionRequest request,
        CancellationToken cancellationToken = default);

    Task<CollectionResult<CollectionRecordDto>> UpdateAsync(
        string ownerId,
        int recordId,
        UpdateCollectionRecordRequest request,
        CancellationToken cancellationToken = default);

    Task<CollectionResult> DeleteAsync(
        string ownerId,
        int recordId,
        CancellationToken cancellationToken = default);

    Task<CollectionResult<IReadOnlyList<ShelfSummaryDto>>> GetShelvesForRecordAsync(
        string ownerId,
        int recordId,
        CancellationToken cancellationToken = default);
}
