import { http, HttpResponse, type HttpHandler } from 'msw'
import type { WishlistItem } from '../../types'
import { getCurrentMember } from '../auth/mocks'
import { games } from '../catalogue/mocks'

// Eigenaar: Bartosz. Gedeelde nep-endpoints en seed-items voor verlanglijsten (alleen actief als VITE_USE_MOCKS=true).
const seedWishlistItems = (): WishlistItem[] => [
  {
    id: 1,
    ownerId: 'm1',
    game: games[1],
    priority: 1,
    note: 'Voor onze volgende campagne.',
    isFulfilled: false,
  },
  {
    id: 2,
    ownerId: 'm1',
    game: games[14],
    priority: 2,
    isFulfilled: true,
  },
  {
    id: 3,
    ownerId: 'm2',
    game: games[8],
    priority: 1,
    note: 'Liefst met Nederlandstalige spelregels.',
    isFulfilled: false,
  },
  {
    id: 4,
    ownerId: 'm2',
    game: games[2],
    priority: 2,
    isFulfilled: true,
  },
  {
    id: 5,
    ownerId: 'm3',
    game: games[0],
    priority: 1,
    isFulfilled: false,
  },
  {
    id: 6,
    ownerId: 'm4',
    game: games[8],
    priority: 1,
    isFulfilled: false,
  },
]

export const wishlistItems: WishlistItem[] = seedWishlistItems()

// Zet de verlanglijst-items terug naar de seed, zodat tests niet van elkaars volgorde afhangen
export function resetWishlistMocks() {
  wishlistItems.splice(0, wishlistItems.length, ...seedWishlistItems())
}

export const wishlistHandlers: HttpHandler[] = [
  http.get('/api/wishlist', ({ request }) => {
    if (!getCurrentMember(request)) {
      return HttpResponse.json({ message: 'Niet ingelogd' }, { status: 401 })
    }
    const url = new URL(request.url)
    const memberId = url.searchParams.get('memberId')
    const gameIdParam = url.searchParams.get('gameId')

    let result = wishlistItems
    if (memberId) {
      result = result.filter((item) => item.ownerId === memberId)
    }
    if (gameIdParam) {
      const gameId = Number(gameIdParam)
      result = result.filter((item) => item.game.id === gameId)
    }
    return HttpResponse.json(result)
  }),
]
