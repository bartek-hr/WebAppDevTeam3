import { useQuery } from '@tanstack/react-query'
import { api } from '../../api/client'
import type { Signup } from '../../types'
import type { Session } from './mocks'

// Alle sleutels beginnen met 'sessions': een actie die avonden of aanmeldingen wijzigt maakt
// met queryKey ['sessions'] het overzicht, het detail en het dashboard in één keer ongeldig.

// Alle spelavonden; gedeeld door het overzicht en het dashboard
export function useSessions() {
  return useQuery({
    queryKey: ['sessions'],
    queryFn: async () => (await api.get<Session[]>('/sessions')).data,
  })
}

export function useSession(id: number) {
  return useQuery({
    queryKey: ['sessions', id],
    queryFn: async () => (await api.get<Session>(`/sessions/${id}`)).data,
  })
}

// Aanmeldingen van één avond op volgorde van aanmelden: bevestigde plekken en de wachtlijst
export function useSignups(sessionId: number) {
  return useQuery({
    queryKey: ['sessions', sessionId, 'signups'],
    queryFn: async () => (await api.get<Signup[]>(`/sessions/${sessionId}/signups`)).data,
  })
}
