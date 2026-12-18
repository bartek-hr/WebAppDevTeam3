import { format } from 'date-fns'
import { loginAs } from '../../utils'
import { api } from '@/api/client'
import type { Offer, WishlistItem } from '@/types'
import { games } from '@/features/catalogue/mocks'
import { offers, resetTradingMocks } from '@/features/trading/mocks'
import { resetWishlistMocks, wishlistItems } from '@/features/wishlist/mocks'

beforeEach(() => {
  resetWishlistMocks()
  resetTradingMocks()
})

async function expectHttpError(request: Promise<unknown>, status: number) {
  try {
    await request
    expect.unreachable(`Verwachtte HTTP ${status}`)
  } catch (error) {
    const response = (error as { response?: { status: number; data?: { message?: string } } })
      .response
    expect(response?.status).toBe(status)
    return response?.data?.message
  }
}

describe('GET /api/wishlist', () => {
  test('vereist inloggen en ondersteunt memberId-filter', async () => {
    await expectHttpError(api.get('/wishlist'), 401)

    loginAs('m1')
    const all = (await api.get<WishlistItem[]>('/wishlist')).data
    expect(all).toHaveLength(6)
    expect(all[0]).toMatchObject({ id: 1, ownerId: 'm1', isFulfilled: false })

    const m2Items = (await api.get<WishlistItem[]>('/wishlist', { params: { memberId: 'm2' } }))
      .data
    expect(m2Items.map((item) => item.id)).toEqual([3, 4])
  })
})

describe('POST /api/offers/:id/accept', () => {
  test('wijst open biedingen van andere leden op hetzelfde item af', async () => {
    // Offers 1 (m2) and 2 (m3) are both open on item 1 of m1
    loginAs('m1')

    await api.post('/offers/1/accept')

    expect(offers.find((offer) => offer.id === 2)?.status).toBe('Rejected')
    const overview = (await api.get<Offer[]>('/offers')).data
    expect(overview.find((offer) => offer.id === 2)?.isValid).toBe(false)
  })

  test('weigert zonder login of door iemand anders dan de eigenaar van het verlanglijstitem', async () => {
    await expectHttpError(api.post('/offers/1/accept'), 401)

    // m2 is the bidder, not the owner of item 1 (m1)
    loginAs('m2')
    await expectHttpError(api.post('/offers/1/accept'), 403)

    // m4 is a third party
    loginAs('m4')
    await expectHttpError(api.post('/offers/1/accept'), 403)
  })

  test('weigert een verlopen bod met 409', async () => {
    loginAs('m1')
    // Offer 2 is 15 days old (expired) on item 1 of m1
    const message = await expectHttpError(api.post('/offers/2/accept'), 409)
    expect(message).toMatch(/verlopen/i)
    expect(offers.find((o) => o.id === 2)?.status).toBe('Open')
  })

  test('weigert een bod als het verlanglijstitem al vervuld is met 409', async () => {
    loginAs('m1')
    const today = format(new Date(), 'yyyy-MM-dd')
    offers.push({
      id: 99,
      wishlistItemId: 2, // item 2 of m1 is already fulfilled
      offeredById: 'm2',
      askedGame: games[10],
      createdOn: today,
      status: 'Open',
    })

    const message = await expectHttpError(api.post('/offers/99/accept'), 409)
    expect(message).toMatch(/vervuld/i)
    expect(offers.find((o) => o.id === 99)?.status).toBe('Open')
  })

  test('weigert een niet-open bod met 409 en een onbekend bod met 404', async () => {
    loginAs('m1')
    await expectHttpError(api.post('/offers/3/accept'), 409)
    await expectHttpError(api.post('/offers/9999/accept'), 404)
  })

  test('accepteert een geldig open bod, vervult het item en annuleert dubbele biedingen van dezelfde bieder', async () => {
    const today = format(new Date(), 'yyyy-MM-dd')
    offers.push({
      id: 88,
      wishlistItemId: 6, // m4 wants Wingspan (games[8]), like item 3 of m2
      offeredById: 'm1',
      askedGame: games[10],
      createdOn: today,
      status: 'Open',
    })

    loginAs('m2')
    const accepted = (await api.post<Offer>('/offers/4/accept')).data
    expect(accepted.status).toBe('Accepted')
    expect(accepted.isValid).toBe(false)
    expect(wishlistItems.find((item) => item.id === 3)?.isFulfilled).toBe(true)
    expect(offers.find((o) => o.id === 88)?.status).toBe('Cancelled')
  })
})

describe('POST /api/offers/:id/reject', () => {
  test('alleen de eigenaar van het verlanglijstitem mag een open bod afwijzen', async () => {
    await expectHttpError(api.post('/offers/1/reject'), 401)

    loginAs('m2')
    await expectHttpError(api.post('/offers/1/reject'), 403)

    loginAs('m1')
    await expectHttpError(api.post('/offers/3/reject'), 409)

    const rejected = (await api.post<Offer>('/offers/1/reject')).data
    expect(rejected.status).toBe('Rejected')
    expect(wishlistItems.find((item) => item.id === 1)?.isFulfilled).toBe(false)
  })
})

describe('POST /api/offers/:id/cancel', () => {
  test('alleen de bieder mag een open bod annuleren', async () => {
    await expectHttpError(api.post('/offers/1/cancel'), 401)

    // m1 owns the wishlist item and is not the bidder (m2)
    loginAs('m1')
    await expectHttpError(api.post('/offers/1/cancel'), 403)

    // m1 is the bidder of offer 5, but it was already rejected
    await expectHttpError(api.post('/offers/5/cancel'), 409)

    const cancelled = (await api.post<Offer>('/offers/4/cancel')).data
    expect(cancelled.status).toBe('Cancelled')
  })
})

describe('POST /api/wishlist-items/:id/offers', () => {
  test('weigert een bod op een vervuld of eigen verlanglijstitem', async () => {
    loginAs('m2')
    // Item 2 (of m1) is already fulfilled
    await expectHttpError(api.post('/wishlist-items/2/offers', { askedGameId: 11 }), 409)
    // Item 3 belongs to m2 themselves
    await expectHttpError(api.post('/wishlist-items/3/offers', { askedGameId: 11 }), 403)
    // Unknown item
    await expectHttpError(api.post('/wishlist-items/9999/offers', { askedGameId: 11 }), 404)
  })
})

describe('wishlist-items met biedingen', () => {
  test('een item met open biedingen kan niet weg en houdt zijn game', async () => {
    // Item 1 of m1 has open offers
    loginAs('m1')

    await expectHttpError(api.delete('/wishlist/1'), 409)
    await expectHttpError(api.put('/wishlist/1', { gameId: games[3].id, priority: 1 }), 409)
  })

  test('een vervuld item kan weg, met zijn geaccepteerde bod', async () => {
    // Item 2 of m1 was fulfilled by the accepted offer 3
    loginAs('m1')

    await api.delete('/wishlist/2')

    expect(offers.some((offer) => offer.wishlistItemId === 2)).toBe(false)
  })

  test('verwijderen haalt de afgesloten biedingen op het item mee weg', async () => {
    // Item 5 of m3: only closed offers
    for (const offer of offers.filter((o) => o.wishlistItemId === 5)) offer.status = 'Cancelled'
    loginAs('m3')

    await api.delete('/wishlist/5')

    expect(offers.some((offer) => offer.wishlistItemId === 5)).toBe(false)
  })
})
