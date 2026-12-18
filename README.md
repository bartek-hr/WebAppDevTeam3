# WebAppDevTeam3 — GameShelf

Application for the board game club GameShelf: catalogue, collections and shelves, lending, game
nights, and wishlists/trading. The full case is in [docs/CASUS.md](docs/CASUS.md) and the division of
work in [docs/TAAKVERDELING.md](docs/TAAKVERDELING.md) (both in Dutch).

## Structure

```
GameShelf.sln
├── src/
│   ├── gameshelf.client/        React + TypeScript (Vite) frontend (features per domain)
│   └── GameShelf.Server/        ASP.NET Core Web API (.NET 10) — Shared/, Data/, Models/, Repositories/, Features/
├── tests/
│   └── GameShelf.Server.Tests/  xUnit tests for the backend (Infrastructure/ and Features/)
└── docs/                        case and division of work
```

See [src/GameShelf.Server/Features/README.md](src/GameShelf.Server/Features/README.md) for the backend folder and file naming per feature.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) 22 or newer (tested with 24)
- [SQL Server LocalDB](https://learn.microsoft.com/sql/database-engine/configure-windows/sql-server-express-localdb)
  (Windows): download SQL Server Express and choose LocalDB in the installer. Check it with
  `sqllocaldb info`; the list should contain `MSSQLLocalDB`.

Then install the EF Core tools (for the database) and trust the HTTPS certificate for local use. You
only need to do this once:

```bash
dotnet tool update --global dotnet-ef --version "10.*"
dotnet dev-certs https --trust
```

Only running the frontend? Then Node.js is all you need.

## Getting started

**Frontend only (with mock data, no backend needed):**

```bash
cd src/gameshelf.client
npm install
npm run dev
```

Then open http://localhost:5173. With `VITE_USE_MOCKS=true` in `.env.development`, all data comes from
`src/features/*/mocks.ts`.

**Frontend and backend together** (from the root folder of the project). The first time, restore the
packages and create the database:

```bash
dotnet restore GameShelf.sln
dotnet ef database update --project src/GameShelf.Server
```

Then start everything with:

```bash
dotnet run --project src/GameShelf.Server --launch-profile https
```

To turn the mock data off without touching `.env.development`, create
`src/gameshelf.client/.env.development.local` with `VITE_USE_MOCKS=false` (it is not committed).

Then open https://localhost:7264. The backend starts the Vite dev server automatically (SpaProxy) and
redirects you to http://localhost:5173. Calls to `/api/...` are forwarded to the backend. The API
documentation is at https://localhost:7264/scalar. Stop everything with `Ctrl+C`.

**Database:** the backend uses SQL Server LocalDB (database `GameShelf`, see
`appsettings.Development.json`). When there are new migrations, run the `dotnet ef database update`
command above again. After a change in `Models/`, create a new migration:

```bash
dotnet ef migrations add <Name> --project src/GameShelf.Server -o Data/Migrations
```

**Demo data:** in Development, the backend fills the database with demo data at startup
(`Data/DevSeeder.cs`): members, catalogue, collections, shelves, lending boxes, a full game night and
wishlists with offers. This happens only once: if the demo members already exist, nothing changes.
If you want fresh data with new dates, drop the database with
`dotnet ef database drop --project src/GameShelf.Server` and create it again. All demo members (for
example `sanne`, a committee member, and `daan`) use the password from `DevSeeder.DemoPassword`.

## Useful commands

**Backend** (from the root folder of the project):

| Command                         | What it does                               |
| ------------------------------- | ------------------------------------------ |
| `dotnet restore GameShelf.sln`  | restore the NuGet packages                 |
| `dotnet build GameShelf.sln`    | build the backend and the tests            |
| `dotnet test GameShelf.sln`     | backend tests (xUnit)                      |

**Frontend** (in `src/gameshelf.client`):

| Command          | What it does                               |
| ---------------- | ------------------------------------------ |
| `npm run dev`    | dev server at http://localhost:5173        |
| `npm run build`  | type check + production build              |
| `npm run lint`   | linter (oxlint)                            |
| `npm test`       | tests (Vitest + Testing Library)           |
| `npm run format` | format the code (Prettier)                 |

## Packages

**Frontend:** react-router-dom (routing), @tanstack/react-query + axios (API calls and caching),
react-hook-form + zod + @hookform/resolvers (forms and validation), date-fns (dates),
msw (mock API), vitest + @testing-library (tests), prettier + oxlint (code style).
No CSS framework: the styling is our own CSS, see [docs/STYLING.md](docs/STYLING.md) (in Dutch).

**Backend:** Entity Framework Core (SqlServer, Design, Tools), ASP.NET Core Identity, JWT Bearer
authentication, SpaProxy (starts the frontend too) and Scalar (API documentation). The tests use
Mvc.Testing and EF Core InMemory.

> `nuget.config` in the root only uses nuget.org, so that personal or company feeds
> do not break the restore.

## Language

READMEs and code comments are in English. Texts that the user sees, such as labels, error
messages and test data, stay in Dutch, and so do the documents in `docs/`.
