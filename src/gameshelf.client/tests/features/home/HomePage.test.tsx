import { screen, within } from '@testing-library/react'
import { loginAs, renderRoutes } from '../../utils'
import { resetLendingMocks } from '@/features/lending/mocks'
import { resetTradingMocks } from '@/features/trading/mocks'
import HomePage from '@/features/home/HomePage'

const routes = [{ path: '/', element: <HomePage /> }]

beforeEach(() => {
  resetLendingMocks()
  resetTradingMocks()
})

test('toont alleen geldige biedingen op mijn eigen verlanglijst', async () => {
  loginAs('m1')
  renderRoutes(routes)

  const card = await screen.findByRole('region', { name: 'Ontvangen biedingen' })
  // The expired offer from noor and the accepted offer from thijs are left out
  expect(await within(card).findAllByRole('listitem')).toHaveLength(1)
  expect(within(card).getByText('daan')).toBeInTheDocument()
})

test('toont alleen openstaande aanvragen op mijn eigen dozen', async () => {
  loginAs('m2')
  renderRoutes(routes)

  const card = await screen.findByRole('region', { name: 'Aanvragen voor mijn dozen' })
  expect(await within(card).findAllByRole('listitem')).toHaveLength(3)
  expect(within(card).getByText('noor')).toBeInTheDocument()
})

test('toont een lege toestand als niemand iets heeft aangevraagd', async () => {
  loginAs('m3')
  renderRoutes(routes)

  const card = await screen.findByRole('region', { name: 'Aanvragen voor mijn dozen' })
  expect(
    await within(card).findByText('Er wachten geen aanvragen op jouw antwoord.'),
  ).toBeInTheDocument()
})

test('toont een lening die binnenkort terug moet', async () => {
  loginAs('m2')
  renderRoutes(routes)

  const card = await screen.findByRole('region', { name: 'Leningen die aandacht vragen' })
  // The loan of my box that was already returned does not count
  expect(await within(card).findAllByRole('listitem')).toHaveLength(1)
  expect(within(card).getByText('Nog 4 dagen')).toBeInTheDocument()
})

test('toont te late leningen, geleend en uitgeleend', async () => {
  loginAs('m6')
  renderRoutes(routes)

  const card = await screen.findByRole('region', { name: 'Leningen die aandacht vragen' })
  expect(await within(card).findAllByText(/Te laat sinds/)).toHaveLength(2)
})
