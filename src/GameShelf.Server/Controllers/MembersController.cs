using System.Security.Claims;
using GameShelf.Server.Dtos;
using GameShelf.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Controllers;

[ApiController]
[Authorize]
[Route("api/members")]
public class MembersController(
    IMemberProfileService memberProfileService,
    IShelfService shelfService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<MemberDto>>> GetAll(CancellationToken cancellationToken)
    {
        if (GetCallerId() is null) return Unauthorized(ApiError.ForStatus(401));

        return Ok(await memberProfileService.GetAllAsync(cancellationToken));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<MemberDto>> GetById(string id, CancellationToken cancellationToken)
    {
        if (GetCallerId() is null) return Unauthorized(ApiError.ForStatus(401));

        var member = await memberProfileService.GetByIdAsync(id, cancellationToken);
        return member is null
            ? NotFound(new ApiError("Lid niet gevonden."))
            : Ok(member);
    }

    [HttpGet("{id}/shelves")]
    public async Task<ActionResult<List<ShelfDto>>> GetShelves(string id, CancellationToken cancellationToken)
    {
        var callerId = GetCallerId();
        if (callerId is null) return Unauthorized(ApiError.ForStatus(401));

        var result = await shelfService.GetMemberShelvesAsync(id, callerId, cancellationToken);
        return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new ApiError(result.ErrorMessage ?? "Lid niet gevonden."));
    }

    private string? GetCallerId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
}
