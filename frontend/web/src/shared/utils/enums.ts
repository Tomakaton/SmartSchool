import type {
  AssessmentType,
  Gender,
  InstitutionRegistrationRequestStatus,
  InstitutionStatus,
  LessonEventType,
  RoleName,
} from '@/shared/api'
import type { SelectOption, StatusMenuOption, StatusTone } from '@/shared/ui'

export const INSTITUTION_STATUS_META: Record<
  InstitutionStatus,
  { label: string; description: string; tone: StatusTone }
> = {
  ACTIVE: {
    label: 'פעיל',
    description: 'גישה מלאה לכלל המשתמשים והשירותים במוסד',
    tone: 'active',
  },
  SUSPENDED: {
    label: 'מושעה',
    description: 'חסימה זמנית של כניסת משתמשים עד להסדרת המצב',
    tone: 'pending',
  },
  ARCHIVED: {
    label: 'בארכיון',
    description: 'מוסד סגור ללא פעילות שוטפת במערכת',
    tone: 'archived',
  },
}

export const INSTITUTION_STATUS_MENU_OPTIONS: readonly StatusMenuOption<InstitutionStatus>[] =
  (['ACTIVE', 'SUSPENDED', 'ARCHIVED'] as const).map((status) => ({
    value: status,
    label: INSTITUTION_STATUS_META[status].label,
    description: INSTITUTION_STATUS_META[status].description,
    tone: INSTITUTION_STATUS_META[status].tone,
  }))

export const REGISTRATION_REQUEST_STATUS_META: Record<
  InstitutionRegistrationRequestStatus,
  { label: string; tone: StatusTone }
> = {
  PENDING: { label: 'ממתינה', tone: 'pending' },
  APPROVED: { label: 'אושרה', tone: 'active' },
  REJECTED: { label: 'נדחתה', tone: 'rejected' },
}

export const ROLE_LABELS: Record<RoleName, string> = {
  PLATFORM_ADMIN: 'מנהל מערכת',
  INSTITUTION_ADMIN: 'מנהל מוסד',
  INSTITUTION_MANAGER: 'מנהל מוסד',
  TEACHER: 'מורה',
  STUDENT: 'תלמיד',
  PARENT: 'הורה',
}

export function getRoleLabel(role: string): string {
  return (ROLE_LABELS as Record<string, string>)[role] ?? role
}

export const GENDER_OPTIONS: readonly SelectOption[] = [
  { value: 'FEMALE', label: 'נקבה' },
  { value: 'MALE', label: 'זכר' },
  { value: 'OTHER', label: 'אחר' },
]

export const GENDER_LABELS: Record<Gender, string> = {
  FEMALE: 'נקבה',
  MALE: 'זכר',
  OTHER: 'אחר',
}

export const INSTITUTION_TYPE_OPTIONS: readonly SelectOption[] = [
  { value: 'בית ספר יסודי', label: 'בית ספר יסודי' },
  { value: 'חטיבת ביניים', label: 'חטיבת ביניים' },
  { value: 'תיכון', label: 'תיכון' },
  { value: 'שש-שנתי', label: 'שש-שנתי' },
  { value: 'מכללה', label: 'מכללה' },
]

export const TIME_ZONE_OPTIONS: readonly SelectOption[] = [
  { value: 'Asia/Jerusalem', label: 'Asia/Jerusalem (ישראל)' },
  { value: 'UTC', label: 'UTC' },
  { value: 'Europe/London', label: 'Europe/London' },
  { value: 'America/New_York', label: 'America/New_York' },
]

export const ASSESSMENT_TYPE_LABELS: Record<AssessmentType, string> = {
  TEST: 'מבחן',
  QUIZ: 'בוחן',
  PROJECT: 'פרויקט',
  HOMEWORK: 'שיעורי בית',
  EXAM: 'בגרות / מבחן מסכם',
  LAB: 'מעבדה',
  PARTICIPATION: 'השתתפות',
  OTHER: 'אחר',
}

export const ASSESSMENT_TYPE_OPTIONS: readonly SelectOption[] = (
  [
    'TEST',
    'QUIZ',
    'PROJECT',
    'HOMEWORK',
    'EXAM',
    'LAB',
    'PARTICIPATION',
    'OTHER',
  ] as const
).map((value) => ({
  value,
  label: ASSESSMENT_TYPE_LABELS[value],
}))

export const LESSON_EVENT_TYPE_LABELS: Record<LessonEventType, string> = {
  ABSENT: 'חיסור',
  LATE: 'איחור',
}
