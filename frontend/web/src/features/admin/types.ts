import type {
  InstitutionRegistrationRequestStatus,
  InstitutionStatus,
  RegistrationRequestDecision,
} from '@/shared/api'

export interface AdminInstitutionSummaryResponse {
  id: string
  name: string
  institutionType: string
  status: InstitutionStatus
  createdAt: string
}

export interface CreateInstitutionRequest {
  name: string
  institutionType: string
  address?: string | null
  timeZoneId: string
  adminEmail: string
  adminFirstName: string
  adminLastName: string
}

export interface CreateInstitutionResponse {
  institutionId: string
  name: string
  status: InstitutionStatus
  initialAdminUserId: string
}

export interface UpdateInstitutionStatusRequest {
  status: InstitutionStatus
}

export interface AdminRegistrationRequestSummaryResponse {
  id: string
  institutionName: string
  institutionType: string
  contactEmail: string
  contactFirstName: string
  contactLastName: string
  status: InstitutionRegistrationRequestStatus
  submittedAt: string
}

export interface ReviewInstitutionRegistrationRequest {
  decision: RegistrationRequestDecision
  rejectionReason?: string
}

export interface AdminUserSummaryResponse {
  userId: string
  email: string
  firstName: string | null
  lastName: string | null
  isActivated: boolean
  createdAt: string
}

export interface AdminUserInstitutionAssignmentResponse {
  institutionId: string
  institutionName: string
  role: string
  validFrom: string
  validTo: string | null
}

export interface AdminUserInstitutionsResponse {
  userId: string
  assignments: AdminUserInstitutionAssignmentResponse[]
}

export interface UpdatePlatformRoleRequest {
  role: 'PLATFORM_ADMIN' | null
}
