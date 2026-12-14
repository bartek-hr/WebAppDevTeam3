import { useQuery } from '@tanstack/react-query'
import { api } from '../../api/client'
import type { Session } from './mocks'

// Alle spelavonden; gedeeld door het overzicht en het dashboard. Acties die avonden wijzigen
// (aanmelden, plannen, annuleren) maken de lijst ongeldig met queryKey ['sessions'].
export function useSessions() {
  return useQuery({
    queryKey: ['sessions'],
    queryFn: async () => (await api.get<Session[]>('/sessions')).data,
  })
}
