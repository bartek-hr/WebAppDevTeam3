using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Features.Collection;

[ApiController]
[Authorize]
[Route("api/collection")]
public sealed class CollectionController(ICollectionService collectionService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CollectionRecordDto>>> GetMyCollection(
        CancellationToken cancellationToken)
    {
        if (GetCurrentUserId() is not { } ownerId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var records = await collectionService.GetMyCollectionAsync(ownerId, cancellationToken);
        return Ok(records);
    }

    [HttpPost]
    public async Task<ActionResult<CollectionRecordDto>> Add(
        AddCollectionRequest request,
        CancellationToken cancellationToken)
    {
        if (GetCurrentUserId() is not { } ownerId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await collectionService.AddAsync(ownerId, request, cancellationToken);
        if (!result.IsSuccess)
            return FromError(result.Error!);

        return Created($"/api/collection/{result.Value!.Id}", result.Value);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<CollectionRecordDto>> Update(
        int id,
        UpdateCollectionRecordRequest request,
        CancellationToken cancellationToken)
    {
        if (GetCurrentUserId() is not { } ownerId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await collectionService.UpdateAsync(ownerId, id, request, cancellationToken);
        if (!result.IsSuccess)
            return FromError(result.Error!);

        return Ok(result.Value);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        if (GetCurrentUserId() is not { } ownerId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await collectionService.DeleteAsync(ownerId, id, cancellationToken);
        if (!result.IsSuccess)
            return FromError(result.Error!);

        return NoContent();
    }

    [HttpGet("{id:int}/shelves")]
    public async Task<ActionResult<IReadOnlyList<ShelfSummaryDto>>> GetShelvesForRecord(
        int id,
        CancellationToken cancellationToken)
    {
        if (GetCurrentUserId() is not { } ownerId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await collectionService.GetShelvesForRecordAsync(ownerId, id, cancellationToken);
        if (!result.IsSuccess)
            return FromError(result.Error!);

        return Ok(result.Value);
    }

    private string? GetCurrentUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return string.IsNullOrWhiteSpace(userId) ? null : userId;
    }

    private ObjectResult FromError(CollectionError error) =>
        StatusCode(error.StatusCode, error.ToApiError());
}
