export type InstitutionStatus = 'ACTIVE' | 'SUSPENDED' | 'ARCHIVED'

export type InstitutionRegistrationRequestStatus =
  | 'PENDING'
  | 'APPROVED'
  | 'REJECTED'

export type RegistrationRequestDecision = 'APPROVED' | 'REJECTED'

export type Gender = 'MALE' | 'FEMALE' | 'OTHER'

export type AssessmentType =
  | 'TEST'
  | 'QUIZ'
  | 'PROJECT'
  | 'HOMEWORK'
  | 'EXAM'
  | 'LAB'
  | 'PARTICIPATION'
  | 'OTHER'

export type LessonEventType = 'ABSENT' | 'LATE'

export type RoleName =
  | 'PLATFORM_ADMIN'
  | 'INSTITUTION_ADMIN'
  | 'INSTITUTION_MANAGER'
  | 'TEACHER'
  | 'STUDENT'
  | 'PARENT'

export interface PagedResponse<T> {
  total: number
  items: T[]
}

export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  errors?: Record<string, string[]>
}

export interface AuthTokenPair {
  accessToken: string
  accessTokenExpiresAt: string
  refreshToken: string
  refreshTokenExpiresAt: string
}

export class ApiError extends Error {
  readonly status: number
  readonly title: string
  readonly detail: string
  readonly fieldErrors: Record<string, string[]>

  constructor(params: {
    status: number
    title: string
    detail: string
    fieldErrors?: Record<string, string[]>
  }) {
    super(params.detail || params.title)
    this.name = 'ApiError'
    this.status = params.status
    this.title = params.title
    this.detail = params.detail
    this.fieldErrors = params.fieldErrors ?? {}
  }

  get isUnauthorized(): boolean {
    return this.status === 401
  }

  get isForbidden(): boolean {
    return this.status === 403
  }

  get isNotFound(): boolean {
    return this.status === 404
  }

  get isConflict(): boolean {
    return this.status === 409
  }

  get isValidation(): boolean {
    return this.status === 400 || this.status === 422
  }
}
