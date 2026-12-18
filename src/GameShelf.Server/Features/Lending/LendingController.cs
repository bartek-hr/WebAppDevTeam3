using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Features.Lending;

[ApiController]
[Authorize]
[Route("api")]
public sealed class LendingController(ILendingService lendingService) : ControllerBase
{
    [HttpGet("boxes")]
    public async Task<IActionResult> GetBoxes(CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is null)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        return Ok(await lendingService.GetBoxesAsync(cancellationToken));
    }

    [HttpPost("boxes")]
    public async Task<IActionResult> CreateBox(CreateBoxRequest request, CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } memberId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await lendingService.CreateBoxAsync(memberId, request, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPut("boxes/{id:int}")]
    public async Task<IActionResult> UpdateBox(int id, UpdateBoxRequest request, CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } memberId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await lendingService.UpdateBoxAsync(memberId, id, request, cancellationToken);
        return result.ToActionResult();
    }

    [HttpDelete("boxes/{id:int}")]
    public async Task<IActionResult> DeleteBox(int id, CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } memberId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await lendingService.DeleteBoxAsync(memberId, id, cancellationToken);
        return result.ToActionResult();
    }

    [HttpGet("requests")]
    public async Task<IActionResult> GetRequests(CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } memberId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        return Ok(await lendingService.GetRequestsAsync(memberId, cancellationToken));
    }

    [HttpPost("boxes/{id:int}/requests")]
    public async Task<IActionResult> CreateRequest(int id, CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } memberId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await lendingService.CreateRequestAsync(memberId, id, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("requests/{id:int}/approve")]
    public async Task<IActionResult> ApproveRequest(int id, CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } memberId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await lendingService.ApproveRequestAsync(memberId, id, cancellationToken);
        return result.ToActionResult();
    }

    // Also revokes an approved request whose box was not handed over yet
    [HttpPost("requests/{id:int}/reject")]
    public async Task<IActionResult> RejectRequest(int id, CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } memberId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await lendingService.RejectRequestAsync(memberId, id, cancellationToken);
        return result.ToActionResult();
    }
}
