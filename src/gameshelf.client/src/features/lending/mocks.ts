import { addDays } from 'date-fns'
import { http, HttpResponse, type HttpHandler } from 'msw'
import type { Box, Loan, LoanRequest, LoanRequestStatus } from '../../types'
import { getCurrentMember } from '../auth/mocks'
import { games } from '../catalogue/mocks'
import {
  boxConditionSchema,
  boxSchema,
  extendLoanSchema,
  getExtendBlockReason,
  isLoanLate,
  startLoanSchema,
  toDateString,
} from './lendingRules'

// Owner: Rayell. Mock endpoints for this feature (only active when VITE_USE_MOCKS=true).

// Stored without derived fields; the mock computes those per response.
// A removed box is kept (isRemoved), like in the backend, so requests stay readable.
type BoxRecord = Omit<Box, 'isOnLoan'> & { isRemoved?: boolean }
type LoanRequestRecord = Omit<LoanRequest, 'ownerId' | 'game' | 'isBoxRemoved'>
type LoanRecord = Omit<Loan, 'isLate'> & { requestId: number }

const daysFromToday = (days: number) => toDateString(addDays(new Date(), days))

const box = (id: number, ownerId: string, gameId: number, condition: string): BoxRecord => ({
  id,
  ownerId,
  game: games.find((game) => game.id === gameId)!,
  condition,
})

const request = (
  id: number,
  boxId: number,
  requesterId: string,
  status: LoanRequestStatus,
  createdOn: string,
): LoanRequestRecord => ({ id, boxId, requesterId, status, createdOn })

// Members and games through the ids from auth/mocks and catalogue/mocks
const seedBoxes = (): BoxRecord[] => [
  box(1, 'm4', 6, 'Kaarten gesleeved, één stickervel mist'),
  box(2, 'm2', 1, 'Compleet, doos iets ingedeukt'),
  box(3, 'm3', 2, 'Tien jaar oud, alles zit erin, hoeken met tape gerepareerd'),
  box(4, 'm1', 9, 'Als nieuw'),
  box(5, 'm5', 4, 'Prima staat'),
  box(6, 'm6', 15, 'Eén tegel vervangen door een knoop'),
  box(7, 'm2', 13, 'Compleet'),
  box(8, 'm4', 17, 'Grote doos, kaarten gesleeved'),
]

const seedLoanRequests = (): LoanRequestRecord[] => [
  request(1, 1, 'm6', 'Approved', '2019-03-01'),
  request(2, 2, 'm3', 'Pending', daysFromToday(-3)),
  request(3, 2, 'm4', 'Pending', daysFromToday(-2)),
  request(4, 2, 'm6', 'Pending', daysFromToday(-1)),
  request(5, 3, 'm2', 'Approved', daysFromToday(-12)),
  request(6, 4, 'm3', 'Approved', daysFromToday(-22)),
  request(7, 6, 'm5', 'Approved', daysFromToday(-32)),
  request(8, 7, 'm4', 'Approved', daysFromToday(-62)),
  request(9, 8, 'm2', 'Rejected', daysFromToday(-6)),
  request(10, 8, 'm1', 'Approved', daysFromToday(-4)),
]

const seedLoans = (): LoanRecord[] => [
  // The box at the cousin's: fixed dates, always stays late
  {
    id: 1,
    boxId: 1,
    borrowerId: 'm6',
    startDate: '2019-03-07',
    returnDate: '2019-04-04',
    isExtended: false,
    requestId: 1,
  },
  {
    id: 2,
    boxId: 3,
    borrowerId: 'm2',
    startDate: daysFromToday(-10),
    returnDate: daysFromToday(4),
    isExtended: false,
    requestId: 5,
  },
  {
    id: 3,
    boxId: 4,
    borrowerId: 'm3',
    startDate: daysFromToday(-20),
    returnDate: daysFromToday(5),
    isExtended: true,
    requestId: 6,
  },
  {
    id: 4,
    boxId: 6,
    borrowerId: 'm5',
    startDate: daysFromToday(-30),
    returnDate: daysFromToday(-2),
    isExtended: false,
    requestId: 7,
  },
  {
    id: 5,
    boxId: 7,
    borrowerId: 'm4',
    startDate: daysFromToday(-60),
    returnDate: daysFromToday(-35),
    isExtended: false,
    returnedOn: daysFromToday(-36),
    requestId: 8,
  },
]

