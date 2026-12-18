import { http, HttpResponse, type HttpHandler } from 'msw'
import type { WishlistItem } from '../../types'
import { getCurrentMember, members } from '../auth/mocks'
import { games } from '../catalogue/mocks'
import { offers } from '../trading/mocks'
import type { WishlistItemDto } from './api'

interface WishlistRequestDto {
  gameId: number
  priority: number
  note?: string | null
}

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

// Open biedingen houden het item vast, net als in de backend
const hasOpenOffers = (itemId: number) =>
  offers.some((offer) => offer.wishlistItemId === itemId && offer.status === 'Open')

const toDto = (item: WishlistItem): WishlistItemDto => ({
  id: item.id,
  ownerId: item.ownerId,
  ownerName: members.find((member) => member.id === item.ownerId)?.userName ?? item.ownerId,
  gameId: item.game.id,
  gameName: item.game.title,
  priority: item.priority,
  note: item.note ?? null,
  isFulfilled: item.isFulfilled,
})

function getMember(request: Request) {
  return getCurrentMember(request) as
    | { id: string; userName?: string }
    | null
}

function unauthorized() {
  return HttpResponse.json(
    { message: 'Niet ingelogd' },
    { status: 401 },
  )
}

function validateWishlistDto(dto: WishlistRequestDto) {
  if (
    !Number.isInteger(dto.gameId) ||
    dto.gameId <= 0 ||
    !games.some((game) => game.id === dto.gameId)
  ) {
    return 'Game bestaat niet.'
  }

  if (
    !Number.isInteger(dto.priority) ||
    dto.priority < 1 ||
    dto.priority > 5
  ) {
    return 'Prioriteit moet tussen 1 en 5 liggen.'
  }

  return null
}

export const wishlistHandlers: HttpHandler[] = [
  // GET: /api/wishlist/mine
  // Get own wishlist
  http.get('/api/wishlist/mine', ({ request }) => {
    const member = getMember(request)

    if (!member) return unauthorized()

    const result = wishlistItems.filter(
      (item) => item.ownerId === member.id,
    )

    return HttpResponse.json(result.map(toDto))
  }),

  // GET: /api/wishlist
  // Get all wishlists with optional filters
  http.get('/api/wishlist', ({ request }) => {
    const member = getMember(request)

    if (!member) return unauthorized()

    const url = new URL(request.url)
    const gameId = url.searchParams.get('gameId')
    const memberId = url.searchParams.get('memberId')

    let result = [...wishlistItems]

    if (gameId) {
      result = result.filter(
        (item) => item.game.id === Number(gameId),
      )
    }

    if (memberId) {
      result = result.filter(
        (item) => item.ownerId === memberId,
      )
    }

    return HttpResponse.json(result.map(toDto))
  }),

  // GET: /api/wishlist/:id
  // Get one wishlist item
  http.get('/api/wishlist/:id', ({ request, params }) => {
    if (!getMember(request)) return unauthorized()

    const item = wishlistItems.find(
      (item) => item.id === Number(params.id),
    )

    if (!item) {
      return HttpResponse.json(
        { message: 'Wishlist item niet gevonden.' },
        { status: 404 },
      )
    }

    return HttpResponse.json(toDto(item))
  }),

  // POST: /api/wishlist
  // Create wishlist item
  http.post('/api/wishlist', async ({ request }) => {
    const member = getMember(request)

    if (!member) return unauthorized()

    let dto: WishlistRequestDto

    try {
      dto = (await request.json()) as WishlistRequestDto
    } catch {
      return HttpResponse.json(
        { message: 'Ongeldige request.' },
        { status: 400 },
      )
    }

    const validationError = validateWishlistDto(dto)

    if (validationError) {
      return HttpResponse.json(
        { message: validationError },
        { status: 400 },
      )
    }

    const game = games.find((game) => game.id === dto.gameId)!

    const newItem: WishlistItem = {
      id: Math.max(0, ...wishlistItems.map((item) => item.id)) + 1,
      ownerId: member.id,
      game,
      priority: dto.priority,
      note: dto.note ?? undefined,
      isFulfilled: false,
    }

    wishlistItems.push(newItem)

    return HttpResponse.json(toDto(newItem), { status: 201 })
  }),

  // PUT: /api/wishlist/:id
  // Update own wishlist item
  http.put('/api/wishlist/:id', async ({ request, params }) => {
    const member = getMember(request)

    if (!member) return unauthorized()

    const id = Number(params.id)

    const index = wishlistItems.findIndex(
      (item) => item.id === id && item.ownerId === member.id,
    )

    if (index === -1) {
      return HttpResponse.json(
        { message: 'Wishlist item niet gevonden.' },
        { status: 404 },
      )
    }

    const item = wishlistItems[index]

    if (item.isFulfilled) {
      return HttpResponse.json(
        { message: 'Dit wishlistitem is al vervuld.' },
        { status: 409 },
      )
    }

    let dto: WishlistRequestDto

    try {
      dto = (await request.json()) as WishlistRequestDto
    } catch {
      return HttpResponse.json(
        { message: 'Ongeldige request.' },
        { status: 400 },
      )
    }

    const validationError = validateWishlistDto(dto)

    if (validationError) {
      return HttpResponse.json(
        { message: validationError },
        { status: 400 },
      )
    }

    if (dto.gameId !== item.game.id && hasOpenOffers(item.id)) {
      return HttpResponse.json(
        { message: 'Er staan open biedingen op dit item, dus de game kan niet meer veranderen.' },
        { status: 409 },
      )
    }

    const game = games.find((game) => game.id === dto.gameId)!

    wishlistItems[index] = {
      ...item,
      game,
      priority: dto.priority,
      note: dto.note ?? undefined,
    }

    return HttpResponse.json(toDto(wishlistItems[index]))
  }),

  // DELETE: /api/wishlist/:id
  // Delete own wishlist item
  http.delete('/api/wishlist/:id', ({ request, params }) => {
    const member = getMember(request)

    if (!member) return unauthorized()

    const index = wishlistItems.findIndex(
      (item) =>
        item.id === Number(params.id) &&
        item.ownerId === member.id,
    )

    if (index === -1) {
      return HttpResponse.json(
        { message: 'Wishlist item niet gevonden.' },
        { status: 404 },
      )
    }

    const itemId = wishlistItems[index].id

    if (hasOpenOffers(itemId)) {
      return HttpResponse.json(
        { message: 'Er staan open biedingen op dit item.' },
        { status: 409 },
      )
    }

    wishlistItems.splice(index, 1)
    // De biedingen op het item verdwijnen mee
    offers.splice(0, offers.length, ...offers.filter((offer) => offer.wishlistItemId !== itemId))

    return new HttpResponse(null, { status: 204 })
  }),

  // GET: /api/wishlist/:id/can-receive-offers
  // Check whether offers are allowed
  http.get(
    '/api/wishlist/:id/can-receive-offers',
    ({ request, params }) => {
      if (!getMember(request)) return unauthorized()

      const item = wishlistItems.find(
        (item) => item.id === Number(params.id),
      )

      if (!item) {
        return HttpResponse.json(
          { message: 'Wishlist item niet gevonden.' },
          { status: 404 },
        )
      }

      if (item.isFulfilled) {
        return HttpResponse.json(
          { message: 'Dit wishlistitem accepteert geen biedingen.' },
          { status: 409 },
        )
      }

      return HttpResponse.json({
        canReceiveOffers: true,
      })
    },
  ),
]
