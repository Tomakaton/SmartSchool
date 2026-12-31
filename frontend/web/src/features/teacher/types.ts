export interface TeacherClassSummary {
  id: string
  name: string
  subject: string
  gradeLevel: string
  room: string
  studentCount: number
  weeklyHours: number
  nextLessonLabel: string
}

export type AttendanceStatus = 'PRESENT' | 'ABSENT' | 'LATE' | 'EXCUSED'

export type LessonStudentEventType =
  | 'GOOD_WORD'
  | 'DISRUPTION'
  | 'NO_HOMEWORK'
  | 'LEFT_EARLY'

export interface LessonStudentEvent {
  id: string
  type: LessonStudentEventType
  label: string
  note?: string
}

export interface ClassLessonSlot {
  id: string
  classId: string
  date: string
  periodNumber: number
  startTime: string
  endTime: string
  topic: string
}

export interface StudentAttendanceRow {
  studentId: string
  fullName: string
  status: AttendanceStatus
  events: LessonStudentEvent[]
}

export type AssessmentType = 'EXAM' | 'QUIZ' | 'ASSIGNMENT' | 'PROJECT'

export interface TeacherAssessmentSummary {
  id: string
  classId: string
  title: string
  type: AssessmentType
  date: string
  weightPercent: number
  gradedCount: number
  totalStudents: number
  averageScore: number | null
}

export interface CreateAssessmentPayload {
  title: string
  type: AssessmentType
  date: string
  weightPercent: number
}

export interface StudentGradeEntryRow {
  studentId: string
  fullName: string
  score: number | null
  comment: string
}

export type TeacherJustificationStatus = 'PENDING' | 'APPROVED' | 'REJECTED'

export interface TeacherJustificationRequest {
  id: string
  studentName: string
  className: string
  subject: string
  eventType: 'ABSENCE' | 'LATE'
  eventDate: string
  periodNumber: number
  submittedAt: string
  reason: string
  attachmentName?: string
  status: TeacherJustificationStatus
  teacherDecisionNote?: string
}
