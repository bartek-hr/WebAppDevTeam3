// Shared domain types for GameShelf. Keep these the same as the DTOs of the backend.

export interface Member {
  id: string
  userName: string
  email: string
  isCommittee: boolean
}

// Catalogue: one game = one edition (the Dutch and English editions are two games)
export interface Game {
  id: number
  title: string
  publisher: string
  releaseYear: number
  category: string
  minPlayers: number
  maxPlayers: number
  playingTimeMinutes: number
  boxImageUrl?: string
}

// Collections and shelves
export type RecordStatus = 'NotPlayed' | 'InProgress' | 'Played'

export interface CollectionRecord {
  id: number
  ownerId: string
  game: Game
  status: RecordStatus
  plays: number
  rating?: number // only for status Played
  note?: string
}

export interface Shelf {
  id: number
  ownerId: string
  name: string
  description: string
  isPublic: boolean
  recordIds: number[]
}

// Lending
export interface Box {
  id: number
  ownerId: string
  game: Game
  condition: string
  isOnLoan: boolean // calculated by the backend: there is a loan without returnedOn
}

export type LoanRequestStatus = 'Pending' | 'Approved' | 'Rejected'

export interface LoanRequest {
  id: number
  boxId: number
  requesterId: string
  status: LoanRequestStatus
  createdOn: string // order of arrival and "requested on"
  // From the box, so the request stays readable after the box was removed from the lending list
  ownerId: string
  game: Game
  isBoxRemoved: boolean
}

export interface Loan {
  id: number
  boxId: number
  borrowerId: string
  startDate: string
  returnDate: string
  isExtended: boolean
  returnedOn?: string
  isLate: boolean // calculated by the backend, never by hand
}

// Game nights
export interface GameSession {
  id: number
  hostId: string
  title: string
  startsAt: string
  place: string
  capacity: number
  isCancelled: boolean
}

export interface Signup {
  id: number
  sessionId: number
  memberId: string
  isConfirmed: boolean
  createdAt: string
  broughtGame?: Game
}

// Wishlist and trading
export interface WishlistItem {
  id: number
  ownerId: string
  game: Game
  priority: number
  note?: string
  isFulfilled: boolean
}

export type OfferStatus = 'Open' | 'Accepted' | 'Rejected' | 'Cancelled'

export interface Offer {
  id: number
  wishlistItemId: number
  offeredById: string
  askedGame: Game
  createdOn: string
  status: OfferStatus
  isValid: boolean // calculated from the validity period
}
