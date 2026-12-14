import { http, HttpResponse } from 'msw'
import { screen, within } from '@testing-library/react'
import { server } from '../../server'
import { loginAs, renderRoutes } from '../../utils'
import SessionsPage from '@/features/sessions/SessionsPage'

const routes = [{ path: '/sessions', element: <SessionsPage /> }]

async function findRow(title: string) {
  return (await screen.findByRole('link', { name: title })).closest<HTMLElement>('tr')!
}

beforeEach(() => loginAs('m2'))

test('toont komende avonden met bezetting, ook de volle en de geannuleerde', async () => {
  renderRoutes(routes, '/sessions')

  expect(within(await findRow('Spelavond')).getByText('Nog 10 plekken')).toBeInTheDocument()

  const full = await findRow('Pokeravond')
  expect(within(full).getByText('10 van 10')).toBeInTheDocument()
  expect(within(full).getByText('Vol')).toBeInTheDocument()

  const cancelled = await findRow('Campagne-avond Gloomhaven')
  expect(within(cancelled).getByText('Geannuleerd')).toBeInTheDocument()
})

test('laat avonden die al geweest zijn weg', async () => {
  renderRoutes(routes, '/sessions')

  await findRow('Spelavond')
  expect(screen.queryByRole('link', { name: 'Nieuwjaarstoernooi Catan' })).not.toBeInTheDocument()
})

test('toont een foutmelding als de avonden niet geladen kunnen worden', async () => {
  server.use(
    http.get('/api/sessions', () =>
      HttpResponse.json({ message: 'Server is even weg' }, { status: 500 }),
    ),
  )
  renderRoutes(routes, '/sessions')

  expect(await screen.findByRole('alert')).toHaveTextContent('Server is even weg')
})
