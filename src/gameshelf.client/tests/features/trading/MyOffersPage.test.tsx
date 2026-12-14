import { useQuery } from '@tanstack/react-query'
import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { format } from 'date-fns'
import { http, HttpResponse } from 'msw'
import { server } from '../../server'
import { loginAs, renderRoutes } from '../../utils'
import { api } from '@/api/client'
import type { WishlistItem } from '@/types'
import { games } from '@/features/catalogue/mocks'
import MyOffersPage from '@/features/trading/MyOffersPage'
import { offers, resetTradingMocks } from '@/features/trading/mocks'
import { resetWishlistMocks, wishlistItems } from '@/features/wishlist/mocks'
import { useWishlistsPreview } from '@/features/wishlist/wishlistsPreviewApi'

beforeEach(() => {
  resetWishlistMocks()
  resetTradingMocks()
  loginAs('m1')
})

function renderPage() {
  return renderRoutes([{ path: '/offers', element: <MyOffersPage /> }], '/offers')
}

async function findOfferArticle(regionName: string, headingName: string) {
  const region = await screen.findByRole('region', { name: regionName })
  const heading = within(region).getByRole('heading', { name: headingName })
  return heading.closest<HTMLElement>('article')!
}

test('toont eigen biedingen met richting, status, geldigheid en passende acties', async () => {
  renderPage()
  const received = await screen.findByRole('region', { name: 'Ontvangen biedingen (3)' })
  const sent = screen.getByRole('region', { name: 'Verstuurde biedingen (3)' })

  expect(within(received).getByText('Verlopen')).toBeInTheDocument()
  expect(within(received).getByText('Geaccepteerd')).toBeInTheDocument()
  expect(within(sent).getByText('Afgewezen')).toBeInTheDocument()
  expect(within(sent).getByText('Geannuleerd')).toBeInTheDocument()
  expect(within(sent).getAllByText('Je biedt aan')).toHaveLength(3)
  expect(within(received).getAllByText('Je ontvangt')).toHaveLength(3)
  // Games en leden zijn knoppen die een snel detailvenster openen, geen directe links
  expect(within(sent).getAllByRole('button', { name: 'Wingspan' }).length).toBeGreaterThan(0)
  expect(within(sent).queryByRole('link', { name: 'Wingspan' })).not.toBeInTheDocument()
  expect(screen.getAllByRole('article')).toHaveLength(6)

  // Geldig ontvangen open bod: accepteren en afwijzen beschikbaar
  const validReceived = await findOfferArticle('Ontvangen biedingen (3)', 'Bod van daan')
  expect(within(validReceived).getByRole('button', { name: 'Accepteren' })).toBeEnabled()
  expect(within(validReceived).getByRole('button', { name: 'Afwijzen' })).toBeEnabled()

  // Verlopen ontvangen open bod: accepteren uitgeschakeld met uitleg, afwijzen wel mogelijk
  const expiredReceived = await findOfferArticle('Ontvangen biedingen (3)', 'Bod van noor')
  const disabledAccept = within(expiredReceived).getByRole('button', { name: 'Accepteren' })
  expect(disabledAccept).toBeDisabled()
  expect(disabledAccept).toHaveAccessibleDescription(
    'Een verlopen bod kan niet worden geaccepteerd.',
  )
  expect(within(expiredReceived).getByRole('button', { name: 'Afwijzen' })).toBeEnabled()

  // Al geaccepteerd ontvangen bod: geen knoppen
  const acceptedReceived = await findOfferArticle('Ontvangen biedingen (3)', 'Bod van thijs')
  expect(
    within(acceptedReceived).queryByRole('button', { name: /Accepteren|Afwijzen|Annuleren/ }),
  ).not.toBeInTheDocument()

  // Verstuurd open bod: annuleren beschikbaar; gesloten verstuurde biedingen: geen knoppen
  expect(within(sent).getAllByRole('button', { name: 'Annuleren' })).toHaveLength(1)
  expect(
    within(sent).queryByRole('button', { name: /Accepteren|Afwijzen/ }),
  ).not.toBeInTheDocument()
})