// Mock data for the lending list, other features may reuse the ids
export const boxes = seedBoxes()
export const loanRequests = seedLoanRequests()
export const loans = seedLoans()

// Resets the mock data to its initial state (for tests); the arrays themselves stay the same
export function resetLendingMocks() {
  boxes.splice(0, boxes.length, ...seedBoxes())
  loanRequests.splice(0, loanRequests.length, ...seedLoanRequests())
  loans.splice(0, loans.length, ...seedLoans())
}

const isBoxOnLoan = (boxId: number) =>
  loans.some((loan) => loan.boxId === boxId && !loan.returnedOn)

export function toBoxDto({ isRemoved: _isRemoved, ...box }: BoxRecord): Box {
  return { ...box, isOnLoan: isBoxOnLoan(box.id) }
}

// A box that is (still) on the lending list
const findListedBox = (id: number) => boxes.find((b) => b.id === id && !b.isRemoved)

// With the game and owner of the box, even when it was removed from the list; undefined when the box does not exist
function toLoanRequestDto(loanRequest: LoanRequestRecord): LoanRequest | undefined {
  const box = boxes.find((b) => b.id === loanRequest.boxId)
  if (!box) return undefined
  return { ...loanRequest, ownerId: box.ownerId, game: box.game, isBoxRemoved: !!box.isRemoved }
}

export function toLoanDto({ requestId: _requestId, ...loan }: LoanRecord): Loan {
  return { ...loan, isLate: isLoanLate(loan) }
}

const boxNotFound = () =>
  HttpResponse.json({ message: 'Deze doos staat niet op de uitleenlijst.' }, { status: 404 })

// Only the owner may change or remove their box, and not while it is on loan
function refuseBoxChange(box: BoxRecord, memberId: string, onLoanMessage: string) {
  if (box.ownerId !== memberId) {
    return HttpResponse.json(
      { message: 'Je kunt alleen je eigen dozen aanpassen.' },
      { status: 403 },
    )
  }
  if (isBoxOnLoan(box.id)) {
    return HttpResponse.json({ message: onLoanMessage }, { status: 409 })
  }
}

const hasLoan = (requestId: number) => loans.some((loan) => loan.requestId === requestId)

// Approved, but the box has not been handed over at a club night yet
const isAwaitingLoan = (loanRequest: LoanRequestRecord) =>
  loanRequest.status === 'Approved' && !hasLoan(loanRequest.id)

const requestNotFound = () =>
  HttpResponse.json({ message: 'Deze aanvraag bestaat niet.' }, { status: 404 })

const alreadyDecided = () =>
  HttpResponse.json({ message: 'Over deze aanvraag is al beslist.' }, { status: 409 })

// Only the owner of the box decides on a request, and only while the box is on the list
function refuseDecision(loanRequest: LoanRequestRecord, memberId: string) {
  const box = boxes.find((b) => b.id === loanRequest.boxId)
  if (box?.ownerId !== memberId) {
    return HttpResponse.json(
      { message: 'Alleen de eigenaar van de doos kan deze aanvraag goedkeuren of afwijzen.' },
      { status: 403 },
    )
  }
  if (box.isRemoved) return boxNotFound()
}

interface StartLoanBody {
  requestId: number
  returnDate: string
}

const loanNotFound = () =>
  HttpResponse.json({ message: 'Deze lening bestaat niet.' }, { status: 404 })

const ownerOf = (boxId: number) => boxes.find((b) => b.id === boxId)?.ownerId

