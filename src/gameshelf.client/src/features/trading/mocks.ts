import { format, subDays } from 'date-fns'
import { http, HttpResponse, type HttpHandler } from 'msw'
import type { Offer } from '../../types'
import { getCurrentMember, members } from '../auth/mocks'
import { games } from '../catalogue/mocks'
import { wishlistItems } from '../wishlist/mocks'
import { isOfferValid, offerSchema } from './tradingRules'

// Eigenaar: Rayell. Nep-endpoints voor deze feature (alleen actief als VITE_USE_MOCKS=true).

// Wat de backend opslaat: isValid wordt per response berekend
type OfferRecord = Omit<Offer, 'isValid'>

// Relatieve datums houden geldige en verlopen voorbeelden bruikbaar in de demo.
const seedOffers = (): OfferRecord[] => {
  const date = (daysAgo: number) => format(subDays(new Date(), daysAgo), 'yyyy-MM-dd')
  return [
    {
      id: 1,
      wishlistItemId: 1,
      offeredById: 'm2',
      askedGame: games[14],
      createdOn: date(1),
      status: 'Open',
    },
    {
      id: 2,
      wishlistItemId: 1,
      offeredById: 'm3',
      askedGame: games[2],
      createdOn: date(15),
      status: 'Open',
    },
    {
      id: 3,
      wishlistItemId: 2,
      offeredById: 'm4',
      askedGame: games[10],
      createdOn: date(5),
      status: 'Accepted',
    },
    {
      id: 4,
      wishlistItemId: 3,
      offeredById: 'm1',
      askedGame: games[11],
      createdOn: date(2),
      status: 'Open',
    },
    {
      id: 5,
      wishlistItemId: 5,
      offeredById: 'm1',
      askedGame: games[12],
      createdOn: date(7),
      status: 'Rejected',
    },
    {
      id: 6,
      wishlistItemId: 3,
      offeredById: 'm1',
      askedGame: games[13],
      createdOn: date(4),
      status: 'Cancelled',
    },
    // Een bod waar m1 niet bij betrokken is, voor de afscherming van het overzicht.
    {
      id: 7,
      wishlistItemId: 5,
      offeredById: 'm4',
      askedGame: games[10],
      createdOn: date(3),
      status: 'Open',
    },
  ]
}

export const offers: OfferRecord[] = seedOffers()

// Zet de biedingen terug naar de seed, zodat tests niet van elkaars volgorde afhangen
export function resetTradingMocks() {
  offers.splice(0, offers.length, ...seedOffers())
}

// Net als de backend: een bod op een vervuld item is niet meer geldig
const toOfferDto = (offer: OfferRecord): Offer => {
  const wishlistItem = wishlistItems.find((item) => item.id === offer.wishlistItemId)
  return { ...offer, isValid: isOfferValid(offer) && !wishlistItem?.isFulfilled }
}

const offerNotFound = () => HttpResponse.json({ message: 'Dit bod bestaat niet.' }, { status: 404 })

const wishlistItemNotFound = () =>
  HttpResponse.json({ message: 'Dit verlanglijstitem bestaat niet.' }, { status: 404 })

