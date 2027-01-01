import { apiRequest, type PagedResponse } from '@/shared/api'
import type {
  StudentFinalOutcomeResponse,
  StudentGradeResponse,
  StudentLessonEventResponse,
  StudentPagedParams,
  StudentParentInfoResponse,
  StudentScheduleItemResponse,
  StudentScope,
  SubmitJustificationRequest,
  SubmitJustificationResponse,
} from './types'

function studentBasePath(scope: StudentScope): string {
  return `/api/institutions/${scope.institutionId}/students/${scope.studentId}`
}

export function getStudentSchedule(
  scope: StudentScope,
): Promise<StudentScheduleItemResponse[]> {
  return apiRequest<StudentScheduleItemResponse[]>(
    `${studentBasePath(scope)}/schedule`,
  )
}

export function getStudentGrades(
  scope: StudentScope,
  params: StudentPagedParams = {},
): Promise<PagedResponse<StudentGradeResponse>> {
  return apiRequest<PagedResponse<StudentGradeResponse>>(
    `${studentBasePath(scope)}/grades`,
    {
      query: {
        page: params.page ?? 1,
        limit: params.limit ?? 20,
      },
    },
  )
}

export function getStudentFinalOutcomes(
  scope: StudentScope,
): Promise<StudentFinalOutcomeResponse[]> {
  return apiRequest<StudentFinalOutcomeResponse[]>(
    `${studentBasePath(scope)}/final-outcomes`,
  )
}

export function getStudentLessonEvents(
  scope: StudentScope,
  params: StudentPagedParams = {},
): Promise<PagedResponse<StudentLessonEventResponse>> {
  return apiRequest<PagedResponse<StudentLessonEventResponse>>(
    `${studentBasePath(scope)}/lessons/events`,
    {
      query: {
        page: params.page ?? 1,
        limit: params.limit ?? 20,
      },
    },
  )
}

export function submitStudentJustification(
  scope: StudentScope,
  eventId: number,
  payload: SubmitJustificationRequest,
): Promise<SubmitJustificationResponse> {
  return apiRequest<SubmitJustificationResponse>(
    `${studentBasePath(scope)}/lessons/events/${eventId}/justify`,
    {
      method: 'POST',
      body: payload,
    },
  )
}

export function getStudentParentsInfo(
  scope: StudentScope,
): Promise<StudentParentInfoResponse[]> {
  return apiRequest<StudentParentInfoResponse[]>(
    `${studentBasePath(scope)}/parents/info`,
  )
}
