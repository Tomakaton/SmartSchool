import { useMemo, useState } from 'react'
import {
  CalendarOff,
  ChevronLeft,
  ChevronRight,
  X,
} from 'lucide-react'
import { useParams } from 'react-router-dom'
import { AddLessonEventPopover } from '@/features/teacher/components/AddLessonEventPopover'
import {
  useAddLessonStudentEvent,
  useClassLessons,
  useLessonAttendance,
  useRemoveLessonStudentEvent,
  useTeacherClass,
  useUpdateStudentAttendance,
} from '@/features/teacher/queries'
import type { AttendanceStatus } from '@/features/teacher/types'
import { PageHeader } from '@/shared/layout'
import { Button, EmptyState, Skeleton } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'
import { getInitials } from '@/shared/utils/formatters'

const ATTENDANCE_OPTIONS: readonly {
  status: AttendanceStatus
  label: string
  activeClass: string
}[] = [
  {
    status: 'PRESENT',
    label: 'נוכח',
    activeClass:
      'border-status-active-dot/40 bg-status-active-bg text-status-active-text',
  },
  {
    status: 'LATE',
    label: 'איחור',
    activeClass:
      'border-status-pending-dot/40 bg-status-pending-bg text-status-pending-text',
  },
  {
    status: 'ABSENT',
    label: 'חיסור',
    activeClass:
      'border-status-rejected-dot/40 bg-status-rejected-bg text-status-rejected-text',
  },
  {
    status: 'EXCUSED',
    label: 'מאושר',
    activeClass: 'border-primary/40 bg-status-info-bg text-status-info-text',
  },
]

function toIsoDate(date: Date): string {
  const year = date.getFullYear()
  const month = String(date.getMonth() + 1).padStart(2, '0')
  const day = String(date.getDate()).padStart(2, '0')
  return `${year}-${month}-${day}`
}

function getNearestSchoolDay(baseDate = new Date()): string {
  const copy = new Date(baseDate)
  while (copy.getDay() === 5 || copy.getDay() === 6) {
    copy.setDate(copy.getDate() - 1)
  }
  return toIsoDate(copy)
}

function shiftIsoDate(isoDate: string, deltaDays: number): string {
  const date = new Date(`${isoDate}T00:00:00`)
  date.setDate(date.getDate() + deltaDays)
  return toIsoDate(date)
}

