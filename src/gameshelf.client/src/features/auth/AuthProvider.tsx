import { useQueryClient } from '@tanstack/react-query'
import { isAxiosError } from 'axios'
import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { api, TOKEN_KEY } from '../../api/client'
import type { Member } from '../../types'
import { AuthContext, type LoginInput, type RegisterInput } from './authContext'

interface AuthResponse {
  token: string
  member: Member
}

export default function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()
  const [member, setMember] = useState<Member | null>(null)
  const [isLoading, setIsLoading] = useState(() => localStorage.getItem(TOKEN_KEY) !== null)

  // Restore the session with the token from an earlier visit
  useEffect(() => {
    if (!localStorage.getItem(TOKEN_KEY)) return
    let cancelled = false
    api
      .get<Member>('/auth/me')
      .then(({ data }) => {
        if (!cancelled) setMember(data)
      })
      .catch(() => {
        if (!cancelled) localStorage.removeItem(TOKEN_KEY)
      })
      .finally(() => {
        if (!cancelled) setIsLoading(false)
      })
    return () => {
      cancelled = true
    }
  }, [])

  const startSession = useCallback(
    ({ token, member }: AuthResponse) => {
      localStorage.setItem(TOKEN_KEY, token)
      setMember(member)
      // Throw away the data of a previous member and fetch it again with the new token
      void queryClient.resetQueries()
    },
    [queryClient],
  )

  const login = useCallback(
    async (input: LoginInput) =>
      startSession((await api.post<AuthResponse>('/auth/login', input)).data),
    [startSession],
  )

  const registerAccount = useCallback(
    async (input: RegisterInput) =>
      startSession((await api.post<AuthResponse>('/auth/register', input)).data),
    [startSession],
  )

  const logout = useCallback(() => {
    localStorage.removeItem(TOKEN_KEY)
    setMember(null)
    queryClient.clear()
  }, [queryClient])

  // Session expired: log out, after which ProtectedRoute redirects to /login. A late answer to a
  // request with an older token must not log out the member who is logged in now.
  useEffect(() => {
    const id = api.interceptors.response.use(undefined, (error: unknown) => {
      if (
        isAxiosError(error) &&
        error.response?.status === 401 &&
        error.config?.headers.Authorization === `Bearer ${localStorage.getItem(TOKEN_KEY)}`
      ) {
        logout()
      }
      return Promise.reject(error)
    })
    return () => api.interceptors.response.eject(id)
  }, [logout])

  const value = useMemo(
    () => ({
      member,
      isCommittee: member?.isCommittee ?? false,
      isLoading,
      login,
      registerAccount,
      logout,
    }),
    [member, isLoading, login, registerAccount, logout],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
