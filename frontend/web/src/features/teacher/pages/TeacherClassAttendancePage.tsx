import { useMemo, useState } from 'react'
import { CalendarOff, ChevronLeft, ChevronRight, X } from 'lucide-react'
import { useParams } from 'react-router-dom'
import { AddLessonEventPopover } from '@/features/teacher/components/AddLessonEventPopover'
import {
  useDeleteLessonEvent,
  useEnsuredLesson,
  useLessonEvents,
  useOfferingLessonTemplates,
  useOfferingStudents,
  useTeacherCourseOfferings,
  useUpsertLessonEvent,
} from '@/features/teacher/queries'
import { useTeacherScope } from '@/features/teacher/useTeacherScope'
import { getErrorMessage, type LessonEventType } from '@/shared/api'
import { PageHeader } from '@/shared/layout'
import {
  AlertBanner,
  Button,
  EmptyState,
  Skeleton,
  StatusBadge,
} from '@/shared/ui'
import { cn } from '@/shared/utils/cn'
import { LESSON_EVENT_TYPE_LABELS } from '@/shared/utils/enums'
import {
  formatFullName,
  formatTimeOnly,
  getInitials,
  toIsoDayOfWeek,
} from '@/shared/utils/formatters'

function toIsoDate(date: Date): string {
  const year = date.getFullYear()
  const month = String(date.getMonth() + 1).padStart(2, '0')
  const day = String(date.getDate()).padStart(2, '0')
  return `${year}-${month}-${day}`
}

function shiftIsoDate(isoDate: string, deltaDays: number): string {
  const date = new Date(`${isoDate}T00:00:00`)
  date.setDate(date.getDate() + deltaDays)
  return toIsoDate(date)
}

function findNextDateForIsoDays(
  fromIsoDate: string,
  allowedIsoDays: ReadonlySet<number>,
): string | null {
  if (allowedIsoDays.size === 0) return null
  const base = new Date(`${fromIsoDate}T00:00:00`)
  for (let offset = 1; offset <= 7; offset += 1) {
    const candidate = new Date(base)
    candidate.setDate(base.getDate() + offset)
    if (allowedIsoDays.has(toIsoDayOfWeek(candidate))) {
      return toIsoDate(candidate)
    }
  }
  return null
}

