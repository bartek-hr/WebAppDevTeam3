# Backend-structuur (`GameShelf.Server`)

De backend volgt dezelfde indeling per domein als de frontend (`src/gameshelf.client/src/features/`).
Elke map komt 1-op-1 overeen met een API-domein en C#-namespace, zodat ieder teamlid in één map kan werken.

```text
src/GameShelf.Server/
├── Program.cs                         Opstartconfiguratie + registratie van repositories en services
├── Shared/                            Gedeelde API-bouwstenen (GameShelf.Server.Shared)
│   ├── ApiError.cs                    Standaard foutvorm { "message": "..." }
│   ├── ServiceResult.cs               Gedeeld resultaat (Ok/Created/NoContent/BadRequest/NotFound/Conflict)
│   └── CurrentUserExtensions.cs       User.GetMemberId()
├── Data/                              GameShelfDbContext + EF Core migraties
├── Models/                            EF Core entiteiten (gedeeld)
├── Repositories/                      Alle databasequery's: 1 repository per model, plus SeedRepository voor het opstarten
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

## Lagen

```text
Controller -> Service -> Repository -> GameShelfDbContext
```

- **Controller:** HTTP, zoals de route, het ingelogde lid en de statuscode.
- **Service:** de regels uit de casus en de foutmeldingen. Gebruikt nooit `GameShelfDbContext`, alleen repositories (en bij Auth de `UserManager` van Identity).
- **Repository:** query's en opslaan, zonder regels uit de casus.

`GameShelfDbContext` komt buiten `Data/` en `Repositories/` alleen voor bij de registratie (`Program.cs` en `AuthSetup.cs`).

## Statuscodes

Elke feature gebruikt dezelfde codes, altijd met een `ApiError` als body:

| Code  | Wanneer                                                                                                                                                                                                    |
| ----- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `400` | De invoer is ongeldig (validatie), los van wat er in de database staat                                                                                                                                     |
| `401` | Niet ingelogd                                                                                                                                                                                              |
| `403` | Ingelogd, maar dit is niet jouw doos, bod, item enz.                                                                                                                                                       |
| `404` | Bestaat niet (of staat niet meer op de lijst)                                                                                                                                                              |
| `409` | De invoer klopt, maar de huidige toestand staat het niet toe: al beslist, al vervuld, verlopen, uitgeleend of al bestaand. Ook een gelijktijdige wijziging (`RowVersion` of unieke index) wordt een `409`. |

## Naamgeving en recept voor een nieuwe feature

Begin met de repository. Gebruik daarna in `Features/<Domein>/` altijd de **mapnaam als prefix** voor elk bestand:

1. **`Repositories/<Model>Repository.cs`** — `public interface I<Model>Repository` bovenaan en direct daaronder `public sealed class <Model>Repository(GameShelfDbContext db) : I<Model>Repository`. Bestaat er al een repository voor het model, voeg je methode dan daar toe.
   - `Get...` geeft gegevens om alleen te lezen (`AsNoTracking`).
   - `Find...` geeft een entiteit die je kunt aanpassen; sla hem daarna op met `SaveChangesAsync`.
   - `AddAsync` en `DeleteAsync` slaan zelf al op.
   - Geef entiteiten terug, geen `IQueryable` en geen DTO's.
2. **`<Domein>Dtos.cs`** — Request- en Response-DTO's (+ mapping-extensions). Geef nooit ruwe EF-entiteiten terug.
3. **`<Domein>Service.cs`** — `public interface I<Domein>Service` bovenaan en direct daaronder `public sealed class <Domein>Service(I<Model>Repository <model>Repository) : I<Domein>Service`. Heb je meer modellen nodig, vraag dan meer repositories op. Gebruik `ServiceResult` / `ServiceResult<T>` voor fouten (`400`/`403`/`404`/`409`, zie *Statuscodes*).
4. **`<Domein>Controller.cs`** — Dunne `[ApiController]` met `[Authorize]`: haal het ingelogde lid op met `User.GetMemberId()`, roep de service aan en retourneer `result.ToActionResult()`.
5. **Optioneel `<Domein>Setup.cs`** — Alleen als de feature eigen startup-configuratie nodig heeft (zoals JWT/Identity in `AuthSetup.cs`), zodat `Program.cs` kort blijft.
6. **Registreer in `Program.cs`** de repository en de service, elk met één regel: `builder.Services.AddScoped<I<Model>Repository, <Model>Repository>();` en `builder.Services.AddScoped<I<Domein>Service, <Domein>Service>();`
7. **Tests** in `tests/GameShelf.Server.Tests/Features/<Domein>Tests.cs` (`dotnet test GameShelf.sln`).
