using GameShelf.Server.Features.Shelves;
using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Features.Members;

[ApiController]
[Authorize]
[Route("api/members")]
public sealed class MembersController(
    IMembersService membersService,
    IShelvesService shelvesService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is null) return ServiceResult.Unauthorized().ToActionResult();

        var result = await membersService.GetAllAsync(cancellationToken);
        return result.ToActionResult();
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(string id, CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is null) return ServiceResult.Unauthorized().ToActionResult();

        var result = await membersService.GetByIdAsync(id, cancellationToken);
        return result.ToActionResult();
    }

    [HttpGet("{id}/shelves")]
    public async Task<IActionResult> GetShelves(string id, CancellationToken cancellationToken)
    {
        var callerId = User.GetMemberId();
        if (callerId is null) return ServiceResult.Unauthorized().ToActionResult();

        var result = await shelvesService.GetMemberShelvesAsync(id, callerId, cancellationToken);
        return result.ToActionResult();
    }
}