export function TeacherClassAttendancePage() {
  const { classId = '' } = useParams<{ classId: string }>()
  const { scope } = useTeacherScope()
  const [selectedDate, setSelectedDate] = useState<string>(() =>
    toIsoDate(new Date()),
  )
  const [selectedTemplateId, setSelectedTemplateId] = useState<number | null>(
    null,
  )
  const [actionError, setActionError] = useState<string | null>(null)

  const offeringsQuery = useTeacherCourseOfferings(scope)
  const studentsQuery = useOfferingStudents(scope, classId)
  const templatesQuery = useOfferingLessonTemplates(scope, classId)

  const offering = (offeringsQuery.data ?? []).find((o) => o.id === classId)
  const allTemplates = useMemo(
    () => templatesQuery.data ?? [],
    [templatesQuery.data],
  )
  const selectedIsoDay = toIsoDayOfWeek(new Date(`${selectedDate}T00:00:00`))

  const dayTemplates = useMemo(
    () =>
      allTemplates
        .filter((t) => t.dayOfTheWeek === selectedIsoDay)
        .sort((a, b) => a.startTime.localeCompare(b.startTime)),
    [allTemplates, selectedIsoDay],
  )

  const activeTemplate = useMemo(() => {
    if (dayTemplates.length === 0) return null
    if (selectedTemplateId !== null) {
      const match = dayTemplates.find((t) => t.id === selectedTemplateId)
      if (match) return match
    }
    return dayTemplates[0]
  }, [dayTemplates, selectedTemplateId])

  const ensurePayload = useMemo(
    () =>
      activeTemplate
        ? {
            dayOfTheWeek: activeTemplate.dayOfTheWeek,
            startTime: activeTemplate.startTime,
            endTime: activeTemplate.endTime,
            date: selectedDate,
          }
        : null,
    [activeTemplate, selectedDate],
  )

  const ensuredLessonQuery = useEnsuredLesson(scope, classId, ensurePayload)
  const lessonId = ensuredLessonQuery.data?.id ?? ''
  const eventsQuery = useLessonEvents(scope, classId, lessonId)

  const upsertEventMutation = useUpsertLessonEvent(scope, classId, lessonId)
  const deleteEventMutation = useDeleteLessonEvent(scope, classId, lessonId)

  const students = useMemo(
    () => studentsQuery.data ?? [],
    [studentsQuery.data],
  )
  const events = useMemo(() => eventsQuery.data ?? [], [eventsQuery.data])

  const eventByStudentId = useMemo(() => {
    const map = new Map<string, (typeof events)[number]>()
    for (const evt of events) {
      map.set(evt.studentId, evt)
    }
    return map
  }, [events])

  const summary = useMemo(() => {
    let absent = 0
    let late = 0
    for (const evt of events) {
      if (evt.type === 'ABSENT') absent += 1
      else if (evt.type === 'LATE') late += 1
    }
    const present = Math.max(0, students.length - absent - late)
    return { present, late, absent }
  }, [events, students.length])

  const allowedIsoDays = useMemo(
    () => new Set(allTemplates.map((t) => t.dayOfTheWeek)),
    [allTemplates],
  )
  const nextScheduledDate = useMemo(
    () => findNextDateForIsoDays(selectedDate, allowedIsoDays),
    [selectedDate, allowedIsoDays],
  )

  const handleSetEvent = async (studentId: string, type: LessonEventType) => {
    setActionError(null)
    try {
      await upsertEventMutation.mutateAsync({ studentId, type })
    } catch (error) {
      setActionError(getErrorMessage(error))
    }
  }

  const handleMarkPresent = async (eventId: number) => {
    setActionError(null)
    try {
      await deleteEventMutation.mutateAsync(eventId)
    } catch (error) {
      setActionError(getErrorMessage(error))
    }
  }

  const isMutating =
    upsertEventMutation.isPending || deleteEventMutation.isPending

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="נוכחות ואירועי שיעור"
        subtitle={
          offering
            ? `${offering.courseName} · ${offering.name} · ${offering.studentCount} תלמידים`
            : undefined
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
              onClick={() => setSelectedDate(toIsoDate(new Date()))}
            >
              היום
            </Button>
          </div>
        }
      />

      {actionError ? <AlertBanner tone="error">{actionError}</AlertBanner> : null}

      {templatesQuery.isError ? (
        <AlertBanner
          tone="error"
          title="שגיאה בטעינת מערכת השיעורים"
          action={
            <Button
              variant="secondary"
              size="sm"
              onClick={() => void templatesQuery.refetch()}
            >
              נסה שוב
            </Button>
          }
        >
          {getErrorMessage(templatesQuery.error)}
        </AlertBanner>
      ) : templatesQuery.isPending ? (
        <div className="flex flex-col gap-2.5">
          {Array.from({ length: 4 }, (_, index) => (
            <Skeleton key={index} className="h-16 w-full rounded-card" />
          ))}
        </div>
      ) : dayTemplates.length === 0 ? (
        <EmptyState
          icon={CalendarOff}
          title="אין שיעורים מתוכננים ביום זה"
          description="לא נמצאו תבניות שיעור עבור קבוצה זו ביום שנבחר. ניתן לעבור לתאריך אחר כדי לדווח נוכחות."
          action={
            nextScheduledDate ? (
              <Button
                variant="secondary"
                onClick={() => setSelectedDate(nextScheduledDate)}
              >
                מעבר לשיעור הקרוב ({nextScheduledDate})
              </Button>
            ) : undefined
          }
        />
      ) : (
        <>
          <div className="flex flex-wrap items-center justify-between gap-4">
            <div className="flex flex-wrap items-center gap-2">
              {dayTemplates.map((template, index) => {
                const isActive = template.id === activeTemplate?.id
                return (
                  <button
                    key={template.id}
                    type="button"
                    onClick={() => setSelectedTemplateId(template.id)}
                    className={cn(
                      'inline-flex h-8.5 items-center gap-2 rounded-full border px-3.5 text-[13px] font-medium transition-colors',
                      isActive
                        ? 'border-ink bg-ink text-primary-foreground'
                        : 'border-border-input bg-canvas text-ink hover:bg-row-hover',
                    )}
                  >
                    <span>שיעור {index + 1}</span>
                    <span className="opacity-80" dir="ltr">
                      {formatTimeOnly(template.startTime)}–
                      {formatTimeOnly(template.endTime)}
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
            </div>
          </div>

          {ensuredLessonQuery.isError ? (
            <AlertBanner tone="error">
              {getErrorMessage(ensuredLessonQuery.error)}
            </AlertBanner>
          ) : studentsQuery.isError ? (
            <AlertBanner tone="error">
              {getErrorMessage(studentsQuery.error)}
            </AlertBanner>
          ) : ensuredLessonQuery.isPending ||
            studentsQuery.isPending ||
            eventsQuery.isPending ? (
            <div className="flex flex-col gap-2.5">
              {Array.from({ length: 5 }, (_, index) => (
                <Skeleton key={index} className="h-16 w-full rounded-card" />
              ))}
            </div>
          ) : students.length === 0 ? (
            <EmptyState
              title="אין תלמידים רשומים בקבוצה"
              description="טרם שויכו תלמידים לקבוצת לימוד זו."
            />
          ) : (
            <div className="flex flex-col gap-2.5">
              {students.map((student) => {
                const fullName = formatFullName(
                  student.firstName,
                  student.lastName,
                )
                const initials = getInitials(
                  student.firstName,
                  student.lastName,
                )
                const existingEvent = eventByStudentId.get(student.id)
                const currentStatus = existingEvent
                  ? existingEvent.type
                  : 'PRESENT'

                return (
                  <div
                    key={student.id}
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
                        <div className="min-w-0">
                          <p className="truncate text-[15px] font-medium text-ink">
                            {fullName}
                          </p>
                          {student.homeroom ? (
                            <p className="text-[12px] text-muted">
                              כיתת אם: {student.homeroom}
                            </p>
                          ) : null}
                        </div>
                      </div>

                      <div className="flex flex-wrap items-center gap-2">
                        <div
                          role="group"
                          aria-label={`נוכחות עבור ${fullName}`}
                          className="flex items-center gap-1"
                        >
                          <button
                            type="button"
                            disabled={isMutating}
                            aria-pressed={currentStatus === 'PRESENT'}
                            onClick={() => {
                              if (existingEvent) {
                                void handleMarkPresent(existingEvent.id)
                              }
                            }}
                            className={cn(
                              'h-8 rounded-control border px-2.5 text-[12px] font-medium transition-colors',
                              currentStatus === 'PRESENT'
                                ? 'border-status-active-dot/40 bg-status-active-bg text-status-active-text'
                                : 'border-border-input bg-canvas text-muted hover:bg-row-hover hover:text-ink',
                            )}
                          >
                            נוכח
                          </button>

                          <button
                            type="button"
                            disabled={isMutating}
                            aria-pressed={currentStatus === 'LATE'}
                            onClick={() =>
                              void handleSetEvent(student.id, 'LATE')
                            }
                            className={cn(
                              'h-8 rounded-control border px-2.5 text-[12px] font-medium transition-colors',
                              currentStatus === 'LATE'
                                ? 'border-status-pending-dot/40 bg-status-pending-bg text-status-pending-text'
                                : 'border-border-input bg-canvas text-muted hover:bg-row-hover hover:text-ink',
                            )}
                          >
                            איחור
                          </button>

                          <button
                            type="button"
                            disabled={isMutating}
                            aria-pressed={currentStatus === 'ABSENT'}
                            onClick={() =>
                              void handleSetEvent(student.id, 'ABSENT')
                            }
                            className={cn(
                              'h-8 rounded-control border px-2.5 text-[12px] font-medium transition-colors',
                              currentStatus === 'ABSENT'
                                ? 'border-status-rejected-dot/40 bg-status-rejected-bg text-status-rejected-text'
                                : 'border-border-input bg-canvas text-muted hover:bg-row-hover hover:text-ink',
                            )}
                          >
                            חיסור
                          </button>
                        </div>

                        <AddLessonEventPopover
                          studentName={fullName}
                          currentType={existingEvent?.type}
                          disabled={isMutating}
                          onSelect={(type) =>
                            void handleSetEvent(student.id, type)
                          }
                        />
                      </div>
                    </div>

                    {existingEvent ? (
                      <div className="flex flex-wrap items-center gap-2 border-t border-border-divider pt-2.5">
                        <span
                          className={cn(
                            'inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-[12px] font-medium',
                            existingEvent.type === 'ABSENT'
                              ? 'bg-status-rejected-bg text-status-rejected-text'
                              : 'bg-status-pending-bg text-status-pending-text',
                          )}
                        >
                          <span>
                            {LESSON_EVENT_TYPE_LABELS[existingEvent.type]}
                          </span>
                          <button
                            type="button"
                            aria-label="הסרת אירוע והחזרה לנוכח"
                            disabled={isMutating}
                            onClick={() =>
                              void handleMarkPresent(existingEvent.id)
                            }
                            className="inline-flex size-4 items-center justify-center rounded-full hover:bg-black/10"
                          >
                            <X size={11} strokeWidth={2} aria-hidden="true" />
                          </button>
                        </span>

                        {existingEvent.isJustified ? (
                          <StatusBadge tone="active" label="מוצדק" withDot />
                        ) : null}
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
