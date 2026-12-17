import { screen } from '@testing-library/react'
import Layout from '@/components/layout/Layout'
import { renderRoutes } from './utils'

// Smoke test: shows what a component test looks like (npm test)
test('toont de navigatiebalk', () => {
  renderRoutes([{ path: '/', element: <Layout /> }])
  expect(screen.getByText('GameShelf')).toBeInTheDocument()
})
