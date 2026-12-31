import type {
  AttendanceStatus,
  ClassLessonSlot,
  CreateAssessmentPayload,
  LessonStudentEvent,
  LessonStudentEventType,
  StudentAttendanceRow,
  StudentGradeEntryRow,
  TeacherAssessmentSummary,
  TeacherClassSummary,
  TeacherJustificationRequest,
  TeacherJustificationStatus,
} from './types'

/**
 * Teacher Portal service layer.
 * Backed by a stateful in-memory mock adapter until attendance, assessments,
 * and justification endpoints are added to SmartSchool.API.
 * Swapping to live endpoints later only touches this file.
 */

const EVENT_TYPE_LABELS: Record<LessonStudentEventType, string> = {
  GOOD_WORD: 'מילה טובה',
  DISRUPTION: 'הפרעה בשיעור',
  NO_HOMEWORK: 'אי הכנת שיעורי בית',
  LEFT_EARLY: 'יציאה מוקדמת',
}

const MOCK_CLASSES: readonly TeacherClassSummary[] = [
  {
    id: 'cls-math-11',
    name: 'יא׳ 17',
    subject: 'מתמטיקה 5 יח״ל',
    gradeLevel: 'שכבת יא׳',
    room: '514',
    studentCount: 6,
    weeklyHours: 6,
    nextLessonLabel: 'היום · 08:00 (שיעור 1)',
  },
  {
    id: 'cls-math-10',
    name: 'י׳ 4',
    subject: 'מתמטיקה 4 יח״ל',
    gradeLevel: 'שכבת י׳',
    room: '308',
    studentCount: 5,
    weeklyHours: 5,
    nextLessonLabel: 'היום · 10:00 (שיעור 3)',
  },
  {
    id: 'cls-phys-12',
    name: 'יב׳ 2',
    subject: 'פיסיקה מוגבר',
    gradeLevel: 'שכבת יב׳',
    room: '311',
    studentCount: 5,
    weeklyHours: 5,
    nextLessonLabel: 'מחר · 08:50 (שיעור 2)',
  },
]

const CLASS_STUDENTS: Record<string, readonly { id: string; fullName: string }[]> =
  {
    'cls-math-11': [
      { id: 'st-1', fullName: 'טום אדן' },
      { id: 'st-2', fullName: 'נועה מזרחי' },
      { id: 'st-3', fullName: 'איתי לוי' },
      { id: 'st-4', fullName: 'מאיה כהן' },
      { id: 'st-5', fullName: 'דניאל שפירא' },
      { id: 'st-6', fullName: 'יעל אברהמי' },
    ],
    'cls-math-10': [
      { id: 'st-7', fullName: 'עומר ברק' },
      { id: 'st-8', fullName: 'שירה גולן' },
      { id: 'st-9', fullName: 'יונתן דוד' },
      { id: 'st-10', fullName: 'תמר הלוי' },
      { id: 'st-11', fullName: 'אורי נחמיאס' },
    ],
    'cls-phys-12': [
      { id: 'st-12', fullName: 'רוני אלון' },
      { id: 'st-13', fullName: 'גיא כץ' },
      { id: 'st-14', fullName: 'הילה פלד' },
      { id: 'st-15', fullName: 'נדב שמיר' },
      { id: 'st-16', fullName: 'ליאור עוז' },
    ],
  }

const attendanceStore = new Map<string, StudentAttendanceRow[]>()

function getOrSeedAttendance(
  classId: string,
  lessonId: string,
): StudentAttendanceRow[] {
  const key = `${classId}:${lessonId}`
  const existing = attendanceStore.get(key)
  if (existing) {
    return existing.map((row) => ({
      ...row,
      events: row.events.map((e) => ({ ...e })),
    }))
  }

  const students = CLASS_STUDENTS[classId] ?? CLASS_STUDENTS['cls-math-11']
  const seeded: StudentAttendanceRow[] = students.map((student, index) => ({
    studentId: student.id,
    fullName: student.fullName,
    status:
      index === 2
        ? 'LATE'
        : index === 4
          ? 'ABSENT'
          : 'PRESENT',
    events:
      index === 0
        ? [
            {
              id: `evt-seed-${lessonId}-1`,
              type: 'GOOD_WORD',
              label: EVENT_TYPE_LABELS.GOOD_WORD,
              note: 'פתרון יצירתי על הלוח',
            },
          ]
        : [],
  }))

  attendanceStore.set(key, seeded)
  return seeded.map((row) => ({
    ...row,
    events: row.events.map((e) => ({ ...e })),
  }))
}

