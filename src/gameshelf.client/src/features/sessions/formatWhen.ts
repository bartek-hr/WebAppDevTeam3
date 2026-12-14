import { format, parseISO } from 'date-fns'
import { nl } from 'date-fns/locale'
import type { Session } from './mocks'

// Bijv. 'woensdag 16 december · 19:30'; de tijd ontbreekt bij avonden zonder begintijd
export function formatWhen(session: Pick<Session, 'date' | 'time'>) {
  const day = format(parseISO(session.date), 'EEEE d MMMM', { locale: nl })
  return session.time ? `${day} · ${session.time}` : day
}