export const lendingHandlers: HttpHandler[] = [
  http.get('/api/boxes', ({ request }) => {
    if (!getCurrentMember(request)) {
      return HttpResponse.json(
        { message: 'Log in om de uitleenlijst te bekijken.' },
        { status: 401 },
      )
    }
    return HttpResponse.json(boxes.filter((b) => !b.isRemoved).map(toBoxDto))
  }),

  http.post('/api/boxes', async ({ request }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json({ message: 'Log in om een doos aan te bieden.' }, { status: 401 })
    }
    const parsed = boxSchema.safeParse(await request.json())
    if (!parsed.success) {
      return HttpResponse.json({ message: parsed.error.issues[0].message }, { status: 400 })
    }
    const game = games.find((g) => g.id === parsed.data.gameId)
    if (!game) {
      return HttpResponse.json(
        { message: 'Deze game staat niet in de catalogus.' },
        { status: 404 },
      )
    }
    // Deliberately no check on the collection: you may offer any game from the catalogue
    const created: BoxRecord = {
      id: Math.max(0, ...boxes.map((b) => b.id)) + 1,
      ownerId: me.id,
      game,
      condition: parsed.data.condition,
    }
    boxes.push(created)
    return HttpResponse.json(toBoxDto(created), { status: 201 })
  }),

  http.put('/api/boxes/:id', async ({ request, params }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json({ message: 'Log in om je doos aan te passen.' }, { status: 401 })
    }
    const box = findListedBox(Number(params.id))
    if (!box) return boxNotFound()
    const refusal = refuseBoxChange(
      box,
      me.id,
      'Deze doos is uitgeleend en kan pas worden aangepast als hij terug is.',
    )
    if (refusal) return refusal
    const parsed = boxConditionSchema.safeParse(await request.json())
    if (!parsed.success) {
      return HttpResponse.json({ message: parsed.error.issues[0].message }, { status: 400 })
    }
    box.condition = parsed.data.condition
    return HttpResponse.json(toBoxDto(box))
  }),

  http.delete('/api/boxes/:id', ({ request, params }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json(
        { message: 'Log in om je doos van de lijst te halen.' },
        { status: 401 },
      )
    }
    const box = findListedBox(Number(params.id))
    if (!box) return boxNotFound()
    const refusal = refuseBoxChange(
      box,
      me.id,
      'Deze doos is uitgeleend en kan pas van de lijst als hij terug is.',
    )
    if (refusal) return refusal
    if (loanRequests.some((r) => r.boxId === box.id && isAwaitingLoan(r))) {
      return HttpResponse.json(
        { message: 'Er is al een aanvraag goedgekeurd die nog geen lening is.' },
        { status: 409 },
      )
    }
    // Remove from the list but keep it: the requests and loans stay readable
    box.isRemoved = true
    // Pending requests can no longer go ahead, so they are rejected
    for (const loanRequest of loanRequests) {
      if (loanRequest.boxId === box.id && loanRequest.status === 'Pending') {
        loanRequest.status = 'Rejected'
      }
    }
    return new HttpResponse(null, { status: 204 })
  }),

  // Requests I made and requests for my boxes; the client divides them over the tabs
  http.get('/api/requests', ({ request }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json({ message: 'Log in om je aanvragen te bekijken.' }, { status: 401 })
    }
    const myBoxIds = new Set(boxes.filter((b) => b.ownerId === me.id).map((b) => b.id))
    return HttpResponse.json(
      loanRequests
        .filter((r) => r.requesterId === me.id || myBoxIds.has(r.boxId))
        .flatMap((r) => toLoanRequestDto(r) ?? []),
    )
  }),

  http.post('/api/boxes/:id/requests', ({ request, params }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json({ message: 'Log in om een doos aan te vragen.' }, { status: 401 })
    }
    const box = findListedBox(Number(params.id))
    if (!box) return boxNotFound()
    if (box.ownerId === me.id) {
      return HttpResponse.json(
        { message: 'Je kunt je eigen doos niet aanvragen.' },
        { status: 403 },
      )
    }
    // A box on loan can only be lent out again once it is back
    if (isBoxOnLoan(box.id)) {
      return HttpResponse.json(
        { message: 'Deze doos is uitgeleend en kan pas worden aangevraagd als hij terug is.' },
        { status: 409 },
      )
    }
    // A pending request, or an approval not yet handed over, counts as already requested
    const alreadyRequested = loanRequests.some(
      (r) =>
        r.boxId === box.id &&
        r.requesterId === me.id &&
        (r.status === 'Pending' || isAwaitingLoan(r)),
    )
    if (alreadyRequested) {
      return HttpResponse.json({ message: 'Je hebt deze doos al aangevraagd.' }, { status: 409 })
    }
    const created: LoanRequestRecord = {
      id: Math.max(0, ...loanRequests.map((r) => r.id)) + 1,
      boxId: box.id,
      requesterId: me.id,
      status: 'Pending',
      createdOn: toDateString(new Date()),
    }
    loanRequests.push(created)
    return HttpResponse.json(toLoanRequestDto(created), { status: 201 })
  }),

  http.post('/api/requests/:id/approve', ({ request, params }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json(
        { message: 'Log in om een aanvraag goed te keuren.' },
        { status: 401 },
      )
    }
    const loanRequest = loanRequests.find((r) => r.id === Number(params.id))
    if (!loanRequest) return requestNotFound()
    const refusal = refuseDecision(loanRequest, me.id)
    if (refusal) return refusal
    if (loanRequest.status !== 'Pending') return alreadyDecided()
    if (isBoxOnLoan(loanRequest.boxId)) {
      return HttpResponse.json(
        { message: 'Deze doos is uitgeleend en kan pas weer worden uitgeleend als hij terug is.' },
        { status: 409 },
      )
    }
    // One approved request at a time, otherwise two members would expect the same box
    const awaitingLoan = loanRequests.some(
      (r) => r.boxId === loanRequest.boxId && isAwaitingLoan(r),
    )
    if (awaitingLoan) {
      return HttpResponse.json(
        { message: 'Er is al een aanvraag goedgekeurd die nog geen lening is.' },
        { status: 409 },
      )
    }
    loanRequest.status = 'Approved'
    // The box goes to one member, so the other pending requests are rejected
    for (const other of loanRequests) {
      if (other.boxId === loanRequest.boxId && other.status === 'Pending') {
        other.status = 'Rejected'
      }
    }
    return HttpResponse.json(toLoanRequestDto(loanRequest))
  }),

  http.post('/api/requests/:id/reject', ({ request, params }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json({ message: 'Log in om een aanvraag af te wijzen.' }, { status: 401 })
    }
    const loanRequest = loanRequests.find((r) => r.id === Number(params.id))
    if (!loanRequest) return requestNotFound()
    const refusal = refuseDecision(loanRequest, me.id)
    if (refusal) return refusal
    if (loanRequest.status === 'Rejected') return alreadyDecided()
    // Rejecting also withdraws an approval, as long as the box has not been handed over
    if (loanRequest.status === 'Approved' && hasLoan(loanRequest.id)) {
      return HttpResponse.json(
        { message: 'Deze aanvraag is al een lening en kan niet meer worden ingetrokken.' },
        { status: 409 },
      )
    }
    loanRequest.status = 'Rejected'
    return HttpResponse.json(toLoanRequestDto(loanRequest))
  }),

  // Loans in which I lend out or borrow the box
  http.get('/api/loans', ({ request }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json({ message: 'Log in om je leningen te bekijken.' }, { status: 401 })
    }
    return HttpResponse.json(
      loans
        .filter((loan) => loan.borrowerId === me.id || ownerOf(loan.boxId) === me.id)
        .map(toLoanDto),
    )
  }),

  // All active loans for the committee, the late ones at the top
  http.get('/api/loans/active', ({ request }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json(
        { message: 'Log in om de lopende leningen te bekijken.' },
        { status: 401 },
      )
    }
    if (!me.isCommittee) {
      return HttpResponse.json(
        { message: 'Alleen het bestuur kan alle lopende leningen bekijken.' },
        { status: 403 },
      )
    }
    return HttpResponse.json(
      loans
        .filter((loan) => !loan.returnedOn)
        .map(toLoanDto)
        .sort(
          (a, b) => Number(b.isLate) - Number(a.isLate) || a.returnDate.localeCompare(b.returnDate),
        ),
    )
  }),

  // The owner starts the loan when the box is handed over on the club night
  http.post('/api/loans', async ({ request }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json({ message: 'Log in om een lening te starten.' }, { status: 401 })
    }
    const body = (await request.json()) as StartLoanBody
    const loanRequest = loanRequests.find((r) => r.id === Number(body.requestId))
    if (!loanRequest) return requestNotFound()
    const box = boxes.find((b) => b.id === loanRequest.boxId)
    if (!box || box.isRemoved) return boxNotFound()
    if (box.ownerId !== me.id) {
      return HttpResponse.json(
        { message: 'Alleen de eigenaar van de doos kan een lening starten.' },
        { status: 403 },
      )
    }
    if (loanRequest.status !== 'Approved') {
      return HttpResponse.json(
        { message: 'Een lening start alleen vanuit een goedgekeurde aanvraag.' },
        { status: 409 },
      )
    }
    if (hasLoan(loanRequest.id)) {
      return HttpResponse.json(
        { message: 'Voor deze aanvraag is de lening al gestart.' },
        { status: 409 },
      )
    }
    if (isBoxOnLoan(box.id)) {
      return HttpResponse.json(
        { message: 'Deze doos is uitgeleend en kan pas weer worden uitgeleend als hij terug is.' },
        { status: 409 },
      )
    }
    const parsed = startLoanSchema().safeParse(body)
    if (!parsed.success) {
      return HttpResponse.json({ message: parsed.error.issues[0].message }, { status: 400 })
    }
    const created: LoanRecord = {
      id: Math.max(0, ...loans.map((loan) => loan.id)) + 1,
      boxId: box.id,
      borrowerId: loanRequest.requesterId,
      startDate: toDateString(new Date()),
      returnDate: parsed.data.returnDate,
      isExtended: false,
      requestId: loanRequest.id,
    }
    loans.push(created)
    return HttpResponse.json(toLoanDto(created), { status: 201 })
  }),

  http.post('/api/loans/:id/extend', async ({ request, params }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json({ message: 'Log in om je lening te verlengen.' }, { status: 401 })
    }
    const loan = loans.find((l) => l.id === Number(params.id))
    if (!loan) return loanNotFound()
    if (loan.borrowerId !== me.id) {
      return HttpResponse.json(
        { message: 'Alleen wie de doos leent kan de lening verlengen.' },
        { status: 403 },
      )
    }
    const blockReason = getExtendBlockReason(loan)
    if (blockReason) {
      return HttpResponse.json({ message: `${blockReason}.` }, { status: 409 })
    }
    const parsed = extendLoanSchema(loan).safeParse(await request.json())
    if (!parsed.success) {
      return HttpResponse.json({ message: parsed.error.issues[0].message }, { status: 400 })
    }
    loan.returnDate = parsed.data.returnDate
    loan.isExtended = true
    return HttpResponse.json(toLoanDto(loan))
  }),

  // The owner or the committee takes the box back, after that it is available again
  http.post('/api/loans/:id/return', ({ request, params }) => {
    const me = getCurrentMember(request)
    if (!me) {
      return HttpResponse.json(
        { message: 'Log in om een teruggebrachte doos te registreren.' },
        { status: 401 },
      )
    }
    const loan = loans.find((l) => l.id === Number(params.id))
    if (!loan) return loanNotFound()
    if (ownerOf(loan.boxId) !== me.id && !me.isCommittee) {
      return HttpResponse.json(
        { message: 'Alleen de eigenaar van de doos of het bestuur kan dit registreren.' },
        { status: 403 },
      )
    }
    if (loan.returnedOn) {
      return HttpResponse.json({ message: 'Deze doos is al teruggebracht.' }, { status: 409 })
    }
    loan.returnedOn = toDateString(new Date())
    return HttpResponse.json(toLoanDto(loan))
  }),
]
