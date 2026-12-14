# gameshelf.client

React + TypeScript frontend van GameShelf (Vite). Zie de [README in de root](../../README.md) voor
het starten van het project en [docs/TAAKVERDELING.md](../../docs/TAAKVERDELING.md) voor wie wat bouwt.

```text
src/gameshelf.client/
├── src/
│   ├── api/                 gedeelde axios-instantie (baseURL /api) en foutafhandeling
│   ├── components/          herbruikbare componenten op categorie
│   │   ├── layout/          Layout, NavMenu, NotFoundPage
│   │   ├── ui/              Alert, IconButton, Icons, Modal, PageSpinner
│   │   └── games/           BoxImage, GameCard, GamePicker
│   ├── features/<domein>/   pagina's, api.ts (React Query) en mocks.ts (MSW) per domein
│   ├── mocks/               MSW-setup, verzamelt de handlers van alle features
│   ├── styles/              eigen CSS-tokens en basisopmaak
│   ├── types/index.ts       domeintypes volgens de casus
│   ├── utils/               kleine hulpfuncties
│   └── routes.tsx           alle routes
└── tests/                   alle Vitest-tests + test-setup (spiegelt src/ en de backend-tests)
```

Gebruik het padalias `@/` om vanuit `tests/` (of diepe mappen in `src/`) direct uit `src/` te importeren.
