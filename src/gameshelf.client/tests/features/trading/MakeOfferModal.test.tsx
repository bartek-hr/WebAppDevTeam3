import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { loginAs, renderRoutes } from '../../utils'
import type { WishlistItem } from '@/types'
import MakeOfferModal from '@/features/trading/MakeOfferModal'
import { offers, resetTradingMocks } from '@/features/trading/mocks'
import { resetWishlistMocks, wishlistItems } from '@/features/wishlist/mocks'

// Gebruik een echt item uit de gedeelde verlanglijst-mocks: daan (m2) zoekt Wingspan
const getTargetWishlistItem = (): WishlistItem => {
  const item = wishlistItems.find((entry) => entry.id === 3)
  if (!item) throw new Error('Verlanglijst-item 3 ontbreekt in de mocks')
  return item
}

function renderModal(item: WishlistItem, onClose = vi.fn()) {
  renderRoutes([{ path: '/', element: <MakeOfferModal wishlistItem={item} onClose={onClose} /> }])
  return onClose
}

beforeEach(() => {
  resetWishlistMocks()
  resetTradingMocks()
  loginAs('m1')
})

test('toont de gezochte game, het lid en de opmerking', async () => {
  renderModal(getTargetWishlistItem())

  expect(await screen.findByText('daan')).toBeInTheDocument()
  expect(screen.getByRole('heading', { name: 'Wingspan' })).toBeInTheDocument()
  expect(screen.getByText('Stonemaier Games, 2019')).toBeInTheDocument()
  expect(screen.getByText(/Liefst met Nederlandstalige spelregels/)).toBeInTheDocument()
})

test('toont geen formulier bij je eigen verlanglijst-item', async () => {
  renderModal({ ...getTargetWishlistItem(), ownerId: 'm1' })

  expect(await screen.findByText('Dit is je eigen verlanglijst-item.')).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Bod doen' })).not.toBeInTheDocument()
})

test('toont geen formulier bij een vervuld item', () => {
  renderModal({ ...getTargetWishlistItem(), isFulfilled: true })

  expect(
    screen.getByText('Dit item is al vervuld en neemt geen biedingen meer aan.'),
  ).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Bod doen' })).not.toBeInTheDocument()
})

test('toont een melding als er geen game gekozen is', async () => {
  const user = userEvent.setup()
  const onClose = renderModal(getTargetWishlistItem())

  await user.click(screen.getByRole('button', { name: 'Bod doen' }))

  expect(await screen.findByText('Kies de game die je terugvraagt')).toBeInTheDocument()
  expect(onClose).not.toHaveBeenCalled()
})

test('doet een bod en sluit de modal', async () => {
  const user = userEvent.setup()
  const onClose = renderModal(getTargetWishlistItem())

  const picker = await screen.findByRole('combobox', { name: 'Welke game vraag je terug?' })
  await user.type(picker, 'azul')
  await user.click(screen.getByRole('option', { name: /Azul/ }))
  await user.click(screen.getByRole('button', { name: 'Bod doen' }))

  await vi.waitFor(() => expect(onClose).toHaveBeenCalled())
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
