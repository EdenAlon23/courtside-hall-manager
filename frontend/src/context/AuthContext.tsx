import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react'
import type { AuthResponse, User } from '../models/auth'
import { setAccessToken, setRefreshHandler } from '../services/apiClient'
import { authService } from '../services/authService'

import { AuthContext, type AuthContextValue, type AuthStatus } from './authContextValue'

/**
 * Owns the session. On first load it tries a silent refresh (the HttpOnly cookie survives a page reload,
 * the in-memory access token does not). Concurrent 401s share one in-flight refresh.
 */
export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null)
  const [status, setStatus] = useState<AuthStatus>('loading')
  const inFlightRefresh = useRef<Promise<string | null> | null>(null)

  const applySession = useCallback((auth: AuthResponse) => {
    setAccessToken(auth.accessToken)
    setUser(auth.user)
    setStatus('authenticated')
    return auth.user
  }, [])

  const clearSession = useCallback(() => {
    setAccessToken(null)
    setUser(null)
    setStatus('anonymous')
  }, [])

  const refresh = useCallback(() => {
    inFlightRefresh.current ??= authService
      .refresh()
      .then((auth) => applySession(auth) && auth.accessToken)
      .catch(() => {
        clearSession()
        return null
      })
      .finally(() => {
        inFlightRefresh.current = null
      })
    return inFlightRefresh.current
  }, [applySession, clearSession])

  useEffect(() => {
    setRefreshHandler(refresh)
    void refresh()
    return () => setRefreshHandler(null)
  }, [refresh])

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      status,
      login: async (request) => applySession(await authService.login(request)),
      register: async (request) => applySession(await authService.register(request)),
      logout: async () => {
        await authService.logout().catch(() => undefined)
        clearSession()
      },
    }),
    [user, status, applySession, clearSession],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
