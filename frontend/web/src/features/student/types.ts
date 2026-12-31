export type ScheduleDayOfWeek = 0 | 1 | 2 | 3 | 4 | 5

export type ScheduleColorKey = 'rose' | 'amber' | 'mint' | 'sky' | 'lilac'

export interface StudentLessonBlock {
  id: string
  dayOfWeek: ScheduleDayOfWeek
  startHour: number
  startMinute: number
  durationMinutes: number
  subject: string
  teacherName: string
  room: string
  colorKey: ScheduleColorKey
  notes?: string
}

export interface StudentGradeItem {
  id: string
  title: string
  assessmentTypeLabel: string
  subject: string
  teacherName: string
  weightPercent: number
  score: number
  date: string
}

export type LessonEventType = 'ABSENCE' | 'LATE' | 'GOOD_WORD' | 'DISRUPTION'

export type JustificationStatus = 'NONE' | 'PENDING' | 'APPROVED' | 'REJECTED'

export interface StudentLessonEvent {
  id: string
  type: LessonEventType
  typeLabel: string
  subject: string
  teacherName: string
  periodNumber: number
  date: string
  notes?: string
  justificationStatus: JustificationStatus
  justificationReason?: string
}

export interface SubmitJustificationRequest {
  eventId: string
  reason: string
}