export const tradingHandlers: HttpHandler[] = [
  http.get('/api/offers', ({ request }) => {
    const me = getCurrentMember(request)
    if (!me) return HttpResponse.json({ message: 'Niet ingelogd' }, { status: 401 })

    const overview = offers.flatMap((offer) => {
      const wishlistItem = wishlistItems.find((item) => item.id === offer.wishlistItemId)
      if (!wishlistItem || (wishlistItem.ownerId !== me.id && offer.offeredById !== me.id))
        return []
      const owner = members.find((member) => member.id === wishlistItem.ownerId)
      const offeredBy = members.find((member) => member.id === offer.offeredById)
      if (!owner || !offeredBy) return []
      return [{ ...toOfferDto(offer), wishlistItem: { ...wishlistItem }, owner, offeredBy }]
    })
    overview.sort((a, b) => b.createdOn.localeCompare(a.createdOn) || b.id - a.id)
    return HttpResponse.json(overview)
  }),

  http.post('/api/wishlist-items/:id/offers', async ({ request, params }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json({ message: 'Log in om een bod te doen.' }, { status: 401 })
    }
    const wishlistItem = wishlistItems.find((item) => item.id === Number(params.id))
    if (!wishlistItem) {
      return wishlistItemNotFound()
    }
    if (wishlistItem.ownerId === me.id) {
      return HttpResponse.json(
        { message: 'Je kunt geen bod doen op je eigen verlanglijstitem.' },
        { status: 403 },
      )
    }
    if (wishlistItem.isFulfilled) {
      return HttpResponse.json(
        { message: 'Dit item is al vervuld en neemt geen biedingen meer aan.' },
        { status: 409 },
      )
    }
    const parsed = offerSchema.safeParse(await request.json())
    if (!parsed.success) {
      return HttpResponse.json({ message: parsed.error.issues[0].message }, { status: 400 })
    }
    const askedGame = games.find((game) => game.id === parsed.data.askedGameId)
    if (!askedGame) {
      return HttpResponse.json(
        { message: 'Deze game staat niet in de catalogus.' },
        { status: 404 },
      )
    }
    // Of de bieder de game bezit controleren we bewust niet: de club werkt op vertrouwen
    const created: OfferRecord = {
      id: Math.max(0, ...offers.map((offer) => offer.id)) + 1,
      wishlistItemId: wishlistItem.id,
      offeredById: me.id,
      askedGame,
      createdOn: format(new Date(), 'yyyy-MM-dd'),
      status: 'Open',
    }
    offers.push(created)
    return HttpResponse.json(toOfferDto(created), { status: 201 })
  }),

  http.post('/api/offers/:id/accept', ({ request, params }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json({ message: 'Log in om een bod te accepteren.' }, { status: 401 })
    }
    const offer = offers.find((o) => o.id === Number(params.id))
    if (!offer) return offerNotFound()

    const wishlistItem = wishlistItems.find((item) => item.id === offer.wishlistItemId)
    if (!wishlistItem) return wishlistItemNotFound()

    if (wishlistItem.ownerId !== me.id) {
      return HttpResponse.json(
        { message: 'Alleen de eigenaar van het verlanglijstitem kan een bod accepteren.' },
        { status: 403 },
      )
    }
    if (offer.status !== 'Open') {
      return HttpResponse.json(
        { message: 'Alleen een open bod kan worden geaccepteerd.' },
        { status: 409 },
      )
    }
    if (wishlistItem.isFulfilled) {
      return HttpResponse.json(
        { message: 'Dit verlanglijstitem is al vervuld.' },
        { status: 409 },
      )
    }
    if (!isOfferValid(offer)) {
      return HttpResponse.json(
        { message: 'Een verlopen bod kan niet worden geaccepteerd.' },
        { status: 409 },
      )
    }

    offer.status = 'Accepted'
    wishlistItem.isFulfilled = true

    for (const other of offers) {
      if (other.id === offer.id || other.status !== 'Open') continue
      // Andere open biedingen van dezelfde bieder voor dezelfde gewenste game worden geannuleerd
      if (other.offeredById === offer.offeredById) {
        const otherItem = wishlistItems.find((item) => item.id === other.wishlistItemId)
        if (otherItem && otherItem.game.id === wishlistItem.game.id) {
          other.status = 'Cancelled'
        }
      } else if (other.wishlistItemId === offer.wishlistItemId) {
        // Het item is vervuld, dus open biedingen van andere leden erop worden afgewezen
        other.status = 'Rejected'
      }
    }

    return HttpResponse.json(toOfferDto(offer))
  }),

  http.post('/api/offers/:id/reject', ({ request, params }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json({ message: 'Log in om een bod af te wijzen.' }, { status: 401 })
    }
    const offer = offers.find((o) => o.id === Number(params.id))
    if (!offer) return offerNotFound()

    const wishlistItem = wishlistItems.find((item) => item.id === offer.wishlistItemId)
    if (!wishlistItem) return wishlistItemNotFound()

    if (wishlistItem.ownerId !== me.id) {
      return HttpResponse.json(
        { message: 'Alleen de eigenaar van het verlanglijstitem kan een bod afwijzen.' },
        { status: 403 },
      )
    }
    if (offer.status !== 'Open') {
      return HttpResponse.json(
        { message: 'Alleen een open bod kan worden afgewezen.' },
        { status: 409 },
      )
    }

    offer.status = 'Rejected'
    return HttpResponse.json(toOfferDto(offer))
  }),

  http.post('/api/offers/:id/cancel', ({ request, params }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json({ message: 'Log in om een bod te annuleren.' }, { status: 401 })
    }
    const offer = offers.find((o) => o.id === Number(params.id))
    if (!offer) return offerNotFound()

    if (offer.offeredById !== me.id) {
      return HttpResponse.json(
        { message: 'Alleen de bieder kan dit bod annuleren.' },
        { status: 403 },
      )
    }
    if (offer.status !== 'Open') {
      return HttpResponse.json(
        { message: 'Alleen een open bod kan worden geannuleerd.' },
        { status: 409 },
      )
    }

    offer.status = 'Cancelled'
    return HttpResponse.json(toOfferDto(offer))
  }),
]
