import { addDays, format } from 'date-fns'
import { http, HttpResponse } from 'msw'
import type { HttpHandler } from 'msw'

export type Session = {
  id: number
  title: string
  date: string
  // Begintijd als 'HH:mm'; ontbreekt bij avonden uit het formulier, dat nog geen tijd vraagt
  time?: string
  location: string
  capacity: number
  registered: number
  isCancelled?: boolean
}

// Relatieve datums: de voorbeelden blijven "komend" op elke dag dat de demo draait
const daysFromToday = (days: number) => format(addDays(new Date(), days), 'yyyy-MM-dd')

// Shared mock data for all handlers
export const sessions: Session[] = [
  {
    id: 1,
    title: 'Spelavond',
    date: daysFromToday(2),
    time: '19:30',
    location: 'clubruimte',
    capacity: 10,
    registered: 0,
  },
  {
    id: 2,
    title: 'Dungeons & Dragons',
    date: daysFromToday(5),
    time: '14:00',
    location: 'thuis',
    capacity: 10,
    registered: 1,
  },
  // Een volle avond: nieuwe aanmeldingen komen op de wachtlijst
  {
    id: 3,
    title: 'Pokeravond',
    date: daysFromToday(7),
    time: '20:00',
    location: 'clubruimte',
    capacity: 10,
    registered: 10,
  },
  // Geannuleerd: het bestuur kan de clubruimte die avond niet openen
  {
    id: 4,
    title: 'Campagne-avond Gloomhaven',
    date: daysFromToday(9),
    time: '19:00',
    location: 'clubruimte',
    capacity: 4,
    registered: 3,
    isCancelled: true,
  },
  // Al geweest: hoort niet bij de komende avonden
  {
    id: 5,
    title: 'Nieuwjaarstoernooi Catan',
    date: daysFromToday(-3),
    time: '19:30',
    location: 'clubruimte',
    capacity: 8,
    registered: 8,
  },
]

export const sessionsHandlers: HttpHandler[] = [
  // GET all sessions
  http.get('/api/sessions', () => {
    return HttpResponse.json(sessions)
  }),

  // GET one session
  http.get('/api/sessions/:id', ({ params }) => {
    const session = sessions.find(
      (s) => s.id === Number(params.id),
    )

    if (!session) {
      return HttpResponse.json(
        { message: 'Session not found' },
        { status: 404 },
      )
    }

    return HttpResponse.json(session)
  }),

  // UPDATE an existing session
  http.put('/api/sessions/:id', async ({ params, request }) => {
    const id = Number(params.id)
    const index = sessions.findIndex((s) => s.id === id)

    if (index === -1) {
      return HttpResponse.json(
        { message: 'Session not found' },
        { status: 404 },
      )
    }

    let updates: Partial<Session>

    try {
      updates = (await request.json()) as Partial<Session>
    } catch {
      return HttpResponse.json(
        { message: 'Invalid request body' },
        { status: 400 },
      )
    }

    // Validate the submitted data
    if (
      typeof updates.title !== 'string' ||
      typeof updates.date !== 'string' ||
      typeof updates.location !== 'string' ||
      typeof updates.capacity !== 'number' ||
      typeof updates.registered !== 'number'
    ) {
      return HttpResponse.json(
        { message: 'Invalid session data' },
        { status: 400 },
      )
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

    return HttpResponse.json(sessions[index])
  }),

  // CREATE a new session
  http.post('/api/sessions', async ({ request }) => {
    let data: Omit<Session, 'id'>

    try {
      data = (await request.json()) as Omit<Session, 'id'>
    } catch {
      return HttpResponse.json(
        { message: 'Invalid request body' },
        { status: 400 },
      )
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
      return HttpResponse.json(
        { message: 'Invalid session data' },
        { status: 400 },
      )
    }

    const newSession: Session = {
      ...data,
      id: Math.max(0, ...sessions.map((s) => s.id)) + 1,
    }

    sessions.push(newSession)

    return HttpResponse.json(newSession, { status: 201 })
  }),
]