let assessmentsStore: TeacherAssessmentSummary[] = [
  {
    id: 'asm-1',
    classId: 'cls-math-11',
    title: 'מבחן מחצית א׳ — חדו״א ופונקציות',
    type: 'EXAM',
    date: '2026-01-13',
    weightPercent: 50,
    gradedCount: 6,
    totalStudents: 6,
    averageScore: 89.2,
  },
  {
    id: 'asm-2',
    classId: 'cls-math-11',
    title: 'בוחן נגזרות וחקירת פונקציה',
    type: 'QUIZ',
    date: '2025-12-18',
    weightPercent: 15,
    gradedCount: 5,
    totalStudents: 6,
    averageScore: 91.4,
  },
  {
    id: 'asm-3',
    classId: 'cls-math-10',
    title: 'מבחן גיאומטריה אנליטית',
    type: 'EXAM',
    date: '2026-01-08',
    weightPercent: 40,
    gradedCount: 5,
    totalStudents: 5,
    averageScore: 84.6,
  },
  {
    id: 'asm-4',
    classId: 'cls-phys-12',
    title: 'דוח מעבדה — חוקי ניוטון',
    type: 'ASSIGNMENT',
    date: '2026-01-05',
    weightPercent: 20,
    gradedCount: 5,
    totalStudents: 5,
    averageScore: 94.0,
  },
]

const gradesStore = new Map<string, StudentGradeEntryRow[]>([
  [
    'asm-1',
    [
      { studentId: 'st-1', fullName: 'טום אדן', score: 93, comment: 'עבודה מדויקת ומסודרת' },
      { studentId: 'st-2', fullName: 'נועה מזרחי', score: 96, comment: 'מצוין' },
      { studentId: 'st-3', fullName: 'איתי לוי', score: 82, comment: 'יש לחזק שאלות תנועה' },
      { studentId: 'st-4', fullName: 'מאיה כהן', score: 91, comment: '' },
      { studentId: 'st-5', fullName: 'דניאל שפירא', score: 78, comment: 'חסר נימוק בסעיף ג׳' },
      { studentId: 'st-6', fullName: 'יעל אברהמי', score: 95, comment: '' },
    ],
  ],
  [
    'asm-2',
    [
      { studentId: 'st-1', fullName: 'טום אדן', score: 95, comment: '' },
      { studentId: 'st-2', fullName: 'נועה מזרחי', score: 100, comment: '' },
      { studentId: 'st-3', fullName: 'איתי לוי', score: 86, comment: '' },
      { studentId: 'st-4', fullName: 'מאיה כהן', score: 88, comment: '' },
      { studentId: 'st-5', fullName: 'דניאל שפירא', score: null, comment: 'נעדר — מועד ב׳' },
      { studentId: 'st-6', fullName: 'יעל אברהמי', score: 88, comment: '' },
    ],
  ],
])

