import { addDays, format, subHours } from 'date-fns'
import { http, HttpResponse } from 'msw'
import type { HttpHandler } from 'msw'
import type { Signup } from '../../types'
import { getCurrentMember } from '../auth/mocks'

export type Session = {
  id: number
  title: string
  date: string
  // Begintijd als 'HH:mm'; ontbreekt bij avonden uit het formulier, dat nog geen tijd vraagt
  time?: string
  location: string
  capacity: number
  // Aantal bevestigde plekken; berekend uit de aanmeldingen, nooit met de hand bijgehouden
  registered: number
  isCancelled?: boolean
}

// Wat de backend opslaat: registered wordt per response berekend
type SessionRecord = Omit<Session, 'registered'>

// Relatieve datums: de voorbeelden blijven "komend" op elke dag dat de demo draait
const daysFromToday = (days: number) => format(addDays(new Date(), days), 'yyyy-MM-dd')

const seedSessions = (): SessionRecord[] => [
  {
    id: 1,
    title: 'Spelavond',
    date: daysFromToday(2),
    time: '19:30',
    location: 'clubruimte',
    capacity: 10,
  },
  {
    id: 2,
    title: 'Dungeons & Dragons',
    date: daysFromToday(5),
    time: '14:00',
    location: 'thuis',
    capacity: 10,
  },
  // Een volle avond met een wachtlijst
  {
    id: 3,
    title: 'Pokeravond',
    date: daysFromToday(7),
    time: '20:00',
    location: 'clubruimte',
    capacity: 4,
  },
  // Geannuleerd: het bestuur kan de clubruimte die avond niet openen
  {
    id: 4,
    title: 'Campagne-avond Gloomhaven',
    date: daysFromToday(9),
    time: '19:00',
    location: 'clubruimte',
    capacity: 4,
    isCancelled: true,
  },
  // Al geweest: hoort niet bij de komende avonden
  {
    id: 5,
    title: 'Nieuwjaarstoernooi Catan',
    date: daysFromToday(-3),
    time: '19:30',
    location: 'clubruimte',
    capacity: 4,
  },
]

// createdAt bepaalt de volgorde: wie zich het eerst aanmeldde staat vooraan
const signup = (
  id: number,
  sessionId: number,
  memberId: string,
  isConfirmed: boolean,
  hoursAgo: number,
): Signup => ({
  id,
  sessionId,
  memberId,
  isConfirmed,
  createdAt: subHours(new Date(), hoursAgo).toISOString(),
})

// Leden via de id's uit auth/mocks
const seedSignups = (): Signup[] => [
  signup(1, 2, 'm1', true, 30),
  // Pokeravond: vier plekken bezet, milan en daan wachten in die volgorde
  signup(2, 3, 'm3', true, 50),
  signup(3, 3, 'm4', true, 48),
  signup(4, 3, 'm5', true, 40),
  signup(5, 3, 'm1', true, 36),
  signup(6, 3, 'm6', false, 20),
  signup(7, 3, 'm2', false, 6),
  signup(8, 4, 'm2', true, 70),
  signup(9, 4, 'm3', true, 60),
  signup(10, 4, 'm4', true, 55),
  signup(11, 5, 'm1', true, 200),
  signup(12, 5, 'm2', true, 190),
  signup(13, 5, 'm3', true, 180),
  signup(14, 5, 'm4', true, 170),
]

// Shared mock data for all handlers
export const sessions: SessionRecord[] = seedSessions()
export const signups: Signup[] = seedSignups()

// Zet de nep-data terug naar de beginstand (voor tests); de arrays zelf blijven dezelfde
export function resetSessionMocks() {
  sessions.splice(0, sessions.length, ...seedSessions())
  signups.splice(0, signups.length, ...seedSignups())
}

const toSessionDto = (session: SessionRecord): Session => ({
  ...session,
  registered: signups.filter((s) => s.sessionId === session.id && s.isConfirmed).length,
})

