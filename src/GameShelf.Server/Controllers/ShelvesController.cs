using System.Security.Claims;
using GameShelf.Server.Dtos;
using GameShelf.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Controllers;

[ApiController]
[Authorize]
[Route("api/shelves")]
public class ShelvesController(IShelfService shelfService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ShelfDto>>> GetShelves(
        [FromQuery] string? member,
        CancellationToken cancellationToken)
    {
        var callerId = GetCallerId();
        if (callerId is null) return Unauthorized(ApiError.ForStatus(401));

        if (string.IsNullOrWhiteSpace(member))
            return Ok(await shelfService.GetOwnShelvesAsync(callerId, cancellationToken));

        var result = await shelfService.GetMemberShelvesAsync(member, callerId, cancellationToken);
        return result.IsSuccess
            ? Ok(result.Value)
            : ToErrorResult(result.ErrorKind, result.ErrorMessage);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ShelfDetailDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var callerId = GetCallerId();
        if (callerId is null) return Unauthorized(ApiError.ForStatus(401));

        var shelf = await shelfService.GetByIdAsync(id, callerId, cancellationToken);
        return shelf is null
            ? NotFound(new ApiError("Plank niet gevonden."))
            : Ok(shelf);
    }

    [HttpPost]
    public async Task<ActionResult<ShelfDto>> Create(
        [FromBody] SaveShelfRequest request,
        CancellationToken cancellationToken)
    {
        var callerId = GetCallerId();
        if (callerId is null) return Unauthorized(ApiError.ForStatus(401));

        var created = await shelfService.CreateAsync(callerId, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ShelfDto>> Update(
        int id,
        [FromBody] SaveShelfRequest request,
        CancellationToken cancellationToken)
    {
        var callerId = GetCallerId();
        if (callerId is null) return Unauthorized(ApiError.ForStatus(401));

        var updated = await shelfService.UpdateAsync(id, callerId, request, cancellationToken);
        return updated is null
            ? NotFound(new ApiError("Plank niet gevonden."))
            : Ok(updated);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var callerId = GetCallerId();
        if (callerId is null) return Unauthorized(ApiError.ForStatus(401));

        var deleted = await shelfService.DeleteAsync(id, callerId, cancellationToken);
        return deleted
            ? NoContent()
            : NotFound(new ApiError("Plank niet gevonden."));
    }

    [HttpPost("{id:int}/records")]
    public async Task<ActionResult<ShelfDto>> AddRecord(
        int id,
        [FromBody] AddShelfRecordRequest request,
        CancellationToken cancellationToken)
    {
        var callerId = GetCallerId();
        if (callerId is null) return Unauthorized(ApiError.ForStatus(401));

        var result = await shelfService.AddRecordAsync(id, request.RecordId, callerId, cancellationToken);
        return result.IsSuccess
            ? Ok(result.Value)
            : ToErrorResult(result.ErrorKind, result.ErrorMessage);
    }

    [HttpDelete("{id:int}/records/{recordId:int}")]
    public async Task<IActionResult> RemoveRecord(
        int id,
        int recordId,
        CancellationToken cancellationToken)
    {
        var callerId = GetCallerId();
        if (callerId is null) return Unauthorized(ApiError.ForStatus(401));

        var result = await shelfService.RemoveRecordAsync(id, recordId, callerId, cancellationToken);
        return result.IsSuccess
            ? NoContent()
            : ToErrorResult(result.ErrorKind, result.ErrorMessage);
    }

    private string? GetCallerId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");

    private ActionResult ToErrorResult(ShelfErrorKind? kind, string? message)
    {
        var error = new ApiError(message ?? ApiError.ForStatus(400).Message);
        return kind switch
        {
            ShelfErrorKind.NotFound => NotFound(error),
            ShelfErrorKind.BadRequest => BadRequest(error),
            ShelfErrorKind.Conflict => Conflict(error),
            _ => StatusCode(StatusCodes.Status500InternalServerError, ApiError.ForStatus(500)),
        };
    }
}
