import type {
  StudentGradeItem,
  StudentLessonBlock,
  StudentLessonEvent,
  SubmitJustificationRequest,
} from './types'

/**
 * Student Portal service layer.
 * Currently backed by a typed in-memory mock adapter until student timetable,
 * grades, and lesson-event endpoints are added to SmartSchool.API.
 * Swapping to live API endpoints only requires replacing the function bodies below.
 */

const MOCK_WEEKLY_SCHEDULE: readonly StudentLessonBlock[] = [
  // יום ראשון (0)
  {
    id: 'sun-1',
    dayOfWeek: 0,
    startHour: 8,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'מתמטיקה',
    teacherName: 'יפה תומר',
    room: '514',
    colorKey: 'rose',
    notes: 'חזרה לקראת מבחן מחצית א׳ — פונקציות ונגזרות',
  },
  {
    id: 'sun-2',
    dayOfWeek: 0,
    startHour: 8,
    startMinute: 50,
    durationMinutes: 45,
    subject: 'מתמטיקה',
    teacherName: 'יפה תומר',
    room: '514',
    colorKey: 'rose',
  },
  {
    id: 'sun-3',
    dayOfWeek: 0,
    startHour: 10,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'לשון',
    teacherName: 'לויאני סגל בינת',
    room: '514',
    colorKey: 'amber',
  },
  {
    id: 'sun-4',
    dayOfWeek: 0,
    startHour: 10,
    startMinute: 50,
    durationMinutes: 45,
    subject: 'אנגלית',
    teacherName: 'ברט אש אינה',
    room: '208',
    colorKey: 'mint',
  },
  {
    id: 'sun-5',
    dayOfWeek: 0,
    startHour: 12,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'לשון',
    teacherName: 'לויאני סגל בינת',
    room: '514',
    colorKey: 'amber',
  },
  {
    id: 'sun-6',
    dayOfWeek: 0,
    startHour: 13,
    startMinute: 35,
    durationMinutes: 45,
    subject: 'מתמטיקה',
    teacherName: 'יפה תומר',
    room: '514',
    colorKey: 'rose',
  },
  {
    id: 'sun-7',
    dayOfWeek: 0,
    startHour: 14,
    startMinute: 25,
    durationMinutes: 45,
    subject: 'פיסיקה',
    teacherName: 'בוסלוביץ איגור',
    room: '311',
    colorKey: 'sky',
    notes: 'מעבדת מכניקה — להביא מחשבון מדעי',
  },

  // יום שני (1)
  {
    id: 'mon-1',
    dayOfWeek: 1,
    startHour: 8,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'תנ״ך',
    teacherName: 'לרנר ליעד',
    room: '402',
    colorKey: 'lilac',
  },
  {
    id: 'mon-2',
    dayOfWeek: 1,
    startHour: 8,
    startMinute: 50,
    durationMinutes: 45,
    subject: 'פיסיקה',
    teacherName: 'בוסלוביץ איגור',
    room: '311',
    colorKey: 'sky',
  },
  {
    id: 'mon-3',
    dayOfWeek: 1,
    startHour: 10,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'תנ״ך',
    teacherName: 'לרנר ליעד',
    room: '402',
    colorKey: 'lilac',
  },
  {
    id: 'mon-4',
    dayOfWeek: 1,
    startHour: 10,
    startMinute: 50,
    durationMinutes: 45,
    subject: 'תנ״ך',
    teacherName: 'לרנר ליעד',
    room: '402',
    colorKey: 'lilac',
  },
  {
    id: 'mon-5',
    dayOfWeek: 1,
    startHour: 12,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'פיסיקה',
    teacherName: 'בוסלוביץ איגור',
    room: '311',
    colorKey: 'sky',
  },
  {
    id: 'mon-6',
    dayOfWeek: 1,
    startHour: 13,
    startMinute: 35,
    durationMinutes: 45,
    subject: 'אנגלית',
    teacherName: 'ברט אש אינה',
    room: '208',
    colorKey: 'mint',
  },
  {
    id: 'mon-7',
    dayOfWeek: 1,
    startHour: 14,
    startMinute: 25,
    durationMinutes: 45,
    subject: 'לשון',
    teacherName: 'לויאני סגל בינת',
    room: '514',
    colorKey: 'amber',
  },

  // יום שלישי (2)
  {
    id: 'tue-1',
    dayOfWeek: 2,
    startHour: 8,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'אנגלית',
    teacherName: 'ברט אש אינה',
    room: '208',
    colorKey: 'mint',
  },
  {
    id: 'tue-2',
    dayOfWeek: 2,
    startHour: 8,
    startMinute: 50,
    durationMinutes: 45,
    subject: 'אנגלית',
    teacherName: 'ברט אש אינה',
    room: '208',
    colorKey: 'mint',
  },
  {
    id: 'tue-3',
    dayOfWeek: 2,
    startHour: 10,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'מתמטיקה',
    teacherName: 'יפה תומר',
    room: '514',
    colorKey: 'rose',
  },
  {
    id: 'tue-4',
    dayOfWeek: 2,
    startHour: 11,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'חינוך גופני',
    teacherName: 'רפקין יבגני',
    room: 'אולם ספורט',
    colorKey: 'mint',
  },
  {
    id: 'tue-5',
    dayOfWeek: 2,
    startHour: 12,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'לשון',
    teacherName: 'לויאני סגל בינת',
    room: '514',
    colorKey: 'amber',
  },

  // יום רביעי (3)
  {
    id: 'wed-1',
    dayOfWeek: 3,
    startHour: 8,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'פיסיקה',
    teacherName: 'בוסלוביץ איגור',
    room: '311',
    colorKey: 'sky',
  },
  {
    id: 'wed-2',
    dayOfWeek: 3,
    startHour: 8,
    startMinute: 50,
    durationMinutes: 45,
    subject: 'פיסיקה',
    teacherName: 'בוסלוביץ איגור',
    room: '311',
    colorKey: 'sky',
  },
  {
    id: 'wed-3',
    dayOfWeek: 3,
    startHour: 10,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'מתמטיקה',
    teacherName: 'יפה תומר',
    room: '514',
    colorKey: 'rose',
  },
  {
    id: 'wed-4',
    dayOfWeek: 3,
    startHour: 11,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'תנ״ך',
    teacherName: 'לרנר ליעד',
    room: '402',
    colorKey: 'lilac',
  },

  // יום חמישי (4)
  {
    id: 'thu-1',
    dayOfWeek: 4,
    startHour: 8,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'מתמטיקה',
    teacherName: 'יפה תומר',
    room: '514',
    colorKey: 'rose',
  },
  {
    id: 'thu-2',
    dayOfWeek: 4,
    startHour: 8,
    startMinute: 50,
    durationMinutes: 45,
    subject: 'מתמטיקה',
    teacherName: 'יפה תומר',
    room: '514',
    colorKey: 'rose',
  },
  {
    id: 'thu-3',
    dayOfWeek: 4,
    startHour: 10,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'חינוך גופני',
    teacherName: 'רפקין יבגני',
    room: 'אולם ספורט',
    colorKey: 'mint',
  },
  {
    id: 'thu-4',
    dayOfWeek: 4,
    startHour: 11,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'אנגלית',
    teacherName: 'ברט אש אינה',
    room: '208',
    colorKey: 'mint',
  },
  {
    id: 'thu-5',
    dayOfWeek: 4,
    startHour: 12,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'פיסיקה',
    teacherName: 'בוסלוביץ איגור',
    room: '311',
    colorKey: 'sky',
  },

  // יום שישי (5)
  {
    id: 'fri-1',
    dayOfWeek: 5,
    startHour: 8,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'חינוך',
    teacherName: 'זינגר קובי',
    room: '514',
    colorKey: 'amber',
  },
  {
    id: 'fri-2',
    dayOfWeek: 5,
    startHour: 8,
    startMinute: 50,
    durationMinutes: 45,
    subject: 'תנ״ך',
    teacherName: 'לרנר ליעד',
    room: '402',
    colorKey: 'lilac',
  },
  {
    id: 'fri-3',
    dayOfWeek: 5,
    startHour: 10,
    startMinute: 0,
    durationMinutes: 45,
    subject: 'לשון',
    teacherName: 'לויאני סגל בינת',
    room: '514',
    colorKey: 'amber',
  },
]

