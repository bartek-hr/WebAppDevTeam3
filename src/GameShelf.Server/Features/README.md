# Backend-structuur (`GameShelf.Server`)

De backend volgt dezelfde indeling per domein als de frontend (`src/gameshelf.client/src/features/`).
Elke map komt 1-op-1 overeen met een API-domein en C#-namespace, zodat ieder teamlid in één map kan werken.

```text
src/GameShelf.Server/
├── Program.cs                         Opstartconfiguratie + service-registraties
├── Shared/                            Gedeelde API-bouwstenen (GameShelf.Server.Shared)
│   ├── ApiError.cs                    Standaard foutvorm { "message": "..." }
│   ├── ServiceResult.cs               Gedeeld resultaat (Ok/Created/NoContent/BadRequest/NotFound/Conflict)
│   └── CurrentUserExtensions.cs       User.GetMemberId()
├── Data/                              GameShelfDbContext + EF Core migraties
├── Models/                            EF Core entiteiten (gedeeld)
└── Features/                          1 map per API-domein (GameShelf.Server.Features.<Domein>)
    ├── Auth/                          #41  /api/auth        AuthSetup.cs, AuthDtos.cs, AuthService.cs, AuthController.cs
    ├── Catalogue/                     #43  /api/games       CatalogueDtos.cs, CatalogueService.cs, CatalogueController.cs
    ├── Collection/                    #44  /api/collection  CollectionDtos.cs, CollectionService.cs, CollectionController.cs
    ├── Shelves/                       #45  /api/shelves     ShelvesDtos.cs, ShelvesService.cs, ShelvesController.cs
    ├── Members/                       #45  /api/members     MembersService.cs, MembersController.cs
    ├── Lending/                       #46–#47
    ├── Sessions/                      #48–#49
    ├── Wishlist/                      #50  /api/wishlist    WishlistDtos.cs, WishlistService.cs, WishlistController.cs
    └── Trading/                       #51  /api/offers
```

## Naamgeving en recept voor een nieuwe feature

Gebruik altijd de **mapnaam als prefix** voor elk bestand in die map:

1. **`<Domein>Dtos.cs`** — Request- en Response-DTO's (+ mapping-extensions). Geef nooit ruwe EF-entiteiten terug.
2. **`<Domein>Service.cs`** — `public interface I<Domein>Service` bovenaan en direct daaronder `public sealed class <Domein>Service(GameShelfDbContext db) : I<Domein>Service`. Gebruik `ServiceResult` / `ServiceResult<T>` voor fouten (`400`/`404`/`409`).
3. **`<Domein>Controller.cs`** — Dunne `[ApiController]` met `[Authorize]`: haal het ingelogde lid op met `User.GetMemberId()`, roep de service aan en retourneer `result.ToActionResult()`.
4. **Optioneel `<Domein>Setup.cs`** — Alleen als de feature eigen startup-configuratie nodig heeft (zoals JWT/Identity in `AuthSetup.cs`), zodat `Program.cs` kort blijft.
5. **Registreer in `Program.cs`** met één regel: `builder.Services.AddScoped<I<Domein>Service, <Domein>Service>();`
6. **Tests** in `tests/GameShelf.Server.Tests/Features/<Domein>Tests.cs` (`dotnet test GameShelf.sln`).
