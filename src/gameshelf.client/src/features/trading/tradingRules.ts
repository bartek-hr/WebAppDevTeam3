import { addDays, isAfter, parseISO, startOfDay } from 'date-fns'
import { z } from 'zod'
import type { Offer } from '../../types'

// A constant until the backend provides it
export const OFFER_VALIDITY_DAYS = 14

// Last day on which the offer can still be accepted
export function offerValidUntil(createdOn: string) {
  return addDays(parseISO(createdOn), OFFER_VALIDITY_DAYS)
}

export function isOfferValid(offer: Pick<Offer, 'status' | 'createdOn'>, today = new Date()) {
  return offer.status === 'Open' && !isAfter(startOfDay(today), offerValidUntil(offer.createdOn))
}

// Validation of an offer, shared by the form and the mock API
export const offerSchema = z.object({
  askedGameId: z
    .number({ error: 'Kies de game die je terugvraagt' })
    .int('Kies de game die je terugvraagt')
    .positive('Kies de game die je terugvraagt'),
})

export type NewOffer = z.infer<typeof offerSchema>