test('accepteren vervult het verlanglijstitem en ververst offers-, wishlist- en preview-queries', async () => {
  const user = userEvent.setup()
  let previewFetchCount = 0
  server.use(
    http.get('/api/wishlists-preview', () => {
      previewFetchCount += 1
      return HttpResponse.json([])
    }),
  )

  function PageWithWishlistProbe() {
    const wishlistQuery = useQuery({
      queryKey: ['wishlist'],
      queryFn: async () => (await api.get<WishlistItem[]>('/wishlist')).data,
    })
    useWishlistsPreview()
    const gloomhaven = wishlistQuery.data?.find((item) => item.id === 1)
    return (
      <>
        <div data-testid="wishlist-item-1-status">
          {gloomhaven?.isFulfilled ? 'vervuld' : 'open'}
        </div>
        <MyOffersPage />
      </>
    )
  }

  renderRoutes([{ path: '/offers', element: <PageWithWishlistProbe /> }], '/offers')

  const validReceived = await findOfferArticle('Ontvangen biedingen (3)', 'Bod van daan')
  expect(screen.getByTestId('wishlist-item-1-status')).toHaveTextContent('open')
  const previewFetchesBefore = previewFetchCount

  await user.click(within(validReceived).getByRole('button', { name: 'Accepteren' }))

  await waitFor(() => {
    expect(within(validReceived).getByText('Geaccepteerd')).toBeInTheDocument()
  })
  expect(within(validReceived).getByText('Vervuld')).toBeInTheDocument()
  expect(
    within(validReceived).queryByRole('button', { name: 'Accepteren' }),
  ).not.toBeInTheDocument()
  expect(within(validReceived).queryByRole('button', { name: 'Afwijzen' })).not.toBeInTheDocument()

  // Doel-verlanglijstitem is vervuld in de gedeelde store én de queries zijn ververst
  expect(wishlistItems.find((item) => item.id === 1)?.isFulfilled).toBe(true)
  await waitFor(() => {
    expect(screen.getByTestId('wishlist-item-1-status')).toHaveTextContent('vervuld')
    expect(previewFetchCount).toBeGreaterThan(previewFetchesBefore)
  })

  // Het andere open bod op hetzelfde item laat zien dat het item al vervuld is
  const otherOfferOnSameItem = await findOfferArticle('Ontvangen biedingen (3)', 'Bod van noor')
  expect(within(otherOfferOnSameItem).getByRole('button', { name: 'Accepteren' })).toBeDisabled()
  expect(
    within(otherOfferOnSameItem).getByText('Dit verlanglijstitem is al vervuld.'),
  ).toBeInTheDocument()
})

test('accepteren annuleert andere open biedingen van dezelfde bieder voor dezelfde gewenste game', async () => {
  const user = userEvent.setup()
  const today = format(new Date(), 'yyyy-MM-dd')

  // m1 biedt Wingspan al aan m2 (bod 4, item 3). Voeg drie extra open biedingen toe:
  // 1) m1 biedt Wingspan ook aan m4 (item 6) -> moet automatisch geannuleerd worden
  // 2) m1 biedt Catan aan m3 (item 5) -> andere game, moet open blijven
  // 3) m3 biedt Wingspan aan m4 (item 6) -> andere bieder, moet open blijven
  offers.push(
    {
      id: 101,
      wishlistItemId: 6,
      offeredById: 'm1',
      askedGame: games[10],
      createdOn: today,
      status: 'Open',
    },
    {
      id: 102,
      wishlistItemId: 5,
      offeredById: 'm1',
      askedGame: games[10],
      createdOn: today,
      status: 'Open',
    },
    {
      id: 103,
      wishlistItemId: 6,
      offeredById: 'm3',
      askedGame: games[10],
      createdOn: today,
      status: 'Open',
    },
  )

  // m2 is eigenaar van item 3 (Wingspan) en accepteert het open bod van m1 (id 4)
  loginAs('m2')
  renderPage()

  const received = await screen.findByRole('region', { name: 'Ontvangen biedingen (2)' })
  const openOfferFromSanne = within(received)
    .getAllByRole('article')
    .find((article) => within(article).queryByRole('button', { name: 'Accepteren' }))!

  await user.click(within(openOfferFromSanne).getByRole('button', { name: 'Accepteren' }))

  await waitFor(() => {
    expect(within(openOfferFromSanne).getByText('Geaccepteerd')).toBeInTheDocument()
  })

  expect(wishlistItems.find((item) => item.id === 3)?.isFulfilled).toBe(true)
  expect(offers.find((o) => o.id === 4)?.status).toBe('Accepted')
  expect(offers.find((o) => o.id === 101)?.status).toBe('Cancelled')
  expect(offers.find((o) => o.id === 102)?.status).toBe('Open')
  expect(offers.find((o) => o.id === 103)?.status).toBe('Open')
})

test('afwijzen zet een ontvangen open bod op Afgewezen zonder het verlanglijstitem te vervullen', async () => {
  const user = userEvent.setup()
  renderPage()

  const validReceived = await findOfferArticle('Ontvangen biedingen (3)', 'Bod van daan')
  await user.click(within(validReceived).getByRole('button', { name: 'Afwijzen' }))

  await waitFor(() => {
    expect(within(validReceived).getByText('Afgewezen')).toBeInTheDocument()
  })
  expect(
    within(validReceived).queryByRole('button', { name: 'Accepteren' }),
  ).not.toBeInTheDocument()
  expect(within(validReceived).queryByRole('button', { name: 'Afwijzen' })).not.toBeInTheDocument()
  expect(wishlistItems.find((item) => item.id === 1)?.isFulfilled).toBe(false)
})

