import {
  apiRequest,
  type InstitutionRegistrationRequestStatus,
  type InstitutionStatus,
  type PagedResponse,
} from '@/shared/api'
import type {
  AdminInstitutionSummaryResponse,
  AdminRegistrationRequestSummaryResponse,
  AdminUserInstitutionsResponse,
  AdminUserSummaryResponse,
  CreateInstitutionRequest,
  CreateInstitutionResponse,
  ReviewInstitutionRegistrationRequest,
  UpdateInstitutionStatusRequest,
  UpdatePlatformRoleRequest,
} from './types'

export function getAdminInstitutions(params: {
  status?: InstitutionStatus
  page: number
  limit: number
}): Promise<PagedResponse<AdminInstitutionSummaryResponse>> {
  return apiRequest<PagedResponse<AdminInstitutionSummaryResponse>>(
    '/api/admin/institutions',
    {
      query: {
        status: params.status,
        page: params.page,
        limit: params.limit,
      },
    },
  )
}

export function createAdminInstitution(
  payload: CreateInstitutionRequest,
): Promise<CreateInstitutionResponse> {
  return apiRequest<CreateInstitutionResponse>('/api/admin/institutions', {
    method: 'POST',
    body: payload,
  })
}

export function updateAdminInstitutionStatus(
  institutionId: string,
  payload: UpdateInstitutionStatusRequest,
): Promise<void> {
  return apiRequest<void>(`/api/admin/institutions/${institutionId}/status`, {
    method: 'PUT',
    body: payload,
  })
}

export function getAdminRegistrationRequests(params: {
  status?: InstitutionRegistrationRequestStatus
  page: number
  limit: number
}): Promise<PagedResponse<AdminRegistrationRequestSummaryResponse>> {
  return apiRequest<PagedResponse<AdminRegistrationRequestSummaryResponse>>(
    '/api/admin/institutions/requests',
    {
      query: {
        status: params.status,
        page: params.page,
        limit: params.limit,
      },
    },
  )
}

export function reviewAdminRegistrationRequest(
  requestId: string,
  payload: ReviewInstitutionRegistrationRequest,
): Promise<void> {
  return apiRequest<void>(`/api/admin/institutions/requests/${requestId}`, {
    method: 'PUT',
    body: payload,
  })
}

export function getAdminUsers(params: {
  query?: string
  page: number
  limit: number
}): Promise<PagedResponse<AdminUserSummaryResponse>> {
  return apiRequest<PagedResponse<AdminUserSummaryResponse>>(
    '/api/admin/users',
    {
      query: {
        query: params.query,
        page: params.page,
        limit: params.limit,
      },
    },
  )
}

export function getAdminUserInstitutions(
  userId: string,
): Promise<AdminUserInstitutionsResponse> {
  return apiRequest<AdminUserInstitutionsResponse>(
    `/api/admin/users/${userId}/institutions`,
  )
}

export function updateAdminUserPlatformRole(
  userId: string,
  payload: UpdatePlatformRoleRequest,
): Promise<void> {
  return apiRequest<void>(`/api/admin/users/${userId}/platform-role`, {
    method: 'PUT',
    body: payload,
  })
}