const MOCK_GRADES: readonly StudentGradeItem[] = [
  {
    id: 'g-1',
    title: 'תנ״ך מתכונת חורף עמ״ט',
    assessmentTypeLabel: 'מבחן',
    subject: 'תנ״ך',
    teacherName: 'לרנר ליעד',
    weightPercent: 40,
    score: 89,
    date: '2026-01-13',
  },
  {
    id: 'g-2',
    title: 'בוחן בנושא גזרות',
    assessmentTypeLabel: 'בוחן',
    subject: 'לשון',
    teacherName: 'לויאני סגל בינת',
    weightPercent: 10,
    score: 96,
    date: '2026-01-13',
  },
  {
    id: 'g-3',
    title: 'אנגלית אנסין מחצית א׳',
    assessmentTypeLabel: 'מבחן',
    subject: 'אנגלית',
    teacherName: 'ברט אש אינה',
    weightPercent: 100,
    score: 100,
    date: '2026-01-13',
  },
  {
    id: 'g-4',
    title: 'מבחן פלאנק',
    assessmentTypeLabel: 'בוחן',
    subject: 'חינוך גופני',
    teacherName: 'רפקין יבגני',
    weightPercent: 10,
    score: 100,
    date: '2025-11-06',
  },
  {
    id: 'g-5',
    title: 'מתמטיקה מחצית א׳',
    assessmentTypeLabel: 'מבחן',
    subject: 'מתמטיקה',
    teacherName: 'יפה תומר',
    weightPercent: 90,
    score: 93,
    date: '2025-11-06',
  },
]

