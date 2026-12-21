using GameShelf.Server.Features.Auth;
using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using GameShelf.Server.Features.Sessions;

namespace GameShelf.Server.Features.Sessions;

[ApiController]
[Route("api/sessions")]
[Authorize]
public sealed class SessionsController(
    ISessionsService sessionsService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(
        CancellationToken cancellationToken)
    {
        var result = await sessionsService.GetAllAsync(cancellationToken);
        return result.ToActionResult();
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await sessionsService.GetByIdAsync(
            id, cancellationToken);

        return result.ToActionResult();
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        CreateSessionDto dto,
        CancellationToken cancellationToken)
    {
        var userId = User.GetMemberId();

        if (userId is null)
            return ServiceResult.Unauthorized().ToActionResult();

        var result = await sessionsService.CreateAsync(
            userId, dto, cancellationToken);

        return result.ToActionResult();
    }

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
            id, userId, dto, cancellationToken);

        return result.ToActionResult();
    }

    [HttpPut("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(
        int id,
        CancellationToken cancellationToken)
    {
        var userId = User.GetMemberId();

        if (userId is null)
            return ServiceResult.Unauthorized().ToActionResult();

        var isCommittee = User.IsInRole(AuthRoles.Committee);

        var result = await sessionsService.CancelAsync(
            id, userId, isCommittee, cancellationToken);

        return result.ToActionResult();
    }

    // GET: api/sessions/1/signups
    [HttpGet("{id:int}/signups")]
    public async Task<IActionResult> GetSignups(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await sessionsService.GetSignupsAsync(
            id, cancellationToken);

        return result.ToActionResult();
    }

    // POST: api/sessions/1/signup
    [HttpPost("{id:int}/signup")]
    public async Task<IActionResult> Signup(
        int id,
        CancellationToken cancellationToken)
    {
        var userId = User.GetMemberId();

        if (userId is null)
            return ServiceResult.Unauthorized().ToActionResult();

        var result = await sessionsService.SignupAsync(
            id, userId, cancellationToken);

        return result.ToActionResult();
    }

    // DELETE: api/sessions/1/signup
    [HttpDelete("{id:int}/signup")]
    public async Task<IActionResult> Unsignup(
        int id,
        CancellationToken cancellationToken)
    {
        var userId = User.GetMemberId();

        if (userId is null)
            return ServiceResult.Unauthorized().ToActionResult();

        var result = await sessionsService.UnsignupAsync(
            id, userId, cancellationToken);

        return result.ToActionResult();
    }

    // PUT: api/sessions/1/host
    [HttpPut("{id:int}/host")]
    public async Task<IActionResult> TransferHost(
        int id,
        TransferHostDto dto,
        CancellationToken cancellationToken)
    {
        var userId = User.GetMemberId();

        if (userId is null)
            return ServiceResult.Unauthorized().ToActionResult();

        var result = await sessionsService.TransferHostAsync(
            id, userId, dto.MemberId, cancellationToken);

        return result.ToActionResult();
    }

    // PUT: api/sessions/1/signup/game
    [HttpPut("{id:int}/signup/game")]
    public async Task<IActionResult> SetBroughtGame(
        int id,
        SignupGameDto dto,
        CancellationToken cancellationToken)
    {
        var userId = User.GetMemberId();

        if (userId is null)
            return ServiceResult.Unauthorized().ToActionResult();

        var result = await sessionsService.SetBroughtGameAsync(
            id, userId, dto.GameId, cancellationToken);

        return result.ToActionResult();
    }
}