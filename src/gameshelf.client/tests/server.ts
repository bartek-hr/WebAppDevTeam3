import { setupServer } from 'msw/node'
import { handlers } from '@/mocks/handlers'

// The same mock API as in the browser, now for the tests
export const server = setupServer(...handlers)
