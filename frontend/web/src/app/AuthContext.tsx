import {
  type ReactNode,
  useCallback,
  useEffect,
  useMemo,
  useState,
} from 'react'
import { useQueryClient } from '@tanstack/react-query'
import {
  checkPlatformAdminAccess,
  getCurrentUser,
  getMyInstitutions,
  loginRequest,
  logoutRequest,
} from '@/features/auth/api'
import type {
  CurrentUserResponse,
  LoginRequest,
  MyInstitutionMembership,
} from '@/features/auth/types'
import {
  clearStoredTokens,
  getStoredTokens,
  setStoredTokens,
  subscribeToTokenChanges,
} from '@/shared/api'
import { getRoleLabel } from '@/shared/utils/enums'
import { AuthContext, type AuthStatus } from './authContextValue'

function derivePrimaryRoleLabel(
  isPlatformAdmin: boolean,
  memberships: readonly MyInstitutionMembership[],
): string {
  if (isPlatformAdmin) {
    return getRoleLabel('PLATFORM_ADMIN')
  }
  const firstRole = memberships[0]?.role
  return firstRole ? getRoleLabel(firstRole) : 'משתמש'
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()
  const [status, setStatus] = useState<AuthStatus>(() =>
    getStoredTokens() ? 'loading' : 'unauthenticated',
  )
  const [user, setUser] = useState<CurrentUserResponse | null>(null)
  const [memberships, setMemberships] = useState<MyInstitutionMembership[]>([])
  const [isPlatformAdmin, setIsPlatformAdmin] = useState(false)

  const resetSessionState = useCallback(() => {
    setUser(null)
    setMemberships([])
    setIsPlatformAdmin(false)
    setStatus('unauthenticated')
  }, [])

  const fetchSessionPayload = useCallback(async () => {
    const [currentUser, myInstitutions, hasPlatformAdmin] = await Promise.all([
      getCurrentUser(),
      getMyInstitutions(),
      checkPlatformAdminAccess(),
    ])
    return {
      currentUser,
      institutions: myInstitutions.institutions,
      hasPlatformAdmin,
    }
  }, [])

  useEffect(() => {
    if (!getStoredTokens()) {
      return
    }

    let cancelled = false
    void fetchSessionPayload()
      .then((payload) => {
        if (cancelled) return
        setUser(payload.currentUser)
        setMemberships(payload.institutions)
        setIsPlatformAdmin(payload.hasPlatformAdmin)
        setStatus('authenticated')
      })
      .catch(() => {
        if (cancelled) return
        clearStoredTokens()
        resetSessionState()
      })

    return () => {
      cancelled = true
    }
  }, [fetchSessionPayload, resetSessionState])

  useEffect(() => {
    return subscribeToTokenChanges((tokens) => {
      if (!tokens) {
        queryClient.clear()
        resetSessionState()
      }
    })
  }, [queryClient, resetSessionState])

  const login = useCallback(
    async (credentials: LoginRequest): Promise<boolean> => {
      const tokens = await loginRequest(credentials)
      setStoredTokens(tokens)
      setStatus('loading')
      const payload = await fetchSessionPayload()
      setUser(payload.currentUser)
      setMemberships(payload.institutions)
      setIsPlatformAdmin(payload.hasPlatformAdmin)
      setStatus('authenticated')
      return payload.hasPlatformAdmin
    },
    [fetchSessionPayload],
  )

  const logout = useCallback(async (): Promise<void> => {
    const tokens = getStoredTokens()
    if (tokens?.refreshToken) {
      try {
        await logoutRequest({ refreshToken: tokens.refreshToken })
      } catch {
        // Always complete local logout even if the server call fails.
      }
    }
    clearStoredTokens()
    queryClient.clear()
    resetSessionState()
  }, [queryClient, resetSessionState])

  const refreshSession = useCallback(async (): Promise<void> => {
    if (!getStoredTokens()) {
      resetSessionState()
      return
    }
    try {
      const payload = await fetchSessionPayload()
      setUser(payload.currentUser)
      setMemberships(payload.institutions)
      setIsPlatformAdmin(payload.hasPlatformAdmin)
      setStatus('authenticated')
    } catch {
      clearStoredTokens()
      resetSessionState()
    }
  }, [fetchSessionPayload, resetSessionState])

  const value = useMemo(
    () => ({
      status,
      user,
      memberships,
      isPlatformAdmin,
      primaryRoleLabel: derivePrimaryRoleLabel(isPlatformAdmin, memberships),
      login,
      logout,
      refreshSession,
    }),
    [
      status,
      user,
      memberships,
      isPlatformAdmin,
      login,
      logout,
      refreshSession,
    ],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
