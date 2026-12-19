# gameshelf.client

React + TypeScript frontend of GameShelf (Vite). See the [README in the root](../../README.md) for
starting the project and [docs/TAAKVERDELING.md](../../docs/TAAKVERDELING.md) (in Dutch) for who builds what.

```text
src/gameshelf.client/
├── src/
│   ├── api/                 shared axios instance (baseURL /api) and error handling
│   ├── components/          reusable components by category
│   │   ├── layout/          Layout, NavMenu, NotFoundPage
│   │   ├── ui/              Alert, IconButton, Icons, Modal, PageSpinner
│   │   └── games/           BoxImage, GameCard, GamePicker
│   ├── features/<domain>/   pages, api.ts (React Query) and mocks.ts (MSW) per domain
│   ├── mocks/               MSW setup, collects the handlers of all features
│   ├── styles/              our own CSS tokens and base styling
│   ├── types/index.ts       domain types based on the case
│   ├── utils/               small helper functions
│   └── routes.tsx           all routes
└── tests/                   all Vitest tests + test setup (mirrors src/ and the backend tests)
```

Use the path alias `@/` to import directly from `src/` in `tests/` (or in deep folders in `src/`).

Comments are in English; texts that the user sees stay in Dutch (see the README in the root).
