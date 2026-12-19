import { format, parseISO } from 'date-fns'
import { nl } from 'date-fns/locale'
import type { Session } from './mocks'

// E.g. 'woensdag 16 december · 19:30'; the time is missing for game nights without a start time
export function formatWhen(session: Pick<Session, 'date' | 'time'>) {
  const day = format(parseISO(session.date), 'EEEE d MMMM', { locale: nl })
  return session.time ? `${day} · ${session.time}` : day
}
