using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Features.Trading;

[ApiController]
[Authorize]
[Route("api")]
public sealed class TradingController(ITradingService tradingService) : ControllerBase
{
    [HttpGet("offers")]
    public async Task<IActionResult> GetMyOffers(CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } memberId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var offers = await tradingService.GetMyOffersAsync(memberId, cancellationToken);
        return Ok(offers);
    }

    [HttpPost("wishlist-items/{id:int}/offers")]
    public async Task<IActionResult> Create(
        int id,
        CreateOfferRequest request,
        CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } memberId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await tradingService.CreateAsync(memberId, id, request, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("offers/{id:int}/accept")]
    public async Task<IActionResult> Accept(int id, CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } memberId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await tradingService.AcceptAsync(memberId, id, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("offers/{id:int}/reject")]
    public async Task<IActionResult> Reject(int id, CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } memberId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await tradingService.RejectAsync(memberId, id, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("offers/{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken)
    {
        if (User.GetMemberId() is not { } memberId)
            return Unauthorized(ApiError.ForStatus(StatusCodes.Status401Unauthorized));

        var result = await tradingService.CancelAsync(memberId, id, cancellationToken);
        return result.ToActionResult();
    }
}
