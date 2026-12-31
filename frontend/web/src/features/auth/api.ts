import { ApiError, apiRequest, type AuthTokenPair } from '@/shared/api'
import type {
  ChangePasswordRequest,
  CurrentUserResponse,
  InstitutionRegistrationRequestResponse,
  LoginRequest,
  LogoutRequest,
  MyInstitutionsResponse,
  SubmitInstitutionRegistrationRequest,
  UserInfoResponse,
} from './types'

export function loginRequest(payload: LoginRequest): Promise<AuthTokenPair> {
  return apiRequest<AuthTokenPair>('/api/auth/login', {
    method: 'POST',
    body: payload,
    skipAuth: true,
  })
}

export function logoutRequest(payload: LogoutRequest): Promise<void> {
  return apiRequest<void>('/api/auth/logout', {
    method: 'POST',
    body: payload,
    skipAuth: true,
  })
}

export function getCurrentUser(): Promise<CurrentUserResponse> {
  return apiRequest<CurrentUserResponse>('/api/auth/me')
}

export function getUserInfo(userId: string): Promise<UserInfoResponse> {
  return apiRequest<UserInfoResponse>(`/api/users/${userId}/info`)
}

export function changePasswordRequest(
  payload: ChangePasswordRequest,
): Promise<void> {
  return apiRequest<void>('/api/auth/change-password', {
    method: 'POST',
    body: payload,
  })
}

export function getMyInstitutions(): Promise<MyInstitutionsResponse> {
  return apiRequest<MyInstitutionsResponse>('/api/institutions/me')
}

export function submitInstitutionRegistration(
  payload: SubmitInstitutionRegistrationRequest,
): Promise<InstitutionRegistrationRequestResponse> {
  return apiRequest<InstitutionRegistrationRequestResponse>(
    '/api/institutions/requests',
    {
      method: 'POST',
      body: payload,
      skipAuth: true,
    },
  )
}

/**
 * Resolves whether the current user has PLATFORM_ADMIN privileges.
 * SmartSchool JWTs intentionally omit role claims and authorize per request.
 */
export async function checkPlatformAdminAccess(): Promise<boolean> {
  try {
    await apiRequest('/api/admin/institutions', {
      query: { page: 1, limit: 1 },
    })
    return true
  } catch (error) {
    if (error instanceof ApiError && error.isForbidden) {
      return false
    }
    throw error
  }
}