let justificationsStore: TeacherJustificationRequest[] = [
  {
    id: 'just-1',
    studentName: 'טום אדן',
    className: 'יא׳ 17',
    subject: 'מתמטיקה 5 יח״ל',
    eventType: 'ABSENCE',
    eventDate: '2026-12-28',
    periodNumber: 7,
    submittedAt: '2026-12-29T09:15:00Z',
    reason: 'הייתי בבדיקה רפואית מתואמת מראש בקופת חולים. אשמח להשלים את החומר מהשיעור.',
    attachmentName: 'אישור_רפואי_2812.pdf',
    status: 'PENDING',
  },
  {
    id: 'just-2',
    studentName: 'איתי לוי',
    className: 'יא׳ 17',
    subject: 'מתמטיקה 5 יח״ל',
    eventType: 'LATE',
    eventDate: '2026-12-29',
    periodNumber: 1,
    submittedAt: '2026-12-29T11:40:00Z',
    reason: 'עיכוב חריג בתחבורה הציבורית בדרך לבית הספר.',
    status: 'PENDING',
  },
  {
    id: 'just-3',
    studentName: 'דניאל שפירא',
    className: 'יא׳ 17',
    subject: 'מתמטיקה 5 יח״ל',
    eventType: 'ABSENCE',
    eventDate: '2026-12-24',
    periodNumber: 3,
    submittedAt: '2026-12-25T08:05:00Z',
    reason: 'פעילות נבחרת בית הספר בטורניר אזורי באישור רכז הספורט.',
    attachmentName: 'אישור_נבחרת.pdf',
    status: 'APPROVED',
    teacherDecisionNote: 'אושר בהתאם לרשימת המשתתפים של רכז הספורט.',
  },
  {
    id: 'just-4',
    studentName: 'עומר ברק',
    className: 'י׳ 4',
    subject: 'מתמטיקה 4 יח״ל',
    eventType: 'LATE',
    eventDate: '2026-12-22',
    periodNumber: 2,
    submittedAt: '2026-12-22T15:20:00Z',
    reason: 'שכחתי את המחברת בבית וחזרתי לקחת אותה.',
    status: 'REJECTED',
    teacherDecisionNote: 'איחור שאינו מוצדק לפי נהלי בית הספר.',
  },
]

export async function getTeacherClasses(): Promise<TeacherClassSummary[]> {
  return [...MOCK_CLASSES]
}

export async function getTeacherClassById(
  classId: string,
): Promise<TeacherClassSummary | null> {
  return MOCK_CLASSES.find((cls) => cls.id === classId) ?? null
}

/**
 * Returns scheduled lesson slots for a given class and YYYY-MM-DD date.
 * Fridays (5) and Saturdays (6) intentionally return [] to exercise the
 * No Lessons Empty State (Figma 101:198).
 */
export async function getClassLessonsForDate(
  classId: string,
  isoDate: string,
): Promise<ClassLessonSlot[]> {
  const date = new Date(`${isoDate}T00:00:00`)
  const dayOfWeek = date.getDay()
  if (Number.isNaN(dayOfWeek) || dayOfWeek === 5 || dayOfWeek === 6) {
    return []
  }

  return [
    {
      id: `${classId}-${isoDate}-p1`,
      classId,
      date: isoDate,
      periodNumber: 1,
      startTime: '08:00',
      endTime: '08:45',
      topic: 'תרגול כיתתי ופתרון שאלות בגרות',
    },
    {
      id: `${classId}-${isoDate}-p2`,
      classId,
      date: isoDate,
      periodNumber: 2,
      startTime: '08:50',
      endTime: '09:35',
      topic: 'המשך תרגול והכנה להערכה קרובה',
    },
  ]
}

export async function getLessonAttendance(
  classId: string,
  lessonId: string,
): Promise<StudentAttendanceRow[]> {
  return getOrSeedAttendance(classId, lessonId)
}

export async function updateStudentAttendance(
  classId: string,
  lessonId: string,
  studentId: string,
  status: AttendanceStatus,
): Promise<StudentAttendanceRow[]> {
  const current = getOrSeedAttendance(classId, lessonId)
  const updated = current.map((row) =>
    row.studentId === studentId ? { ...row, status } : row,
  )
  attendanceStore.set(`${classId}:${lessonId}`, updated)
  return updated
}

export async function addLessonStudentEvent(
  classId: string,
  lessonId: string,
  studentId: string,
  payload: { type: LessonStudentEventType; note?: string },
): Promise<StudentAttendanceRow[]> {
  const current = getOrSeedAttendance(classId, lessonId)
  const newEvent: LessonStudentEvent = {
    id: `evt-${Date.now()}-${Math.random().toString(36).slice(2, 6)}`,
    type: payload.type,
    label: EVENT_TYPE_LABELS[payload.type],
    note: payload.note?.trim() || undefined,
  }
  const updated = current.map((row) =>
    row.studentId === studentId
      ? { ...row, events: [...row.events, newEvent] }
      : row,
  )
  attendanceStore.set(`${classId}:${lessonId}`, updated)
  return updated
}

