# Backend structure (`GameShelf.Server`)

The backend has the same layout per domain as the frontend (`src/gameshelf.client/src/features/`).
Each folder matches exactly one API domain and C# namespace, so every team member can work in one folder.

```text
src/GameShelf.Server/
├── Program.cs                         Startup configuration + registration of repositories and services
├── Shared/                            Shared API building blocks (GameShelf.Server.Shared)
│   ├── ApiError.cs                    Standard error format { "message": "..." }
│   ├── ServiceResult.cs               Shared result (Ok/Created/NoContent/BadRequest/NotFound/Conflict)
│   └── CurrentUserExtensions.cs       User.GetMemberId()
├── Data/                              GameShelfDbContext + EF Core migrations
├── Models/                            EF Core entities (shared)
├── Repositories/                      All database queries: 1 repository per model, plus SeedRepository for startup
└── Features/                          1 folder per API domain (GameShelf.Server.Features.<Domain>)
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

## Layers

```text
Controller -> Service -> Repository -> GameShelfDbContext
```

- **Controller:** HTTP, such as the route, the logged-in member and the status code.
- **Service:** the rules from the case and the error messages. Never uses `GameShelfDbContext`, only repositories (and, for Auth, the `UserManager` from Identity).
- **Repository:** queries and saving, without rules from the case.

Outside `Data/` and `Repositories/`, `GameShelfDbContext` only appears where it is registered (`Program.cs` and `AuthSetup.cs`).

## Status codes

Use these codes, always with an `ApiError` as the body:

| Code  | When                                                                                                                                                                                      |
| ----- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `400` | The input is invalid (validation), regardless of what is in the database                                                                                                                  |
| `401` | Not logged in                                                                                                                                                                             |
| `403` | Logged in, but this is not your box, offer, item, etc.                                                                                                                                    |
| `404` | Does not exist (or is no longer on the list)                                                                                                                                              |
| `409` | The input is fine, but the current state does not allow it: already decided, already fulfilled, expired, on loan or already existing. A concurrent change (`RowVersion`) is also a `409`. |

## Naming and recipe for a new feature

Start with the repository. Then, in `Features/<Domain>/`, always use the **folder name as a prefix** for every file:

1. **`Repositories/<Model>Repository.cs`** — `public interface I<Model>Repository` at the top and, directly below it, `public sealed class <Model>Repository(GameShelfDbContext db) : I<Model>Repository`. If the model already has a repository, add your method there.
   - `Get...` returns data that is only for reading (`AsNoTracking`).
   - `Find...` returns an entity that you can change; save it afterwards with `SaveChangesAsync`.
   - `AddAsync` and `DeleteAsync` already save the change themselves.
   - Return entities, not `IQueryable` and not DTOs.
2. **`<Domain>Dtos.cs`** — Request and response DTOs (+ mapping extensions). Never return raw EF entities.
3. **`<Domain>Service.cs`** — `public interface I<Domain>Service` at the top and, directly below it, `public sealed class <Domain>Service(I<Model>Repository <model>Repository) : I<Domain>Service`. If you need more models, inject more repositories. Use `ServiceResult` / `ServiceResult<T>` for errors (`400`/`403`/`404`/`409`, see *Status codes*).
4. **`<Domain>Controller.cs`** — Thin `[ApiController]` with `[Authorize]`: get the logged-in member with `User.GetMemberId()`, call the service and return `result.ToActionResult()`.
5. **Optional `<Domain>Setup.cs`** — Only when the feature needs its own startup configuration (such as JWT/Identity in `AuthSetup.cs`), so that `Program.cs` stays short.
6. **Register in `Program.cs`** the repository and the service, one line each: `builder.Services.AddScoped<I<Model>Repository, <Model>Repository>();` and `builder.Services.AddScoped<I<Domain>Service, <Domain>Service>();`
7. **Tests** in `tests/GameShelf.Server.Tests/Features/<Domain>Tests.cs` (`dotnet test GameShelf.sln`).

Write comments in English. Texts that the user sees, such as error messages, stay in Dutch.
