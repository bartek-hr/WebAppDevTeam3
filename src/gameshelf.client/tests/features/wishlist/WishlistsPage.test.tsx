import { useEffect } from 'react'
import { useQueryClient, type QueryClient } from '@tanstack/react-query'
import { act, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import axios from 'axios'
import { http, HttpResponse } from 'msw'
import { api } from '@/api/client'
import { offers, resetTradingMocks } from '@/features/trading/mocks'
import { resetWishlistMocks, wishlistItems } from '@/features/wishlist/mocks'
import WishlistsPage from '@/features/wishlist/WishlistsPage'
import type { WishlistItem } from '@/types'
import { server } from '../../server'
import { loginAs, renderRoutes } from '../../utils'

function QueryClientCapture({ onClient }: { onClient: (client: QueryClient) => void }) {
  const queryClient = useQueryClient()
  useEffect(() => {
    onClient(queryClient)
  }, [onClient, queryClient])
  return null
}

const routes = [
  { path: '/wishlists', element: <WishlistsPage /> },
  { path: '/members/:id', element: <h1>Ledenprofiel</h1> },
]

function getCardByTitle(title: string, memberName?: string) {
  const articles = screen.getAllByRole('article').filter((article) => {
    const hasTitle = within(article).queryByRole('link', { name: title }) !== null
    if (!hasTitle) return false
    if (!memberName) return true
    return within(article).queryByRole('link', { name: memberName }) !== null
  })
  expect(articles).toHaveLength(1)
  return articles[0]
}

beforeEach(() => {
  resetWishlistMocks()
  resetTradingMocks()
  loginAs('m1')
})

afterEach(() => {
  resetWishlistMocks()
  resetTradingMocks()
})

test('toont wensen van meerdere leden met notities, vervulde status en bod-knoppen alleen voor open wensen van anderen', async () => {
  renderRoutes(routes, '/wishlists')
  expect(await screen.findByText('6 van 6 wensen')).toBeInTheDocument()
  expect(screen.getByText('Voor onze volgende campagne.')).toBeInTheDocument()
  expect(screen.getByText('Liefst met Nederlandstalige spelregels.')).toBeInTheDocument()
  expect(screen.getAllByText('Prioriteit 1')).toHaveLength(4)
  expect(screen.getAllByText('Vervuld')).toHaveLength(2)

  // Own open item (m1): no "Bod doen" button
  const ownOpenCard = getCardByTitle('Gloomhaven', 'sanne')
  expect(within(ownOpenCard).queryByRole('button', { name: 'Bod doen' })).not.toBeInTheDocument()

  // Own fulfilled item (m1): "Vervuld" badge and no "Bod doen" button
  const ownFulfilledCard = getCardByTitle('Azul', 'sanne')
  expect(within(ownFulfilledCard).getByText('Vervuld')).toBeInTheDocument()
  expect(
    within(ownFulfilledCard).queryByRole('button', { name: 'Bod doen' }),
  ).not.toBeInTheDocument()

  // Fulfilled item of another member (m2): "Vervuld" badge and no "Bod doen" button
  const otherFulfilledCard = getCardByTitle('Codenames', 'daan')
  expect(within(otherFulfilledCard).getByText('Vervuld')).toBeInTheDocument()
  expect(
    within(otherFulfilledCard).queryByRole('button', { name: 'Bod doen' }),
  ).not.toBeInTheDocument()

  // Only the 3 open wishes of other members show the "Bod doen" button
  expect(screen.getAllByRole('button', { name: 'Bod doen' })).toHaveLength(3)
})

test('combineert zoeken en lidfilter, bewaart filters bij heropenen en wist ze', async () => {
  const user = userEvent.setup()
  const { router, unmount } = renderRoutes(routes, '/wishlists')
  await screen.findByText('6 van 6 wensen')
  await user.type(screen.getByRole('searchbox'), ' WINGSpan ')
  expect(screen.getByText('2 van 6 wensen')).toBeInTheDocument()
  await user.selectOptions(screen.getByRole('combobox', { name: 'Lid' }), 'm2')
  expect(screen.getByText('1 van 6 wensen')).toBeInTheDocument()
  const path = router.state.location.pathname + router.state.location.search
  unmount()
  renderRoutes(routes, path)
  await screen.findByText('1 van 6 wensen')
  expect(screen.getByRole('combobox', { name: 'Lid' })).toHaveValue('m2')
  await user.selectOptions(screen.getByRole('combobox', { name: 'Lid' }), 'm1')
  expect(screen.getByText(/Geen wensen gevonden/)).toBeInTheDocument()
  await user.click(screen.getByRole('button', { name: 'Filters wissen' }))
  expect(screen.getByText('6 van 6 wensen')).toBeInTheDocument()
  expect(screen.getByRole('searchbox')).toHaveValue('')
})

test('opent lidfilter via profiel-URL en navigeert naar het lid', async () => {
  const user = userEvent.setup()
  const { router } = renderRoutes(routes, '/wishlists?member=m3')
  await screen.findByText('1 van 6 wensen')
  expect(screen.getByRole('combobox', { name: 'Lid' })).toHaveValue('m3')
  await user.click(screen.getByRole('link', { name: 'noor' }))
  expect(await screen.findByRole('heading', { name: 'Ledenprofiel' })).toBeInTheDocument()
  expect(router.state.location.pathname).toBe('/members/m3')
})

test('lid zonder wensen en onbekend lid tonen geen ongefilterde resultaten', async () => {
  const user = userEvent.setup()
  renderRoutes(routes, '/wishlists?member=missing')
  await screen.findByText('0 van 6 wensen')
  expect(screen.getByRole('combobox', { name: 'Lid' })).toHaveDisplayValue('Onbekend lid')
  await user.selectOptions(screen.getByRole('combobox', { name: 'Lid' }), 'm5')
  expect(screen.getByText(/Geen wensen gevonden/)).toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'Wingspan' })).not.toBeInTheDocument()
})