export function TeacherClassAttendancePage() {
  const { classId = '' } = useParams<{ classId: string }>()
  const [selectedDate, setSelectedDate] = useState<string>(() =>
    getNearestSchoolDay(),
  )
  const [selectedLessonId, setSelectedLessonId] = useState<string>('')

  const classQuery = useTeacherClass(classId)
  const lessonsQuery = useClassLessons(classId, selectedDate)
  const lessons = useMemo(() => lessonsQuery.data ?? [], [lessonsQuery.data])

  const activeLessonId = useMemo(() => {
    if (lessons.length === 0) return ''
    if (lessons.some((lesson) => lesson.id === selectedLessonId)) {
      return selectedLessonId
    }
    return lessons[0].id
  }, [lessons, selectedLessonId])

  const attendanceQuery = useLessonAttendance(classId, activeLessonId)
  const updateAttendanceMutation = useUpdateStudentAttendance(
    classId,
    activeLessonId,
  )
  const addEventMutation = useAddLessonStudentEvent(classId, activeLessonId)
  const removeEventMutation = useRemoveLessonStudentEvent(
    classId,
    activeLessonId,
  )

  const rows = useMemo(() => attendanceQuery.data ?? [], [attendanceQuery.data])
  const summary = useMemo(
    () => ({
      present: rows.filter((r) => r.status === 'PRESENT').length,
      late: rows.filter((r) => r.status === 'LATE').length,
      absent: rows.filter((r) => r.status === 'ABSENT').length,
      excused: rows.filter((r) => r.status === 'EXCUSED').length,
    }),
    [rows],
  )

  const cls = classQuery.data

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="נוכחות ואירועי שיעור"
        subtitle={
          cls ? `${cls.subject} · כיתה ${cls.name} · חדר ${cls.room}` : undefined
        }
        actions={
          <div className="flex items-center gap-1.5">
            <Button
              variant="secondary"
              size="icon"
              aria-label="יום קודם"
              onClick={() => setSelectedDate((prev) => shiftIsoDate(prev, -1))}
            >
              <ChevronRight size={16} strokeWidth={1.75} aria-hidden="true" />
            </Button>

            <input
              type="date"
              value={selectedDate}
              onChange={(event) => setSelectedDate(event.target.value)}
              aria-label="בחירת תאריך לדיווח נוכחות"
              className="h-8.5 rounded-control border border-border-input bg-canvas px-2.5 text-[13px] text-ink focus:border-primary focus:outline-none"
            />

            <Button
              variant="secondary"
              size="icon"
              aria-label="יום הבא"
              onClick={() => setSelectedDate((prev) => shiftIsoDate(prev, 1))}
            >
              <ChevronLeft size={16} strokeWidth={1.75} aria-hidden="true" />
            </Button>

            <Button
              variant="ghost"
              size="sm"
              onClick={() => setSelectedDate(getNearestSchoolDay())}
            >
              יום לימודים קרוב
            </Button>
          </div>
        }
      />

      {lessonsQuery.isPending ? (
        <div className="flex flex-col gap-2.5">
          {Array.from({ length: 4 }, (_, index) => (
            <Skeleton key={index} className="h-16 w-full rounded-card" />
          ))}
        </div>
      ) : lessons.length === 0 ? (
        <EmptyState
          icon={CalendarOff}
          title="אין שיעורים מתוכננים ביום זה"
          description="לא נמצאו שיעורים עבור כיתה זו בתאריך שנבחר. ניתן לעבור לתאריך אחר כדי לדווח נוכחות ואירועי שיעור."
          action={
            <Button
              variant="secondary"
              onClick={() => setSelectedDate(getNearestSchoolDay())}
            >
              מעבר ליום הלימודים הקרוב
            </Button>
          }
        />
      ) : (
        <>
          {/* Lesson Slot Pills + Live Attendance Counters */}
          <div className="flex flex-wrap items-center justify-between gap-4">
            <div className="flex flex-wrap items-center gap-2">
              {lessons.map((lesson) => {
                const isActive = lesson.id === activeLessonId
                return (
                  <button
                    key={lesson.id}
                    type="button"
                    onClick={() => setSelectedLessonId(lesson.id)}
                    className={cn(
                      'inline-flex h-8.5 items-center gap-2 rounded-full border px-3.5 text-[13px] font-medium transition-colors',
                      isActive
                        ? 'border-ink bg-ink text-primary-foreground'
                        : 'border-border-input bg-canvas text-ink hover:bg-row-hover',
                    )}
                  >
                    <span>שיעור {lesson.periodNumber}</span>
                    <span className="opacity-80" dir="ltr">
                      {lesson.startTime}–{lesson.endTime}
                    </span>
                  </button>
                )
              })}
            </div>

            <div className="flex flex-wrap items-center gap-3 text-[13px] text-muted">
              <span>
                נוכחים: <strong className="text-ink">{summary.present}</strong>
              </span>
              <span>
                איחורים: <strong className="text-ink">{summary.late}</strong>
              </span>
              <span>
                חיסורים: <strong className="text-ink">{summary.absent}</strong>
              </span>
              {summary.excused > 0 ? (
                <span>
                  מאושרים:{' '}
                  <strong className="text-ink">{summary.excused}</strong>
                </span>
              ) : null}
            </div>
          </div>

          {/* Student Attendance List */}
          {attendanceQuery.isPending ? (
            <div className="flex flex-col gap-2.5">
              {Array.from({ length: 5 }, (_, index) => (
                <Skeleton key={index} className="h-16 w-full rounded-card" />
              ))}
            </div>
          ) : (
            <div className="flex flex-col gap-2.5">
              {rows.map((row) => {
                const [first, ...rest] = row.fullName.split(' ')
                const initials = getInitials(first, rest.join(' '))

                return (
                  <div
                    key={row.studentId}
                    className="flex flex-col gap-3 rounded-card border border-border-card bg-canvas px-5 py-3.5 shadow-card"
                  >
                    <div className="flex flex-wrap items-center justify-between gap-4">
                      <div className="flex min-w-0 items-center gap-3">
                        <span
                          className="flex size-8.5 shrink-0 items-center justify-center rounded-full bg-nav-active text-[12px] font-semibold text-ink"
                          aria-hidden="true"
                        >
                          {initials}
                        </span>
                        <span className="truncate text-[15px] font-medium text-ink">
                          {row.fullName}
                        </span>
                      </div>

                      <div className="flex flex-wrap items-center gap-2">
                        <div
                          role="group"
                          aria-label={`נוכחות עבור ${row.fullName}`}
                          className="flex items-center gap-1"
                        >
                          {ATTENDANCE_OPTIONS.map((option) => {
                            const isSelected = row.status === option.status
                            return (
                              <button
                                key={option.status}
                                type="button"
                                aria-pressed={isSelected}
                                onClick={() =>
                                  updateAttendanceMutation.mutate({
                                    studentId: row.studentId,
                                    status: option.status,
                                  })
                                }
                                className={cn(
                                  'h-8 rounded-control border px-2.5 text-[12px] font-medium transition-colors',
                                  isSelected
                                    ? option.activeClass
                                    : 'border-border-input bg-canvas text-muted hover:bg-row-hover hover:text-ink',
                                )}
                              >
                                {option.label}
                              </button>
                            )
                          })}
                        </div>

                        <AddLessonEventPopover
                          studentName={row.fullName}
                          onAdd={(payload) =>
                            addEventMutation.mutate({
                              studentId: row.studentId,
                              ...payload,
                            })
                          }
                        />
                      </div>
                    </div>

                    {row.events.length > 0 ? (
                      <div className="flex flex-wrap items-center gap-1.5 border-t border-border-divider pt-2.5">
                        {row.events.map((evt) => (
                          <span
                            key={evt.id}
                            className={cn(
                              'inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-[12px] font-medium',
                              evt.type === 'GOOD_WORD'
                                ? 'bg-status-active-bg text-status-active-text'
                                : evt.type === 'DISRUPTION'
                                  ? 'bg-status-rejected-bg text-status-rejected-text'
                                  : 'bg-status-pending-bg text-status-pending-text',
                            )}
                          >
                            <span>
                              {evt.label}
                              {evt.note ? ` — ${evt.note}` : ''}
                            </span>
                            <button
                              type="button"
                              aria-label={`הסרת אירוע ${evt.label}`}
                              onClick={() =>
                                removeEventMutation.mutate({
                                  studentId: row.studentId,
                                  eventId: evt.id,
                                })
                              }
                              className="inline-flex size-4 items-center justify-center rounded-full hover:bg-black/10"
                            >
                              <X size={11} strokeWidth={2} aria-hidden="true" />
                            </button>
                          </span>
                        ))}
                      </div>
                    ) : null}
                  </div>
                )
              })}
            </div>
          )}
        </>
      )}
    </div>
  )
}
