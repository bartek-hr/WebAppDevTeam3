import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../../api/client'
import type { Signup } from '../../types'
import type { Session } from './mocks'

// All keys start with 'sessions': an action that changes game nights or signups uses
// queryKey ['sessions'] to invalidate the overview, the detail and the dashboard in one go.

// All game nights; shared by the overview and the dashboard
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

// Signups of one game night in order of signing up: confirmed spots and the waiting list
export function useSignups(sessionId: number) {
  return useQuery({
    queryKey: ['sessions', sessionId, 'signups'],
    queryFn: async () => (await api.get<Signup[]>(`/sessions/${sessionId}/signups`)).data,
  })
}

// The server decides whether it becomes a confirmed spot or the waiting list
export function useSignUp() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (sessionId: number) =>
      (await api.post<Signup>(`/sessions/${sessionId}/signups`)).data,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['sessions'] }),
  })
}

// Withdraw your own signup; after that someone from the waiting list can move up
export function useCancelSignup() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (sessionId: number) => {
      await api.delete(`/sessions/${sessionId}/signups/me`)
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['sessions'] }),
  })
}
