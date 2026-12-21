import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react'
import type { AuthResponse, User } from '../models/auth'
import { setAccessToken, setRefreshHandler } from '../services/apiClient'
import { authService } from '../services/authService'
import { privacyService } from '../services/privacyService'
import { hasSessionHint, setSessionHint } from '../utils/sessionHint'

import { AuthContext, type AuthContextValue, type AuthStatus } from './authContextValue'

/**
 * Owns the session. On first load (when a session hint says one may exist) it tries a silent refresh (the HttpOnly cookie survives a page reload,
 * the in-memory access token does not). Concurrent 401s share one in-flight refresh.
 */
export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null)
  const [status, setStatus] = useState<AuthStatus>(() => (hasSessionHint() ? 'loading' : 'anonymous'))
  const inFlightRefresh = useRef<Promise<string | null> | null>(null)

  const applySession = useCallback((auth: AuthResponse) => {
    setAccessToken(auth.accessToken)
    setUser(auth.user)
    setStatus('authenticated')
    setSessionHint(true)
    return auth.user
  }, [])

  const clearSession = useCallback(() => {
    setAccessToken(null)
    setUser(null)
    setStatus('anonymous')
    setSessionHint(false)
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
    // Only visitors who logged in before can have a refresh cookie; everyone else starts anonymous with no request.
    if (hasSessionHint()) void refresh()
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
      updateProfile: async (request) => {
        const updated = await authService.updateMe(request)
        setUser(updated)
        return updated
      },
      changePassword: async (request) => applySession(await authService.changePassword(request)),
      deleteAccount: async (request) => {
        await privacyService.deleteAccount(request)
        clearSession()
      },
    }),
    [user, status, applySession, clearSession],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
