using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Features.Shelves;

[ApiController]
[Authorize]
[Route("api/shelves")]
public sealed class ShelvesController(IShelvesService shelvesService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetShelves(
        [FromQuery] string? member,
        CancellationToken cancellationToken)
    {
        var callerId = User.GetMemberId();
        if (callerId is null) return ServiceResult.Unauthorized().ToActionResult();

        var result = string.IsNullOrWhiteSpace(member)
            ? await shelvesService.GetOwnShelvesAsync(callerId, cancellationToken)
            : await shelvesService.GetMemberShelvesAsync(member, callerId, cancellationToken);

        return result.ToActionResult();
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var callerId = User.GetMemberId();
        if (callerId is null) return ServiceResult.Unauthorized().ToActionResult();

        var result = await shelvesService.GetByIdAsync(id, callerId, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] SaveShelfRequest request,
        CancellationToken cancellationToken)
    {
        var callerId = User.GetMemberId();
        if (callerId is null) return ServiceResult.Unauthorized().ToActionResult();

        var result = await shelvesService.CreateAsync(callerId, request, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] SaveShelfRequest request,
        CancellationToken cancellationToken)
    {
        var callerId = User.GetMemberId();
        if (callerId is null) return ServiceResult.Unauthorized().ToActionResult();

        var result = await shelvesService.UpdateAsync(id, callerId, request, cancellationToken);
        return result.ToActionResult();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var callerId = User.GetMemberId();
        if (callerId is null) return ServiceResult.Unauthorized().ToActionResult();

        var result = await shelvesService.DeleteAsync(id, callerId, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("{id:int}/records")]
    public async Task<IActionResult> AddRecord(
        int id,
        [FromBody] AddShelfRecordRequest request,
        CancellationToken cancellationToken)
    {
        var callerId = User.GetMemberId();
        if (callerId is null) return ServiceResult.Unauthorized().ToActionResult();

        var result = await shelvesService.AddRecordAsync(id, request.RecordId, callerId, cancellationToken);
        return result.ToActionResult();
    }

    [HttpDelete("{id:int}/records/{recordId:int}")]
    public async Task<IActionResult> RemoveRecord(
        int id,
        int recordId,
        CancellationToken cancellationToken)
    {
        var callerId = User.GetMemberId();
        if (callerId is null) return ServiceResult.Unauthorized().ToActionResult();

        var result = await shelvesService.RemoveRecordAsync(id, recordId, callerId, cancellationToken);
        return result.ToActionResult();
    }
}
