import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { server } from '../../server'
import { loginAs, renderRoutes } from '../../utils'
import { resetSessionMocks } from '@/features/sessions/mocks'
import SessionDetailPage from '@/features/sessions/SessionDetailPage'

const routes = [{ path: '/sessions/:id', element: <SessionDetailPage /> }]

beforeEach(() => resetSessionMocks())

async function namesUnder(heading: RegExp) {
  const title = await screen.findByRole('heading', { name: heading })
  const list = title.nextElementSibling as HTMLElement
  return within(list)
    .queryAllByRole('link')
    .map((link) => link.textContent)
}

test('toont bevestigde spelers, de wachtlijst en mijn positie daarop', async () => {
  loginAs('m2')
  renderRoutes(routes, '/sessions/3')

  expect(await namesUnder(/Bevestigde spelers \(4 van 4\)/)).toEqual([
    'noor',
    'thijs',
    'lotte',
    'sanne',
  ])
  expect(await namesUnder(/Wachtlijst \(2\)/)).toEqual(['milan', 'daan'])
  expect(screen.getByText('Je staat op plek 2 van de wachtlijst.')).toBeInTheDocument()
})

test('aanmelden geeft een bevestigde plek en afmelden haalt die weer weg', async () => {
  const user = userEvent.setup()
  loginAs('m2')
  renderRoutes(routes, '/sessions/1')

  await user.click(await screen.findByRole('button', { name: 'Aanmelden' }))
  expect(await screen.findByText('Je hebt een bevestigde plek.')).toBeInTheDocument()
  expect(await namesUnder(/Bevestigde spelers \(1 van 10\)/)).toEqual(['daan'])

  await user.click(screen.getByRole('button', { name: 'Afmelden' }))
  expect(await screen.findByText('Nog niemand aangemeld.')).toBeInTheDocument()
})

test('na afmelden van een speler schuift de eerste wachtende door', async () => {
  const user = userEvent.setup()
  loginAs('m3')
  renderRoutes(routes, '/sessions/3')

  await user.click(await screen.findByRole('button', { name: 'Afmelden' }))

  expect(await namesUnder(/Wachtlijst \(1\)/)).toEqual(['daan'])
  expect(await namesUnder(/Bevestigde spelers \(4 van 4\)/)).toEqual([
    'thijs',
    'lotte',
    'sanne',
    'milan',
  ])
})

test('een geannuleerde avond heeft geen aanmeldknop', async () => {
  loginAs('m1')
  renderRoutes(routes, '/sessions/4')

  await screen.findByRole('heading', { name: /Bevestigde spelers/ })
  expect(screen.queryByRole('button', { name: 'Aanmelden' })).not.toBeInTheDocument()
})

test('toont de gegevens van de avond in het Nederlands', async () => {
  loginAs('m2')
  renderRoutes(routes, '/sessions/3')

  expect(await screen.findByRole('heading', { name: 'Pokeravond', level: 1 })).toBeInTheDocument()
  expect(screen.getByText('4 van 4 plekken bezet, vol')).toBeInTheDocument()
  expect(screen.getByText('clubruimte')).toBeInTheDocument()
})

test('meldt dat een geannuleerde avond niet doorgaat', async () => {
  loginAs('m1')
  renderRoutes(routes, '/sessions/4')

  expect(
    await screen.findByText('Deze spelavond is geannuleerd en gaat niet door.'),
  ).toBeInTheDocument()
})

test('een onbekende avond geeft een melding met een link terug', async () => {
  loginAs('m2')
  renderRoutes(routes, '/sessions/999')

  expect(await screen.findByRole('alert')).toHaveTextContent('Deze spelavond bestaat niet (meer).')
  expect(screen.getByRole('link', { name: 'Terug naar de spelavonden' })).toBeInTheDocument()
})

test('toont de foutmelding van de server als aanmelden mislukt', async () => {
  const user = userEvent.setup()
  loginAs('m2')
  server.use(
    http.post('/api/sessions/1/signups', () =>
      HttpResponse.json({ message: 'Aanmelden lukt even niet' }, { status: 500 }),
    ),
  )
  renderRoutes(routes, '/sessions/1')

  await user.click(await screen.findByRole('button', { name: 'Aanmelden' }))

  expect(await screen.findByText('Aanmelden lukt even niet')).toBeInTheDocument()
})
