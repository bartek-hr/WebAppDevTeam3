import { screen, within } from '@testing-library/react'
import { loginAs, renderRoutes } from '../../test/utils'
import SessionsPage from './SessionsPage'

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
