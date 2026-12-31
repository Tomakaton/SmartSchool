import type {
  Gender,
  InstitutionRegistrationRequestStatus,
} from '@/shared/api'

export interface LoginRequest {
  identifier: string
  password: string
}

export interface LogoutRequest {
  refreshToken: string
}

export interface CurrentUserResponse {
  id: string
  email: string
  firstName: string | null
  lastName: string | null
}

export interface UserInfoResponse {
  firstName: string
  lastName: string
  governmentId: string | null
  dateOfBirth: string | null
  gender: Gender | null
  phoneNumber: string | null
}

export interface ChangePasswordRequest {
  currentPassword: string
  newPassword: string
}

export interface MyInstitutionMembership {
  institutionId: string
  institutionName: string
  role: string
  validFrom: string
  validTo: string | null
}

export interface MyInstitutionsResponse {
  userId: string
  institutions: MyInstitutionMembership[]
}

export interface SubmitInstitutionRegistrationRequest {
  institutionName: string
  institutionType: string
  address?: string | null
  timeZoneId: string
  contactEmail: string
  contactFirstName: string
  contactLastName: string
  governmentId?: string | null
  dateOfBirth?: string | null
  gender?: Gender | null
  phoneNumber?: string | null
}

export interface InstitutionRegistrationRequestResponse {
  id: string
  institutionName: string
  institutionType: string
  address: string | null
  timeZoneId: string
  contactEmail: string
  contactFirstName: string
  contactLastName: string
  status: InstitutionRegistrationRequestStatus
  submittedAt: string
}
