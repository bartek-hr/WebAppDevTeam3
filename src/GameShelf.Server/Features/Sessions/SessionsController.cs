using GameShelf.Server.Features.Auth;
using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Features.Sessions;

[ApiController]
[Route("api/sessions")]
[Authorize]
public sealed class SessionsController(ISessionsService sessionsService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        (await sessionsService.GetAllAsync(cancellationToken)).ToActionResult();

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken) =>
        (await sessionsService.GetByIdAsync(id, cancellationToken)).ToActionResult();

    [HttpPost]
    public async Task<IActionResult> Create(CreateSessionDto dto, CancellationToken cancellationToken)
    {
        var userId = User.GetMemberId();
        if (userId is null)
            return ServiceResult.Unauthorized().ToActionResult();

        return (await sessionsService.CreateAsync(userId, dto, cancellationToken)).ToActionResult();
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateSessionDto dto, CancellationToken cancellationToken)
    {
        var userId = User.GetMemberId();
        if (userId is null)
            return ServiceResult.Unauthorized().ToActionResult();

        return (await sessionsService.UpdateAsync(id, userId, dto, cancellationToken)).ToActionResult();
    }

    [HttpPut("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken)
    {
        var userId = User.GetMemberId();
        if (userId is null)
            return ServiceResult.Unauthorized().ToActionResult();

        var isCommittee = User.IsInRole(AuthRoles.Committee);
        return (await sessionsService.CancelAsync(id, userId, isCommittee, cancellationToken)).ToActionResult();
    }

    // GET: api/sessions/1/signups
    [HttpGet("{id:int}/signups")]
    public async Task<IActionResult> GetSignups(int id, CancellationToken cancellationToken) =>
        (await sessionsService.GetSignupsAsync(id, cancellationToken)).ToActionResult();

    // POST: api/sessions/1/signup
    [HttpPost("{id:int}/signup")]
    public async Task<IActionResult> Signup(int id, CancellationToken cancellationToken)
    {
        var userId = User.GetMemberId();
        if (userId is null)
            return ServiceResult.Unauthorized().ToActionResult();

        return (await sessionsService.SignupAsync(id, userId, cancellationToken)).ToActionResult();
    }

    // DELETE: api/sessions/1/signup
    [HttpDelete("{id:int}/signup")]
    public async Task<IActionResult> Unsignup(int id, CancellationToken cancellationToken)
    {
        var userId = User.GetMemberId();
        if (userId is null)
            return ServiceResult.Unauthorized().ToActionResult();

        return (await sessionsService.UnsignupAsync(id, userId, cancellationToken)).ToActionResult();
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

        return (await sessionsService.TransferHostAsync(id, userId, dto.MemberId, cancellationToken)).ToActionResult();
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

        return (await sessionsService.SetBroughtGameAsync(id, userId, dto.GameId, cancellationToken)).ToActionResult();
    }
}
