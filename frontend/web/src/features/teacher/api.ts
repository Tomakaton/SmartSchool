import { apiRequest, type PagedResponse } from '@/shared/api'
import { formatFullName } from '@/shared/utils/formatters'
import type {
  AggregatedJustificationItem,
  AssessmentResponse,
  AssessmentStudentGradeResponse,
  CreateAssessmentRequest,
  EnsureLessonRequest,
  EnsureLessonResponse,
  JustificationRequestDetailResponse,
  JustificationRequestSummaryResponse,
  PublishAssessmentRequest,
  RecordAssessmentScoreRequest,
  RecordAssessmentScoreResponse,
  ReviewJustificationRequest,
  TeacherCourseOfferingResponse,
  TeacherLessonEventResponse,
  TeacherLessonTemplateResponse,
  TeacherOfferingStudentResponse,
  TeacherScope,
  UpdateAssessmentRequest,
  UpsertLessonEventsRequest,
} from './types'

function teacherBasePath(scope: TeacherScope): string {
  return `/api/institutions/${scope.institutionId}/teachers/${scope.teacherId}`
}

export function getTeacherCourseOfferings(
  scope: TeacherScope,
): Promise<TeacherCourseOfferingResponse[]> {
  return apiRequest<TeacherCourseOfferingResponse[]>(
    `${teacherBasePath(scope)}/course-offerings`,
  )
}

export function getOfferingStudents(
  scope: TeacherScope,
  offeringId: string,
): Promise<TeacherOfferingStudentResponse[]> {
  return apiRequest<TeacherOfferingStudentResponse[]>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/students`,
  )
}

export function getOfferingLessonTemplates(
  scope: TeacherScope,
  offeringId: string,
): Promise<TeacherLessonTemplateResponse[]> {
  return apiRequest<TeacherLessonTemplateResponse[]>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/lessons`,
  )
}

export function ensureOfferingLesson(
  scope: TeacherScope,
  offeringId: string,
  payload: EnsureLessonRequest,
): Promise<EnsureLessonResponse> {
  return apiRequest<EnsureLessonResponse>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/lessons/ensure`,
    {
      method: 'POST',
      body: payload,
    },
  )
}

export function getLessonEvents(
  scope: TeacherScope,
  offeringId: string,
  lessonId: string,
): Promise<TeacherLessonEventResponse[]> {
  return apiRequest<TeacherLessonEventResponse[]>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/lessons/${lessonId}/events`,
  )
}

export function upsertLessonEvents(
  scope: TeacherScope,
  offeringId: string,
  lessonId: string,
  payload: UpsertLessonEventsRequest,
): Promise<void> {
  return apiRequest<void>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/lessons/${lessonId}`,
    {
      method: 'POST',
      body: payload,
    },
  )
}

export function deleteLessonEvent(
  scope: TeacherScope,
  offeringId: string,
  lessonId: string,
  eventId: number,
): Promise<void> {
  return apiRequest<void>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/lessons/${lessonId}/events/${eventId}`,
    {
      method: 'DELETE',
    },
  )
}

export function getOfferingAssessments(
  scope: TeacherScope,
  offeringId: string,
): Promise<AssessmentResponse[]> {
  return apiRequest<AssessmentResponse[]>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/assessments`,
  )
}

export function createOfferingAssessment(
  scope: TeacherScope,
  offeringId: string,
  payload: CreateAssessmentRequest,
): Promise<AssessmentResponse> {
  return apiRequest<AssessmentResponse>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/assessments`,
    {
      method: 'POST',
      body: payload,
    },
  )
}

export function updateOfferingAssessment(
  scope: TeacherScope,
  offeringId: string,
  assessmentId: string,
  payload: UpdateAssessmentRequest,
): Promise<AssessmentResponse> {
  return apiRequest<AssessmentResponse>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/assessments/${assessmentId}`,
    {
      method: 'PUT',
      body: payload,
    },
  )
}

export function deleteOfferingAssessment(
  scope: TeacherScope,
  offeringId: string,
  assessmentId: string,
): Promise<void> {
  return apiRequest<void>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/assessments/${assessmentId}`,
    {
      method: 'DELETE',
    },
  )
}

export function getAssessmentResults(
  scope: TeacherScope,
  offeringId: string,
  assessmentId: string,
): Promise<AssessmentStudentGradeResponse[]> {
  return apiRequest<AssessmentStudentGradeResponse[]>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/assessments/${assessmentId}`,
  )
}

export function recordAssessmentScore(
  scope: TeacherScope,
  offeringId: string,
  studentId: string,
  assessmentId: string,
  payload: RecordAssessmentScoreRequest,
): Promise<RecordAssessmentScoreResponse> {
  return apiRequest<RecordAssessmentScoreResponse>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/students/${studentId}/assessments/${assessmentId}`,
    {
      method: 'PUT',
      body: payload,
    },
  )
}

export function publishAssessment(
  scope: TeacherScope,
  offeringId: string,
  assessmentId: string,
  payload: PublishAssessmentRequest,
): Promise<void> {
  return apiRequest<void>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/assessments/${assessmentId}/publish`,
    {
      method: 'PUT',
      body: payload,
    },
  )
}

export function getOfferingJustificationRequests(
  scope: TeacherScope,
  offeringId: string,
  params: { wasHandled?: boolean; page?: number; limit?: number } = {},
): Promise<PagedResponse<JustificationRequestSummaryResponse>> {
  return apiRequest<PagedResponse<JustificationRequestSummaryResponse>>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/justification-requests`,
    {
      query: {
        wasHandled: params.wasHandled,
        page: params.page ?? 1,
        limit: params.limit ?? 50,
      },
    },
  )
}

export function getJustificationRequestDetail(
  scope: TeacherScope,
  offeringId: string,
  justificationRequestId: number,
): Promise<JustificationRequestDetailResponse> {
  return apiRequest<JustificationRequestDetailResponse>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/justification-requests/${justificationRequestId}`,
  )
}

export function reviewJustificationRequest(
  scope: TeacherScope,
  offeringId: string,
  justificationRequestId: number,
  payload: ReviewJustificationRequest,
): Promise<void> {
  return apiRequest<void>(
    `${teacherBasePath(scope)}/course-offerings/${offeringId}/justification-requests/${justificationRequestId}`,
    {
      method: 'PUT',
      body: payload,
    },
  )
}

export async function getAggregatedTeacherJustifications(
  scope: TeacherScope,
  offerings: readonly TeacherCourseOfferingResponse[],
  wasHandled?: boolean,
): Promise<AggregatedJustificationItem[]> {
  if (offerings.length === 0) {
    return []
  }

  const perOffering = await Promise.all(
    offerings.map(async (offering) => {
      const [requestsPage, students] = await Promise.all([
        getOfferingJustificationRequests(scope, offering.id, {
          wasHandled,
          page: 1,
          limit: 100,
        }),
        getOfferingStudents(scope, offering.id),
      ])

      const studentNames = new Map<string, string>()
      for (const student of students) {
        studentNames.set(
          student.id,
          formatFullName(student.firstName, student.lastName, student.id),
        )
      }

      return requestsPage.items.map(
        (item): AggregatedJustificationItem => ({
          id: item.id,
          offeringId: offering.id,
          offeringName: offering.name,
          courseName: offering.courseName,
          studentId: item.studentId,
          studentName:
            studentNames.get(item.studentId) ??
            `תלמיד (${item.studentId.slice(0, 8)}…)`,
          wasHandled: item.wasHandled,
          lessonEventId: item.lessonEventId,
        }),
      )
    }),
  )

  return perOffering.flat().sort((a, b) => b.id - a.id)
}
