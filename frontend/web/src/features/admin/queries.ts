import {
  useMutation,
  useQueries,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query'
import type {
  InstitutionRegistrationRequestStatus,
  InstitutionStatus,
} from '@/shared/api'
import {
  createAdminInstitution,
  getAdminInstitutions,
  getAdminRegistrationRequests,
  getAdminUserInstitutions,
  getAdminUsers,
  reviewAdminRegistrationRequest,
  updateAdminInstitutionStatus,
  updateAdminUserPlatformRole,
} from './api'
import type {
  CreateInstitutionRequest,
  ReviewInstitutionRegistrationRequest,
  UpdatePlatformRoleRequest,
} from './types'

export const adminQueryKeys = {
  all: ['admin'] as const,
  institutions: () => [...adminQueryKeys.all, 'institutions'] as const,
  institutionsList: (params: {
    status?: InstitutionStatus
    page: number
    limit: number
  }) => [...adminQueryKeys.institutions(), 'list', params] as const,
  institutionsCount: (status: InstitutionStatus) =>
    [...adminQueryKeys.institutions(), 'count', status] as const,
  requests: () => [...adminQueryKeys.all, 'requests'] as const,
  requestsList: (params: {
    status?: InstitutionRegistrationRequestStatus
    page: number
    limit: number
  }) => [...adminQueryKeys.requests(), 'list', params] as const,
  requestsCount: (status: InstitutionRegistrationRequestStatus) =>
    [...adminQueryKeys.requests(), 'count', status] as const,
  users: () => [...adminQueryKeys.all, 'users'] as const,
  usersList: (params: { query?: string; page: number; limit: number }) =>
    [...adminQueryKeys.users(), 'list', params] as const,
  userInstitutions: (userId: string) =>
    [...adminQueryKeys.users(), userId, 'institutions'] as const,
}

export function useAdminInstitutions(params: {
  status?: InstitutionStatus
  page: number
  limit: number
}) {
  return useQuery({
    queryKey: adminQueryKeys.institutionsList(params),
    queryFn: () => getAdminInstitutions(params),
  })
}

export function useAdminInstitutionCounts() {
  const statuses: readonly InstitutionStatus[] = [
    'ACTIVE',
    'SUSPENDED',
    'ARCHIVED',
  ]
  const results = useQueries({
    queries: statuses.map((status) => ({
      queryKey: adminQueryKeys.institutionsCount(status),
      queryFn: () => getAdminInstitutions({ status, page: 1, limit: 1 }),
    })),
  })

  const active = results[0]?.data?.total
  const suspended = results[1]?.data?.total
  const archived = results[2]?.data?.total
  const isLoaded =
    typeof active === 'number' &&
    typeof suspended === 'number' &&
    typeof archived === 'number'

  return {
    isLoaded,
    active: active ?? 0,
    suspended: suspended ?? 0,
    archived: archived ?? 0,
    total: isLoaded ? active + suspended + archived : 0,
  }
}

export function useCreateInstitution() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (payload: CreateInstitutionRequest) =>
      createAdminInstitution(payload),
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: adminQueryKeys.institutions(),
      })
      void queryClient.invalidateQueries({
        queryKey: adminQueryKeys.users(),
      })
    },
  })
}

export function useUpdateInstitutionStatus() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({
      institutionId,
      status,
    }: {
      institutionId: string
      status: InstitutionStatus
    }) => updateAdminInstitutionStatus(institutionId, { status }),
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: adminQueryKeys.institutions(),
      })
    },
  })
}

export function useAdminRegistrationRequests(params: {
  status?: InstitutionRegistrationRequestStatus
  page: number
  limit: number
}) {
  return useQuery({
    queryKey: adminQueryKeys.requestsList(params),
    queryFn: () => getAdminRegistrationRequests(params),
  })
}

export function useAdminRegistrationRequestCounts() {
  const statuses: readonly InstitutionRegistrationRequestStatus[] = [
    'PENDING',
    'APPROVED',
    'REJECTED',
  ]
  const results = useQueries({
    queries: statuses.map((status) => ({
      queryKey: adminQueryKeys.requestsCount(status),
      queryFn: () =>
        getAdminRegistrationRequests({ status, page: 1, limit: 1 }),
    })),
  })

  const pending = results[0]?.data?.total
  const approved = results[1]?.data?.total
  const rejected = results[2]?.data?.total
  const isLoaded =
    typeof pending === 'number' &&
    typeof approved === 'number' &&
    typeof rejected === 'number'

  return {
    isLoaded,
    pending: pending ?? 0,
    approved: approved ?? 0,
    rejected: rejected ?? 0,
    total: isLoaded ? pending + approved + rejected : 0,
  }
}

export function useReviewRegistrationRequest() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({
      requestId,
      payload,
    }: {
      requestId: string
      payload: ReviewInstitutionRegistrationRequest
    }) => reviewAdminRegistrationRequest(requestId, payload),
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: adminQueryKeys.requests(),
      })
      void queryClient.invalidateQueries({
        queryKey: adminQueryKeys.institutions(),
      })
      void queryClient.invalidateQueries({
        queryKey: adminQueryKeys.users(),
      })
    },
  })
}

export function useAdminUsers(params: {
  query?: string
  page: number
  limit: number
}) {
  return useQuery({
    queryKey: adminQueryKeys.usersList(params),
    queryFn: () => getAdminUsers(params),
  })
}

export function useAdminUserInstitutions(userId: string) {
  return useQuery({
    queryKey: adminQueryKeys.userInstitutions(userId),
    queryFn: () => getAdminUserInstitutions(userId),
    enabled: Boolean(userId),
  })
}

export function useUpdatePlatformRole(userId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (payload: UpdatePlatformRoleRequest) =>
      updateAdminUserPlatformRole(userId, payload),
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: adminQueryKeys.users(),
      })
    },
  })
}