test('annuleren zet een verstuurd open bod op Geannuleerd', async () => {
  const user = userEvent.setup()
  renderPage()

  const sent = await screen.findByRole('region', { name: 'Verstuurde biedingen (3)' })
  const cancelButton = within(sent).getByRole('button', { name: 'Annuleren' })
  const sentArticle = cancelButton.closest<HTMLElement>('article')!

  await user.click(cancelButton)

  await waitFor(() => {
    expect(within(sentArticle).getByText('Geannuleerd')).toBeInTheDocument()
  })
  expect(within(sentArticle).queryByRole('button', { name: 'Annuleren' })).not.toBeInTheDocument()
  expect(offers.find((o) => o.id === 4)?.status).toBe('Cancelled')
})

test('schakelt knoppen uit tijdens een actie en toont een foutmelding als de actie mislukt', async () => {
  const user = userEvent.setup()
  let resolveRequest!: () => void
  server.use(
    http.post('/api/offers/:id/accept', async () => {
      await new Promise<void>((resolve) => {
        resolveRequest = resolve
      })
      return HttpResponse.json({ message: 'Bod accepteren mislukt.' }, { status: 400 })
    }),
  )

  renderPage()

  const validReceived = await findOfferArticle('Ontvangen biedingen (3)', 'Bod van daan')
  const acceptButton = within(validReceived).getByRole('button', { name: 'Accepteren' })
  const rejectButton = within(validReceived).getByRole('button', { name: 'Afwijzen' })

  await user.click(acceptButton)

  await waitFor(() => {
    expect(
      within(validReceived).getByRole('button', { name: 'Bezig met accepteren…' }),
    ).toBeDisabled()
    expect(rejectButton).toBeDisabled()
  })

  resolveRequest()

  expect(await within(validReceived).findByRole('alert')).toHaveTextContent(
    'Bod accepteren mislukt.',
  )
  expect(within(validReceived).getByRole('button', { name: 'Accepteren' })).toBeEnabled()
  expect(rejectButton).toBeEnabled()
})

test('een lid zonder biedingen ziet beide lege toestanden', async () => {
  loginAs('m6')
  renderPage()
  expect(await screen.findByText('Je hebt nog geen biedingen ontvangen.')).toBeInTheDocument()
  expect(screen.getByText('Je hebt nog geen biedingen verstuurd.')).toBeInTheDocument()
  expect(screen.queryByRole('article')).not.toBeInTheDocument()
})

test('herstelt van een mislukte aanvraag met opnieuw proberen', async () => {
  server.use(
    http.get('/api/offers', () =>
      HttpResponse.json({ message: 'Biedingen ophalen mislukt.' }, { status: 503 }),
    ),
  )
  renderPage()
  expect(await screen.findByRole('alert')).toHaveTextContent('Biedingen ophalen mislukt.')
  server.resetHandlers()
  await userEvent.setup().click(screen.getByRole('button', { name: 'Opnieuw proberen' }))
  expect(await screen.findByRole('region', { name: 'Ontvangen biedingen (3)' })).toBeInTheDocument()
})

test('een game opent een snel detailvenster met een link naar de catalogus', async () => {
  const user = userEvent.setup()
  renderPage()

  const sent = await screen.findByRole('region', { name: 'Verstuurde biedingen (3)' })
  const trigger = within(sent).getAllByRole('button', { name: 'Wingspan' })[0]
  await user.click(trigger)

  const dialog = await screen.findByRole('dialog', { name: 'Wingspan' })
  expect(within(dialog).getByText('Stonemaier Games, 2019')).toBeInTheDocument()
  expect(within(dialog).getByRole('link', { name: 'Naar catalogus' })).toHaveAttribute(
    'href',
    '/catalogue/9',
  )

  await user.click(within(dialog).getByRole('button', { name: 'Sluiten' }))
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  // Na het sluiten staat de focus weer op de knop die het venster opende
  expect(trigger).toHaveFocus()
})

test('een lid opent een snel detailvenster met openbare planken en een link naar het profiel', async () => {
  const user = userEvent.setup()
  renderPage()

  const received = await screen.findByRole('region', { name: 'Ontvangen biedingen (3)' })
  await user.click(within(received).getByRole('button', { name: 'daan' }))

  const dialog = await screen.findByRole('dialog', { name: 'daan' })
  expect(within(dialog).getByRole('link', { name: 'Naar profiel' })).toHaveAttribute(
    'href',
    '/members/m2',
  )
  // Alleen openbare planken; de privéplank van daan staat er niet tussen
  expect(await within(dialog).findByRole('link', { name: 'Campagnes' })).toHaveAttribute(
    'href',
    '/shelves/3',
  )
  expect(within(dialog).getByRole('link', { name: 'Partyspellen' })).toBeInTheDocument()
  expect(within(dialog).queryByText('Mijn geheime favorieten')).not.toBeInTheDocument()
})