test('opent MakeOfferModal op een open item van een ander lid en verstuurt een bod', async () => {
  const user = userEvent.setup()
  renderRoutes(routes, '/wishlists')
  await screen.findByText('6 van 6 wensen')

  const daanCard = getCardByTitle('Wingspan', 'daan')
  await user.click(within(daanCard).getByRole('button', { name: 'Bod doen' }))

  const dialog = await screen.findByRole('dialog')
  expect(within(dialog).getByRole('heading', { name: 'Bod doen' })).toBeInTheDocument()
  expect(within(dialog).getByRole('heading', { name: 'Wingspan' })).toBeInTheDocument()
  expect(await within(dialog).findByText('daan')).toBeInTheDocument()
  expect(within(dialog).getByText(/Liefst met Nederlandstalige spelregels\./)).toBeInTheDocument()

  const picker = within(dialog).getByRole('combobox', { name: 'Welke game vraag je terug?' })
  await user.type(picker, 'azul')
  await user.click(within(dialog).getByRole('option', { name: /Azul/ }))
  await user.click(within(dialog).getByRole('button', { name: 'Bod doen' }))

  await vi.waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  expect(offers).toEqual(
    expect.arrayContaining([
      expect.objectContaining({
        wishlistItemId: 3,
        offeredById: 'm1',
        askedGame: expect.objectContaining({ title: 'Azul' }),
        status: 'Open',
      }),
    ]),
  )
})

test('ververst vervulde status direct na invalidatie en blokkeert nieuwe biedingen', async () => {
  const user = userEvent.setup()
  let queryClient: QueryClient | null = null
  renderRoutes(
    [
      {
        path: '/wishlists',
        element: (
          <>
            <QueryClientCapture onClient={(client) => (queryClient = client)} />
            <WishlistsPage />
          </>
        ),
      },
    ],
    '/wishlists',
  )
  await screen.findByText('6 van 6 wensen')

  const noorCard = getCardByTitle('Catan', 'noor')
  expect(within(noorCard).getByRole('button', { name: 'Bod doen' })).toBeInTheDocument()
  expect(within(noorCard).queryByText('Vervuld')).not.toBeInTheDocument()

  // Open the modal while the item is still open, and fulfil it after that
  await user.click(within(noorCard).getByRole('button', { name: 'Bod doen' }))
  expect(await screen.findByRole('dialog')).toBeInTheDocument()

  const item = wishlistItems.find((entry) => entry.id === 5)!
  item.isFulfilled = true

  await act(async () => {
    await queryClient!.invalidateQueries({ queryKey: ['wishlist'] })
  })

  const dialog = screen.getByRole('dialog')
  expect(
    await within(dialog).findByText('Dit item is al vervuld en neemt geen biedingen meer aan.'),
  ).toBeInTheDocument()
  expect(within(dialog).queryByRole('button', { name: 'Bod doen' })).not.toBeInTheDocument()

  await user.click(within(dialog).getByText('Sluiten'))
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

  const updatedNoorCard = getCardByTitle('Catan', 'noor')
  expect(within(updatedNoorCard).getByText('Vervuld')).toBeInTheDocument()
  expect(
    within(updatedNoorCard).queryByRole('button', { name: 'Bod doen' }),
  ).not.toBeInTheDocument()
})