let mockLessonEvents: StudentLessonEvent[] = [
  {
    id: 'ev-1',
    type: 'GOOD_WORD',
    typeLabel: 'מילה טובה',
    subject: 'תנ״ך',
    teacherName: 'לרנר ליעד',
    periodNumber: 1,
    date: '2026-01-13',
    notes: 'השתתפות פעילה ומעמיקה בדיון הכיתתי',
    justificationStatus: 'NONE',
  },
  {
    id: 'ev-2',
    type: 'LATE',
    typeLabel: 'איחור',
    subject: 'לשון',
    teacherName: 'לויאני סגל בינת',
    periodNumber: 3,
    date: '2026-01-13',
    justificationStatus: 'NONE',
  },
  {
    id: 'ev-3',
    type: 'GOOD_WORD',
    typeLabel: 'מילה טובה',
    subject: 'אנגלית',
    teacherName: 'ברט אש אינה',
    periodNumber: 8,
    date: '2026-01-13',
    notes: 'עזרה לחברים בהכנה למצגת',
    justificationStatus: 'NONE',
  },
  {
    id: 'ev-4',
    type: 'ABSENCE',
    typeLabel: 'חיסור',
    subject: 'חינוך גופני',
    teacherName: 'רפקין יבגני',
    periodNumber: 3,
    date: '2025-11-06',
    justificationStatus: 'NONE',
  },
  {
    id: 'ev-5',
    type: 'ABSENCE',
    typeLabel: 'חיסור',
    subject: 'מתמטיקה',
    teacherName: 'יפה תומר',
    periodNumber: 7,
    date: '2025-11-06',
    justificationStatus: 'PENDING',
    justificationReason: 'בדיקה רפואית מתואמת מראש',
  },
]

export async function getStudentWeeklySchedule(): Promise<
  StudentLessonBlock[]
> {
  return [...MOCK_WEEKLY_SCHEDULE]
}

export async function getStudentGrades(): Promise<StudentGradeItem[]> {
  return [...MOCK_GRADES]
}

export async function getStudentLessonEvents(): Promise<StudentLessonEvent[]> {
  return mockLessonEvents.map((item) => ({ ...item }))
}

export async function submitStudentJustification(
  payload: SubmitJustificationRequest,
): Promise<StudentLessonEvent> {
  const trimmed = payload.reason.trim()
  if (!trimmed) {
    throw new Error('יש להזין סיבה לבקשת ההצדקה.')
  }

  let updated: StudentLessonEvent | null = null
  mockLessonEvents = mockLessonEvents.map((event) => {
    if (event.id !== payload.eventId) return event
    updated = {
      ...event,
      justificationStatus: 'PENDING',
      justificationReason: trimmed,
    }
    return updated
  })

  if (!updated) {
    throw new Error('אירוע השיעור לא נמצא.')
  }

  return updated
}
