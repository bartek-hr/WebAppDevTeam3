
import { http, HttpResponse, type HttpHandler } from 'msw'
import { getCurrentMember } from '../auth/mocks'
import { wishlistsPreviewItems } from './wishlistsPreviewData'
import { games } from '../catalogue/mocks'

interface WishlistItemDto {
  id: number
  ownerId: string
  ownerName: string
  gameId: number
  gameName: string
  priority: number
  note: string | null
  isFulfilled: boolean
}

interface WishlistRequestDto {
  gameId: number
  priority: number
  note?: string | null
}

// Shared mock data
export const wishlistItems: WishlistItemDto[] =
  wishlistsPreviewItems.map((item) => ({
    id: item.id,
    ownerId: item.ownerId,
    ownerName: item.ownerId,
    gameId: item.game.id,
    gameName: item.game.title,
    priority: item.priority,
    note: item.note ?? null,
    isFulfilled: item.isFulfilled,
  }))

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

    return HttpResponse.json(result)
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
        (item) => item.gameId === Number(gameId),
      )
    }

    if (memberId) {
      result = result.filter(
        (item) => item.ownerId === memberId,
      )
    }

    return HttpResponse.json(result)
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

    return HttpResponse.json(item)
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

    const newItem: WishlistItemDto = {
      id: Math.max(0, ...wishlistItems.map((item) => item.id)) + 1,
      ownerId: member.id,
      ownerName: member.userName ?? member.id,
      gameId: dto.gameId,
      gameName: game.title,
      priority: dto.priority,
      note: dto.note ?? null,
      isFulfilled: false,
    }

    wishlistItems.push(newItem)

    return HttpResponse.json(newItem, { status: 201 })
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
        { status: 400 },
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

    const game = games.find((game) => game.id === dto.gameId)!

    wishlistItems[index] = {
      ...item,
      gameId: dto.gameId,
      gameName: game.title,
      priority: dto.priority,
      note: dto.note ?? null,
    }

    return HttpResponse.json(wishlistItems[index])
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

    wishlistItems.splice(index, 1)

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

      if (!item || item.isFulfilled) {
        return HttpResponse.json(
          { message: 'Dit wishlistitem accepteert geen biedingen.' },
          { status: 400 },
        )
      }

      return HttpResponse.json({
        canReceiveOffers: true,
      })
    },
  ),
]