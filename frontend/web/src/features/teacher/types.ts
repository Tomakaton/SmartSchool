import type { AssessmentType, LessonEventType } from '@/shared/api'

export interface TeacherScope {
  institutionId: string
  teacherId: string
}

export interface TeacherCourseOfferingResponse {
  id: string
  name: string
  courseName: string
  gradeLevel: number
  units: number
  studentCount: number
}

export interface TeacherOfferingStudentResponse {
  id: string
  firstName: string
  lastName: string
  homeroom: string | null
}

export interface TeacherLessonTemplateResponse {
  id: number
  dayOfTheWeek: number
  startTime: string
  endTime: string
  roomId: number
}

export interface EnsureLessonRequest {
  dayOfTheWeek: number
  startTime: string
  endTime: string
  date: string
}

export interface EnsureLessonResponse {
  id: string
  dayOfTheWeek: number
  startTime: string
  endTime: string
  date: string
}

export interface TeacherLessonEventResponse {
  id: number
  studentId: string
  firstName: string
  lastName: string
  type: LessonEventType
  isJustified: boolean
}

export interface UpsertLessonEventItemRequest {
  studentId: string
  type: LessonEventType
}

export interface UpsertLessonEventsRequest {
  events: UpsertLessonEventItemRequest[]
}

export interface AssessmentResponse {
  id: string
  name: string
  type: AssessmentType
  weight: number
  maxScore: number
  isExternal: boolean
  isPublished: boolean
}

export interface CreateAssessmentRequest {
  name: string
  type: AssessmentType
  weight: number
  maxScore: number
  isExternal?: boolean
}

export interface UpdateAssessmentRequest {
  name: string
  type: AssessmentType
  weight: number
  maxScore: number
  isExternal?: boolean | null
}

export interface PublishAssessmentRequest {
  isPublished: boolean
}

export interface AssessmentStudentGradeResponse {
  studentId: string
  firstName: string
  lastName: string
  rawScore: number
  recordedAt: string
}

export interface RecordAssessmentScoreRequest {
  rawScore: number
}

export interface RecordAssessmentScoreResponse {
  id: string
  assessmentId: string
  studentUserId: string
  rawScore: number
  recordedAt: string
}

export interface JustificationRequestSummaryResponse {
  id: number
  wasHandled: boolean
  lessonEventId: number
  studentId: string
}

export interface JustificationRequestDetailResponse {
  id: number
  message: string
  sentAt: string
  wasHandled: boolean
  studentId: string
  lessonEventId: number
}

export interface ReviewJustificationRequest {
  isJustified: boolean
}

export interface AggregatedJustificationItem {
  id: number
  offeringId: string
  offeringName: string
  courseName: string
  studentId: string
  studentName: string
  wasHandled: boolean
  lessonEventId: number
}
