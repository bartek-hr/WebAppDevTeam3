using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Features.Catalogue;

// Every member reads the same catalogue and may add a missing game
[ApiController]
[Authorize]
[Route("api/games")]
public sealed class CatalogueController(ICatalogueService catalogueService) : ControllerBase
{
    // GET /api/games?q=catan&category=Strategie&players=4 (the same names as the filters in the frontend)
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? q,
        [FromQuery] string? category,
        [FromQuery] int? players,
        CancellationToken cancellationToken) =>
        Ok(await catalogueService.GetAllAsync(q, category, players, cancellationToken));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken) =>
        (await catalogueService.GetByIdAsync(id, cancellationToken)).ToActionResult();

    [HttpPost]
    public async Task<IActionResult> Create(CreateGameRequest request, CancellationToken cancellationToken) =>
        (await catalogueService.CreateAsync(request, cancellationToken)).ToActionResult();
}