export async function removeLessonStudentEvent(
  classId: string,
  lessonId: string,
  studentId: string,
  eventId: string,
): Promise<StudentAttendanceRow[]> {
  const current = getOrSeedAttendance(classId, lessonId)
  const updated = current.map((row) =>
    row.studentId === studentId
      ? { ...row, events: row.events.filter((e) => e.id !== eventId) }
      : row,
  )
  attendanceStore.set(`${classId}:${lessonId}`, updated)
  return updated
}

export async function getClassAssessments(
  classId: string,
): Promise<TeacherAssessmentSummary[]> {
  return assessmentsStore
    .filter((item) => item.classId === classId)
    .map((item) => ({ ...item }))
}

export async function createClassAssessment(
  classId: string,
  payload: CreateAssessmentPayload,
): Promise<TeacherAssessmentSummary> {
  const students = CLASS_STUDENTS[classId] ?? CLASS_STUDENTS['cls-math-11']
  const created: TeacherAssessmentSummary = {
    id: `asm-${Date.now()}`,
    classId,
    title: payload.title.trim(),
    type: payload.type,
    date: payload.date,
    weightPercent: payload.weightPercent,
    gradedCount: 0,
    totalStudents: students.length,
    averageScore: null,
  }
  assessmentsStore = [created, ...assessmentsStore]
  gradesStore.set(
    created.id,
    students.map((student) => ({
      studentId: student.id,
      fullName: student.fullName,
      score: null,
      comment: '',
    })),
  )
  return created
}

export async function getAssessmentGrades(
  classId: string,
  assessmentId: string,
): Promise<{
  assessment: TeacherAssessmentSummary | null
  entries: StudentGradeEntryRow[]
}> {
  const assessment =
    assessmentsStore.find(
      (item) => item.id === assessmentId && item.classId === classId,
    ) ?? null
  if (!assessment) {
    return { assessment: null, entries: [] }
  }

  const existing = gradesStore.get(assessmentId)
  if (existing) {
    return {
      assessment: { ...assessment },
      entries: existing.map((row) => ({ ...row })),
    }
  }

  const students = CLASS_STUDENTS[classId] ?? CLASS_STUDENTS['cls-math-11']
  const seeded = students.map((student) => ({
    studentId: student.id,
    fullName: student.fullName,
    score: null,
    comment: '',
  }))
  gradesStore.set(assessmentId, seeded)
  return { assessment: { ...assessment }, entries: seeded }
}

export async function saveAssessmentGrades(
  classId: string,
  assessmentId: string,
  entries: StudentGradeEntryRow[],
): Promise<void> {
  gradesStore.set(
    assessmentId,
    entries.map((row) => ({ ...row })),
  )
  const scored = entries.filter((row) => row.score !== null)
  const avg =
    scored.length > 0
      ? Math.round(
          (scored.reduce((acc, row) => acc + (row.score ?? 0), 0) /
            scored.length) *
            10,
        ) / 10
      : null

  assessmentsStore = assessmentsStore.map((item) =>
    item.id === assessmentId && item.classId === classId
      ? {
          ...item,
          gradedCount: scored.length,
          averageScore: avg,
        }
      : item,
  )
}

export async function getTeacherJustificationRequests(
  status?: TeacherJustificationStatus,
): Promise<TeacherJustificationRequest[]> {
  const list = status
    ? justificationsStore.filter((item) => item.status === status)
    : justificationsStore
  return list.map((item) => ({ ...item }))
}

export async function getTeacherJustificationRequestById(
  requestId: string,
): Promise<TeacherJustificationRequest | null> {
  const found = justificationsStore.find((item) => item.id === requestId)
  return found ? { ...found } : null
}

export async function reviewTeacherJustificationRequest(
  requestId: string,
  decision: 'APPROVED' | 'REJECTED',
  note?: string,
): Promise<TeacherJustificationRequest> {
  const trimmedNote = note?.trim()
  if (decision === 'REJECTED' && !trimmedNote) {
    throw new Error('יש להזין הערת מורה בעת דחיית בקשת הצדקה.')
  }

  let updated: TeacherJustificationRequest | null = null
  justificationsStore = justificationsStore.map((item) => {
    if (item.id !== requestId) return item
    updated = {
      ...item,
      status: decision,
      teacherDecisionNote: trimmedNote || undefined,
    }
    return updated
  })

  if (!updated) {
    throw new Error('בקשת ההצדקה לא נמצאה.')
  }

  return updated
}
