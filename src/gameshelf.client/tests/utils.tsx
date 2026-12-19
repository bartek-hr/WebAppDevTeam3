import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { createMemoryRouter, RouterProvider, type RouteObject } from 'react-router-dom'
import { TOKEN_KEY } from '@/api/client'
import AuthProvider from '@/features/auth/AuthProvider'

// Renders routes with the same providers as the app: React Query, auth and the router
export function renderRoutes(routes: RouteObject[], initialPath = '/') {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  const router = createMemoryRouter(routes, { initialEntries: [initialPath] })
  const result = render(
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <RouterProvider router={router} />
      </AuthProvider>
    </QueryClientProvider>,
  )
  return { ...result, router }
}

// Starts the test as a logged-in mock member (see features/auth/mocks.ts for the ids)
export function loginAs(memberId: string) {
  localStorage.setItem(TOKEN_KEY, `mock-token-${memberId}`)
}
