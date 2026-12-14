using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameShelf.Server.Features.Catalogue;

// Elk lid leest dezelfde catalogus en mag een ontbrekende game toevoegen
[ApiController]
[Authorize]
[Route("api/games")]
public sealed class CatalogueController(ICatalogueService catalogueService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Ok(await catalogueService.GetAllAsync(cancellationToken));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken) =>
        (await catalogueService.GetByIdAsync(id, cancellationToken)).ToActionResult();

    [HttpPost]
    public async Task<IActionResult> Create(CreateGameRequest request, CancellationToken cancellationToken) =>
        (await catalogueService.CreateAsync(request, cancellationToken)).ToActionResult();
}