test('toont serverfout in de modal als een item intussen vervuld is', async () => {
  const user = userEvent.setup()
  renderRoutes(routes, '/wishlists')
  await screen.findByText('6 van 6 wensen')

  const noorCard = getCardByTitle('Catan', 'noor')
  await user.click(within(noorCard).getByRole('button', { name: 'Bod doen' }))

  const dialog = await screen.findByRole('dialog')
  const picker = within(dialog).getByRole('combobox', { name: 'Welke game vraag je terug?' })
  await user.type(picker, 'azul')
  await user.click(within(dialog).getByRole('option', { name: /Azul/ }))

  // The item is fulfilled before the request reaches the server
  wishlistItems.find((entry) => entry.id === 5)!.isFulfilled = true
  await user.click(within(dialog).getByRole('button', { name: 'Bod doen' }))

  expect(await within(dialog).findByRole('alert')).toHaveTextContent(
    'Dit item is al vervuld en neemt geen biedingen meer aan.',
  )
  expect(screen.getByRole('dialog')).toBeInTheDocument()
})

test('MSW ondersteunt filteren via GET /api/wishlist?memberId=', async () => {
  const { data } = await api.get<WishlistItem[]>('/wishlist', { params: { memberId: 'm2' } })
  expect(data).toHaveLength(2)
  expect(data.every((item) => item.ownerId === 'm2')).toBe(true)
})

test.each([
  {
    name: 'ontbrekend item',
    itemId: 999,
    status: 404,
    message: 'Dit verlanglijstitem bestaat niet.',
  },
  {
    name: 'eigen item',
    itemId: 1,
    status: 403,
    message: 'Je kunt geen bod doen op je eigen verlanglijstitem.',
  },
  {
    name: 'vervuld item',
    itemId: 4,
    status: 400,
    message: 'Dit item is al vervuld en neemt geen biedingen meer aan.',
  },
])('MSW weigert bod op $name met HTTP $status', async ({ itemId, status, message }) => {
  const error = await api
    .post(`/wishlist-items/${itemId}/offers`, { askedGameId: 15 })
    .catch((err: unknown) => err)

  expect(axios.isAxiosError(error)).toBe(true)
  if (!axios.isAxiosError(error)) return
  expect(error.response?.status).toBe(status)
  expect(error.response?.data).toEqual({ message })
})

test('bod geplaatst via /wishlists verschijnt ook in GET /api/offers', async () => {
  const user = userEvent.setup()
  renderRoutes(routes, '/wishlists?member=m3')

  const catanCard = (await screen.findByText('Catan')).closest('article')!
  await user.click(within(catanCard).getByRole('button', { name: 'Bod doen' }))

  const picker = await screen.findByRole('combobox', { name: 'Welke game vraag je terug?' })
  await user.type(picker, 'azul')
  await user.click(screen.getByRole('option', { name: /Azul/ }))
  await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Bod doen' }))

  await vi.waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

  const { data } = await api.get<
    Array<{ wishlistItemId: number; offeredById: string; status: string; askedGame: { title: string } }>
  >('/offers')
  expect(data).toEqual(
    expect.arrayContaining([
      expect.objectContaining({
        wishlistItemId: 5,
        offeredById: 'm1',
        status: 'Open',
        askedGame: expect.objectContaining({ title: 'Azul' }),
      }),
    ]),
  )
})

test('toont een lege lijst', async () => {
  server.use(http.get('/api/wishlist', () => HttpResponse.json([])))
  renderRoutes(routes, '/wishlists')
  expect(
    await screen.findByText('Er staan nog geen games op de verlanglijsten.'),
  ).toBeInTheDocument()
})

test.each(['/api/wishlist', '/api/games', '/api/members'])(
  'meldt fouten van %s en herstelt',
  async (endpoint) => {
    server.use(
      http.get(endpoint, () =>
        HttpResponse.json({ message: 'Tijdelijk niet beschikbaar' }, { status: 500 }),
      ),
    )
    const user = userEvent.setup()
    renderRoutes(routes, '/wishlists')
    expect(await screen.findByRole('alert')).toHaveTextContent('Tijdelijk niet beschikbaar')
    expect(screen.queryByText('6 van 6 wensen')).not.toBeInTheDocument()
    server.resetHandlers()
    await user.click(screen.getByRole('button', { name: 'Opnieuw proberen' }))
    expect(await screen.findByText('6 van 6 wensen')).toBeInTheDocument()
  },
)
