using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Features.Wishlist;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class WishlistController(IWishlistService wishlistService) : ControllerBase
{
    // GET: api/wishlist/mine
    [HttpGet("mine")]
    public async Task<IActionResult> GetMyWishlist()
    {
        var userId = User.GetMemberId();
        if (userId is null)
            return Unauthorized();

        return Ok(await wishlistService.GetMyWishlistAsync(userId));
    }

    // GET: api/wishlist?gameId=1&memberId=123
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int? gameId, [FromQuery] string? memberId) =>
        Ok(await wishlistService.GetAllAsync(gameId, memberId));

    // GET: api/wishlist/1
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await wishlistService.GetByIdAsync(id);
        return result is null ? NotFound() : Ok(result);
    }

    // POST: api/wishlist
    [HttpPost]
    public async Task<IActionResult> Create(CreateWishlistItemDto dto)
    {
        var userId = User.GetMemberId();
        if (userId is null)
            return Unauthorized();

        try
        {
            var result = await wishlistService.CreateAsync(userId, dto);
            return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ApiError(ex.Message));
        }
    }

    // PUT: api/wishlist/1
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateWishlistItemDto dto)
    {
        var userId = User.GetMemberId();
        if (userId is null)
            return Unauthorized();

        try
        {
            var result = await wishlistService.UpdateAsync(id, userId, dto);
            return result is null ? NotFound() : Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ApiError(ex.Message));
        }
        // Fulfilled, or the game cannot change because offers exist: a state conflict
        catch (InvalidOperationException ex)
        {
            return Conflict(new ApiError(ex.Message));
        }
    }

    // DELETE: api/wishlist/1
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = User.GetMemberId();
        if (userId is null)
            return Unauthorized();

        try
        {
            var deleted = await wishlistService.DeleteAsync(id, userId);
            return deleted ? NoContent() : NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new ApiError(ex.Message));
        }
    }

    // GET: api/wishlist/1/can-receive-offers
    [HttpGet("{id:int}/can-receive-offers")]
    public async Task<IActionResult> CanReceiveOffers(int id)
    {
        var result = await wishlistService.CanReceiveOffersAsync(id);
        if (!result)
            return BadRequest(new ApiError("This wishlist item cannot receive offers."));

        return Ok(new { canReceiveOffers = true });
    }
}
