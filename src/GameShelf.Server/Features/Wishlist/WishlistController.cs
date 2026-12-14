using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Features.Wishlist;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class WishlistController : ControllerBase
{
    private readonly IWishlistService _wishlistService;

    public WishlistController(IWishlistService wishlistService)
    {
        _wishlistService = wishlistService;
    }

    private string? GetUserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier);
    }

    // GET: api/wishlist/mine
    [HttpGet("mine")]
    public async Task<IActionResult> GetMyWishlist()
    {
        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        return Ok(
            await _wishlistService.GetMyWishlistAsync(userId));
    }

    // GET: api/wishlist?gameId=1&memberId=123
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? gameId,
        [FromQuery] string? memberId)
    {
        var result = await _wishlistService.GetAllAsync(
            gameId,
            memberId);

        return Ok(result);
    }

    // GET: api/wishlist/1
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _wishlistService.GetByIdAsync(id);

        if (result == null)
            return NotFound();

        return Ok(result);
    }

    // POST: api/wishlist
    [HttpPost]
    public async Task<IActionResult> Create(
        CreateWishlistItemDto dto)
    {
        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        try
        {
            var result = await _wishlistService.CreateAsync(
                userId, dto);

            return CreatedAtAction(
                nameof(GetById),
                new { id = result.Id },
                result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    // PUT: api/wishlist/1
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id,
        UpdateWishlistItemDto dto)
    {
        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        try
        {
            var result = await _wishlistService.UpdateAsync(
                id, userId, dto);

            if (result == null)
                return NotFound();

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    // DELETE: api/wishlist/1
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var deleted = await _wishlistService.DeleteAsync(
            id, userId);

        if (!deleted)
            return NotFound();

        return NoContent();
    }
    // GET: api/wishlist/1/can-receive-offers
    [HttpGet("{id:int}/can-receive-offers")]
    public async Task<IActionResult> CanReceiveOffers(int id)
    {
        var result = await _wishlistService.CanReceiveOffersAsync(id);

        if (!result)
            return BadRequest("This wishlist item cannot receive offers.");

        return Ok(new { canReceiveOffers = true });
    }
}