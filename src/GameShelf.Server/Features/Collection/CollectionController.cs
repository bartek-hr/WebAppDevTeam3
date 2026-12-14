using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Features.Collection;

[ApiController]
[Authorize]
[Route("api/collection")]
public sealed class CollectionController(ICollectionService collectionService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetMyCollection(CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } ownerId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var records = await collectionService.GetMyCollectionAsync(ownerId, cancellationToken);
        return Ok(records);
    }

    [HttpPost]
    public async Task<IActionResult> Add(
        AddCollectionRequest request,
        CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } ownerId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await collectionService.AddAsync(ownerId, request, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id,
        UpdateCollectionRecordRequest request,
        CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } ownerId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await collectionService.UpdateAsync(ownerId, id, request, cancellationToken);
        return result.ToActionResult();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } ownerId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await collectionService.DeleteAsync(ownerId, id, cancellationToken);
        return result.ToActionResult();
    }

    [HttpGet("{id:int}/shelves")]
    public async Task<IActionResult> GetShelvesForRecord(int id, CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } ownerId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await collectionService.GetShelvesForRecordAsync(ownerId, id, cancellationToken);
        return result.ToActionResult();
    }
}
