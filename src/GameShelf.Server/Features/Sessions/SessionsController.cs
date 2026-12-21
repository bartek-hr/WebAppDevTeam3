using GameShelf.Server.Features.Auth;
using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Features.Sessions;

[ApiController]
[Route("api/sessions")]
[Authorize]
public sealed class SessionsController(
    ISessionsService sessionsService) : ControllerBase
{
    // GET: api/sessions
    [HttpGet]
    public async Task<IActionResult> GetAll(
        CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is null)
            return ServiceResult.Unauthorized().ToActionResult();

        var result = await sessionsService.GetAllAsync(cancellationToken);

        return result.ToActionResult();
    }

    // GET: api/sessions/1
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is null)
            return ServiceResult.Unauthorized().ToActionResult();

        var result = await sessionsService.GetByIdAsync(
            id,
            cancellationToken);

        return result.ToActionResult();
    }

    // POST: api/sessions
    [HttpPost]
    public async Task<IActionResult> Create(
        CreateSessionDto dto,
        CancellationToken cancellationToken)
    {
        var userId = User.GetMemberId();

        if (userId is null)
            return ServiceResult.Unauthorized().ToActionResult();

        var result = await sessionsService.CreateAsync(
            userId,
            dto,
            cancellationToken);

        return result.ToActionResult();
    }

    // PUT: api/sessions/1
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id,
        UpdateSessionDto dto,
        CancellationToken cancellationToken)
    {
        var userId = User.GetMemberId();

        if (userId is null)
            return ServiceResult.Unauthorized().ToActionResult();

        var result = await sessionsService.UpdateAsync(
            id,
            userId,
            dto,
            cancellationToken);

        return result.ToActionResult();
    }

    // POST: api/sessions/1/cancel
    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(
        int id,
        CancellationToken cancellationToken)
    {
        var userId = User.GetMemberId();

        if (userId is null)
            return ServiceResult.Unauthorized().ToActionResult();

        var isCommittee = User.IsInRole(AuthRoles.Committee);

        var result = await sessionsService.CancelAsync(
            id,
            userId,
            isCommittee,
            cancellationToken);

        return result.ToActionResult();
    }
}