import { createContext, useContext } from 'react'
import type {
  CurrentUserResponse,
  LoginRequest,
  MyInstitutionMembership,
} from '@/features/auth/types'

export type AuthStatus = 'loading' | 'authenticated' | 'unauthenticated'

export interface AuthContextValue {
  status: AuthStatus
  user: CurrentUserResponse | null
  memberships: readonly MyInstitutionMembership[]
  isPlatformAdmin: boolean
  primaryRoleLabel: string
  login: (credentials: LoginRequest) => Promise<boolean>
  logout: () => Promise<void>
  refreshSession: () => Promise<void>
}

export const AuthContext = createContext<AuthContextValue | null>(null)

export function useAuth(): AuthContextValue {
  const value = useContext(AuthContext)
  if (!value) {
    throw new Error('useAuth must be used within an AuthProvider')
  }
  return value
}
