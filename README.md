# WebAppDevTeam3 — GameShelf

Applicatie voor bordspelclub GameShelf: catalogus, collecties en planken, uitlenen, spelavonden en
verlanglijsten/ruilen. De volledige casus staat in [docs/CASUS.md](docs/CASUS.md) en de taakverdeling
in [docs/TAAKVERDELING.md](docs/TAAKVERDELING.md).

## Structuur

```
GameShelf.sln
├── src/
│   ├── gameshelf.client/        React + TypeScript (Vite) frontend (features per domein)
│   └── GameShelf.Server/        ASP.NET Core Web API (.NET 10) — Shared/, Data/, Models/, Repositories/, Features/
├── tests/
│   └── GameShelf.Server.Tests/  xUnit-tests voor de backend (Infrastructure/ en Features/)
└── docs/                        casus en taakverdeling
```

Zie [src/GameShelf.Server/Features/README.md](src/GameShelf.Server/Features/README.md) voor de backend map- en bestandsnaamgeving per feature.

## Benodigdheden

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) 22 of nieuwer (getest met 24)
- [SQL Server LocalDB](https://learn.microsoft.com/sql/database-engine/configure-windows/sql-server-express-localdb)
  (Windows): download SQL Server Express en kies in de installer voor LocalDB. Controleer met
  `sqllocaldb info`; daar hoort `MSSQLLocalDB` tussen te staan.

Installeer daarna eenmalig de EF Core-tools (voor de database) en vertrouw het HTTPS-certificaat voor
lokaal gebruik:

```bash
dotnet tool update --global dotnet-ef --version "10.*"
dotnet dev-certs https --trust
```

Alleen de frontend draaien? Dan heb je genoeg aan Node.js.

## Starten

**Alleen de frontend (met nepdata, geen backend nodig):**

```bash
cd src/gameshelf.client
npm install
npm run dev
```

Open daarna http://localhost:5173. Met `VITE_USE_MOCKS=true` in `.env.development` komt alle data uit
`src/features/*/mocks.ts`.

**Frontend en backend samen** (vanuit de hoofdmap van het project). Haal de eerste keer de packages op
en maak de database aan:

```bash
dotnet restore GameShelf.sln
dotnet ef database update --project src/GameShelf.Server
```

Start daarna alles met:

```bash
dotnet run --project src/GameShelf.Server --launch-profile https
```

Open daarna https://localhost:7264. De backend start de Vite dev-server vanzelf (SpaProxy) en stuurt
je door naar http://localhost:5173. Calls naar `/api/...` worden doorgestuurd naar de backend. De
API-documentatie staat op https://localhost:7264/scalar. Stoppen doe je met `Ctrl+C`.

**Database:** de backend gebruikt SQL Server LocalDB (database `GameShelf`, zie
`appsettings.Development.json`). Zijn er nieuwe migraties, draai dan `dotnet ef database update` van
hierboven opnieuw. Na een wijziging in `Models/` maak je een nieuwe migratie:

```bash
dotnet ef migrations add <Naam> --project src/GameShelf.Server -o Data/Migrations
```

**Demodata:** in Development vult de backend de database bij het opstarten met demodata
(`Data/DevSeeder.cs`): leden, catalogus, collecties, planken, uitleendozen, een volle spelavond en
verlanglijsten met biedingen. Dat gebeurt eenmalig: bestaan de demoleden al, dan verandert er niets.
Wil je verse data met nieuwe datums, verwijder dan de database met
`dotnet ef database drop --project src/GameShelf.Server` en maak hem opnieuw aan. Alle
demoleden (bijv. `sanne`, bestuur, en `daan`) gebruiken het wachtwoord uit `DevSeeder.DemoPassword`.

## Handige commando's

**Backend** (vanuit de hoofdmap van het project):

| Commando                        | Wat het doet                               |
| ------------------------------- | ------------------------------------------ |
| `dotnet restore GameShelf.sln`  | NuGet-packages ophalen                     |
| `dotnet build GameShelf.sln`    | backend en tests bouwen                    |
| `dotnet test GameShelf.sln`     | backend-tests (xUnit)                      |

**Frontend** (in `src/gameshelf.client`):

| Commando         | Wat het doet                               |
| ---------------- | ------------------------------------------ |
| `npm run dev`    | dev-server op http://localhost:5173        |
| `npm run build`  | typecheck + productiebuild                 |
| `npm run lint`   | linter (oxlint)                            |
| `npm test`       | tests (Vitest + Testing Library)           |
| `npm run format` | code formatteren (Prettier)                |

## Packages

**Frontend:** react-router-dom (routing), @tanstack/react-query + axios (API-calls en caching),
react-hook-form + zod + @hookform/resolvers (formulieren en validatie), date-fns (datums),
msw (nep-API), vitest + @testing-library (tests), prettier + oxlint (codestijl).
Geen CSS-framework: de opmaak is eigen CSS, zie [docs/STYLING.md](docs/STYLING.md).

**Backend:** Entity Framework Core (SqlServer, Design, Tools), ASP.NET Core Identity, JWT Bearer
authenticatie, SpaProxy (start de frontend mee) en Scalar (API-documentatie). De tests gebruiken
Mvc.Testing en EF Core InMemory.

> `nuget.config` in de root gebruikt alleen nuget.org, zodat persoonlijke of bedrijfsfeeds
> de restore niet breken.
