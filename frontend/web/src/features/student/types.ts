import type { AssessmentType, LessonEventType } from '@/shared/api'

export interface StudentScope {
  institutionId: string
  studentId: string
}

export type ScheduleColorKey = 'rose' | 'amber' | 'mint' | 'sky' | 'lilac'

export interface StudentPagedParams {
  page?: number
  limit?: number
}

export interface StudentScheduleItemResponse {
  id: number
  dayOfTheWeek: number
  startTime: string
  endTime: string
  room: string
  courseName: string
  instructorName: string
}

export interface StudentGradeAssessmentResponse {
  id: string
  name: string
  type: AssessmentType
  weight: number
  maxScore: number
  courseName: string
  instructorName: string
}

export interface StudentGradeResponse {
  id: string
  score: number
  assessment: StudentGradeAssessmentResponse
}

export interface StudentFinalOutcomeResponse {
  courseOfferingId: string
  courseName: string
  finalScore: number
  version: number
  calculatedAt: string
  isFinal: boolean
}

export interface StudentLessonEventLessonResponse {
  id: string
  courseName: string
  instructorName: string
  date: string
  startTime: string
}

export interface StudentLessonEventResponse {
  id: number
  type: LessonEventType
  isJustified: boolean
  lesson: StudentLessonEventLessonResponse
}

export interface SubmitJustificationRequest {
  message: string
}

export interface SubmitJustificationResponse {
  id: number
  message: string
  sentAt: string
  wasHandled: boolean
}

export interface StudentParentInfoResponse {
  id: string
  firstName: string
  lastName: string
  governmentId: string | null
  phoneNumber: string | null
}