export const sessionsHandlers: HttpHandler[] = [
  // GET de aanmeldingen van een avond, op volgorde van aanmelden
  http.get('/api/sessions/:id/signups', ({ params }) => {
    const sessionId = Number(params.id)
    if (!sessions.some((s) => s.id === sessionId)) {
      return HttpResponse.json({ message: 'Deze spelavond bestaat niet.' }, { status: 404 })
    }
    return HttpResponse.json(
      signups
        .filter((s) => s.sessionId === sessionId)
        .sort((a, b) => a.createdAt.localeCompare(b.createdAt) || a.id - b.id),
    )
  }),

  // Aanmelden: een bevestigde plek zolang er plekken vrij zijn, anders achteraan op de wachtlijst
  http.post('/api/sessions/:id/signups', ({ request, params }) => {
    const me = getCurrentMember(request)
    if (!me) return HttpResponse.json({ message: 'Log in om je aan te melden.' }, { status: 401 })
    const session = sessions.find((s) => s.id === Number(params.id))
    if (!session) {
      return HttpResponse.json({ message: 'Deze spelavond bestaat niet.' }, { status: 404 })
    }
    if (session.isCancelled) {
      return HttpResponse.json(
        { message: 'Deze spelavond is geannuleerd, aanmelden kan niet meer.' },
        { status: 409 },
      )
    }
    if (signups.some((s) => s.sessionId === session.id && s.memberId === me.id)) {
      return HttpResponse.json(
        { message: 'Je bent al aangemeld voor deze spelavond.' },
        { status: 409 },
      )
    }
    const created: Signup = {
      id: Math.max(0, ...signups.map((s) => s.id)) + 1,
      sessionId: session.id,
      memberId: me.id,
      isConfirmed: toSessionDto(session).registered < session.capacity,
      createdAt: new Date().toISOString(),
    }
    signups.push(created)
    return HttpResponse.json(created, { status: 201 })
  }),

  // Afmelden: een vrijgekomen plek gaat naar wie het langst op de wachtlijst staat
  http.delete('/api/sessions/:id/signups/me', ({ request, params }) => {
    const me = getCurrentMember(request)
    if (!me) return HttpResponse.json({ message: 'Log in om je af te melden.' }, { status: 401 })
    const sessionId = Number(params.id)
    const index = signups.findIndex((s) => s.sessionId === sessionId && s.memberId === me.id)
    if (index === -1) {
      return HttpResponse.json(
        { message: 'Je bent niet aangemeld voor deze spelavond.' },
        { status: 404 },
      )
    }
    const [removed] = signups.splice(index, 1)
    if (removed.isConfirmed) {
      const firstWaiting = signups
        .filter((s) => s.sessionId === sessionId && !s.isConfirmed)
        .sort((a, b) => a.createdAt.localeCompare(b.createdAt) || a.id - b.id)[0]
      if (firstWaiting) firstWaiting.isConfirmed = true
    }
    return new HttpResponse(null, { status: 204 })
  }),

  // GET all sessions
  http.get('/api/sessions', () => {
    return HttpResponse.json(sessions.map(toSessionDto))
  }),

  // GET one session
  http.get('/api/sessions/:id', ({ params }) => {
    const session = sessions.find((s) => s.id === Number(params.id))

    if (!session) {
      return HttpResponse.json({ message: 'Session not found' }, { status: 404 })
    }

    return HttpResponse.json(toSessionDto(session))
  }),

  // UPDATE an existing session
  http.put('/api/sessions/:id', async ({ params, request }) => {
    const id = Number(params.id)
    const index = sessions.findIndex((s) => s.id === id)

    if (index === -1) {
      return HttpResponse.json({ message: 'Session not found' }, { status: 404 })
    }

    let updates: Partial<Session>

    try {
      updates = (await request.json()) as Partial<Session>
    } catch {
      return HttpResponse.json({ message: 'Invalid request body' }, { status: 400 })
    }

    // Validate the submitted data
    if (
      typeof updates.title !== 'string' ||
      typeof updates.date !== 'string' ||
      typeof updates.location !== 'string' ||
      typeof updates.capacity !== 'number' ||
      typeof updates.registered !== 'number'
    ) {
      return HttpResponse.json({ message: 'Invalid session data' }, { status: 400 })
    }

    if (
      !updates.title.trim() ||
      !updates.location.trim() ||
      !Number.isFinite(updates.capacity) ||
      !Number.isFinite(updates.registered) ||
      updates.capacity < 1 ||
      updates.registered < 0 ||
      updates.registered > updates.capacity
    ) {
      return HttpResponse.json(
        { message: 'Please check the session details and capacity' },
        { status: 400 },
      )
    }

    // Update the shared array
    sessions[index] = {
      ...sessions[index],
      ...updates,
      id,
    }

    return HttpResponse.json(toSessionDto(sessions[index]))
  }),

  // CREATE a new session
  http.post('/api/sessions', async ({ request }) => {
    let data: Omit<Session, 'id'>

    try {
      data = (await request.json()) as Omit<Session, 'id'>
    } catch {
      return HttpResponse.json({ message: 'Invalid request body' }, { status: 400 })
    }

    if (
      typeof data.title !== 'string' ||
      typeof data.date !== 'string' ||
      typeof data.location !== 'string' ||
      typeof data.capacity !== 'number' ||
      typeof data.registered !== 'number' ||
      !data.title.trim() ||
      !data.location.trim() ||
      !Number.isFinite(data.capacity) ||
      !Number.isFinite(data.registered) ||
      data.capacity < 1 ||
      data.registered < 0 ||
      data.registered > data.capacity
    ) {
      return HttpResponse.json({ message: 'Invalid session data' }, { status: 400 })
    }

    const newSession: Session = {
      ...data,
      id: Math.max(0, ...sessions.map((s) => s.id)) + 1,
    }

    sessions.push(newSession)

    return HttpResponse.json(toSessionDto(newSession), { status: 201 })
  }),
]
