import { useMemo, useState } from 'react'
import { Calendar, Clock, MapPin, User } from 'lucide-react'
import { useStudentSchedule } from '@/features/student/queries'
import type {
  ScheduleColorKey,
  StudentScheduleItemResponse,
} from '@/features/student/types'
import { useStudentScope } from '@/features/student/useStudentScope'
import { getErrorMessage } from '@/shared/api'
import { PageHeader } from '@/shared/layout'
import { AlertBanner, Button, EmptyState, Modal, Skeleton } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'
import { formatTimeOnly, toIsoDayOfWeek } from '@/shared/utils/formatters'

/**
 * Israeli Sunday–Friday school week mapped to ISO day-of-week numbers
 * matching LessonTemplate.DayOfWeek (1 = Monday ... 7 = Sunday).
 */
const DAYS: readonly { isoDay: number; label: string }[] = [
  { isoDay: 7, label: 'יום ראשון' },
  { isoDay: 1, label: 'יום שני' },
  { isoDay: 2, label: 'יום שלישי' },
  { isoDay: 3, label: 'יום רביעי' },
  { isoDay: 4, label: 'יום חמישי' },
  { isoDay: 5, label: 'יום שישי' },
]

const COLOR_KEYS: readonly ScheduleColorKey[] = [
  'rose',
  'amber',
  'mint',
  'sky',
  'lilac',
]

const SUBJECT_BLOCK_STYLES: Record<
  ScheduleColorKey,
  { surface: string; accent: string }
> = {
  rose: { surface: 'bg-[#ffa5ba]', accent: 'bg-[#ef476f]' },
  amber: { surface: 'bg-[#ffeaba]', accent: 'bg-[#ffd166]' },
  mint: { surface: 'bg-[#7cffdc]', accent: 'bg-[#06d6a0]' },
  sky: { surface: 'bg-[#8ae2ff]', accent: 'bg-[#27a8d3]' },
  lilac: { surface: 'bg-[#e28aff]', accent: 'bg-[#a52fcc]' },
}

const DEFAULT_START_HOUR = 8
const DEFAULT_END_HOUR = 15
const HOUR_HEIGHT_PX = 96

function getDefaultSelectedIsoDay(): number {
  const isoDay = toIsoDayOfWeek(new Date())
  return isoDay === 6 ? 7 : isoDay
}

function getColorKeyForCourse(courseName: string): ScheduleColorKey {
  let hash = 0
  for (let i = 0; i < courseName.length; i += 1) {
    hash = (hash * 31 + courseName.charCodeAt(i)) | 0
  }
  const index = Math.abs(hash) % COLOR_KEYS.length
  return COLOR_KEYS[index] ?? 'sky'
}

function parseTimeToMinutes(value: string): number {
  const match = value.match(/^(\d{1,2}):(\d{2})/)
  if (!match) return DEFAULT_START_HOUR * 60
  const hours = Number(match[1])
  const minutes = Number(match[2])
  return hours * 60 + minutes
}

function formatTimeRange(startTime: string, endTime: string): string {
  return `${formatTimeOnly(startTime)}–${formatTimeOnly(endTime)}`
}

export function StudentWeeklySchedulePage() {
  const { scope } = useStudentScope()
  const scheduleQuery = useStudentSchedule(scope)
  const [selectedIsoDay, setSelectedIsoDay] = useState<number>(
    getDefaultSelectedIsoDay,
  )
  const [selectedLesson, setSelectedLesson] =
    useState<StudentScheduleItemResponse | null>(null)

  const lessons = useMemo(() => scheduleQuery.data ?? [], [scheduleQuery.data])

  const { startHour, endHour, hours } = useMemo(() => {
    let minHour = DEFAULT_START_HOUR
    let maxHour = DEFAULT_END_HOUR

    for (const lesson of lessons) {
      const startMins = parseTimeToMinutes(lesson.startTime)
      const endMins = parseTimeToMinutes(lesson.endTime)
      minHour = Math.min(minHour, Math.floor(startMins / 60))
      maxHour = Math.max(maxHour, Math.ceil(endMins / 60))
    }

    const hourList = Array.from(
      { length: maxHour - minHour + 1 },
      (_, index) => minHour + index,
    )
    return { startHour: minHour, endHour: maxHour, hours: hourList }
  }, [lessons])

  const totalGridHeight = (endHour - startHour + 0.5) * HOUR_HEIGHT_PX

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="מערכת שעות"
        subtitle="מערכת השיעורים השבועית — לחיצה על שיעור מציגה פרטים מלאים"
      />

      {scheduleQuery.isError ? (
        <AlertBanner tone="error">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <span>{getErrorMessage(scheduleQuery.error)}</span>
            <Button
              variant="secondary"
              size="sm"
              onClick={() => void scheduleQuery.refetch()}
            >
              ניסיון חוזר
            </Button>
          </div>
        </AlertBanner>
      ) : null}

      {scheduleQuery.isPending ? (
        <Skeleton className="h-140 w-full rounded-card" />
      ) : lessons.length === 0 ? (
        <EmptyState
          icon={Calendar}
          title="אין שיעורים במערכת"
          description="מערכת השעות השבועית עדיין לא פורסמה."
        />
      ) : (
        <div className="overflow-x-auto pb-2">
          <div className="min-w-220">
            {/* Day Header Pills */}
            <div className="mb-4 grid grid-cols-[52px_repeat(6,minmax(0,1fr))] items-center gap-2.5">
              <div />
              {DAYS.map((day) => {
                const isActive = day.isoDay === selectedIsoDay
                return (
                  <button
                    key={day.isoDay}
                    type="button"
                    onClick={() => setSelectedIsoDay(day.isoDay)}
                    className={cn(
                      'flex h-16 items-center justify-center rounded-card border text-[18px] font-semibold transition-colors duration-150',
                      isActive
                        ? 'border-ink bg-ink text-primary-foreground'
                        : 'border-border-shell bg-canvas text-ink hover:bg-row-hover',
                    )}
                  >
                    {day.label}
                  </button>
                )
              })}
            </div>

            {/* Time Axis + Day Columns */}
            <div
              className="relative grid grid-cols-[52px_repeat(6,minmax(0,1fr))] gap-2.5"
              style={{ height: `${totalGridHeight}px` }}
            >
              {/* Horizontal Hour Gridlines */}
              {hours.map((hour) => {
                const topPx = (hour - startHour) * HOUR_HEIGHT_PX
                return (
                  <div
                    key={hour}
                    aria-hidden="true"
                    className="pointer-events-none absolute inset-x-0 flex items-start"
                    style={{ top: `${topPx}px` }}
                  >
                    <span
                      className="w-13 pe-2 text-end text-[12px] text-muted tabular-nums"
                      dir="ltr"
                    >
                      {hour}:00
                    </span>
                    <div className="mt-2 h-0.75 flex-1 rounded-full bg-nav-active" />
                  </div>
                )
              })}

              {/* Spacer for time axis */}
              <div />

              {/* 6 Day Columns */}
              {DAYS.map((day) => {
                const dayLessons = lessons.filter(
                  (lesson) => lesson.dayOfTheWeek === day.isoDay,
                )

                return (
                  <div key={day.isoDay} className="relative h-full">
                    {dayLessons.map((lesson) => {
                      const startMins = parseTimeToMinutes(lesson.startTime)
                      const endMins = parseTimeToMinutes(lesson.endTime)
                      const durationMinutes = Math.max(30, endMins - startMins)
                      const startOffsetHours = startMins / 60 - startHour
                      const topPx = startOffsetHours * HOUR_HEIGHT_PX
                      const heightPx = Math.max(
                        68,
                        (durationMinutes / 60) * HOUR_HEIGHT_PX,
                      )
                      const palette =
                        SUBJECT_BLOCK_STYLES[
                          getColorKeyForCourse(lesson.courseName)
                        ]

                      return (
                        <button
                          key={lesson.id}
                          type="button"
                          onClick={() => setSelectedLesson(lesson)}
                          style={{
                            top: `${topPx}px`,
                            height: `${heightPx}px`,
                          }}
                          className={cn(
                            'group absolute inset-x-0 overflow-hidden rounded-card ps-3.5 pe-2.5 py-2 text-start text-ink transition-transform duration-150 hover:z-10 hover:scale-[1.01] hover:shadow-card-hover',
                            palette.surface,
                          )}
                        >
                          <span
                            aria-hidden="true"
                            className={cn(
                              'absolute inset-y-0 start-0 w-1.75',
                              palette.accent,
                            )}
                          />
                          <p className="truncate text-[15px] leading-snug font-semibold text-ink">
                            {lesson.courseName}
                          </p>
                          <p className="mt-0.5 truncate text-[12px] leading-tight text-ink/85">
                            {lesson.instructorName}
                          </p>
                          <p className="mt-0.5 truncate text-[12px] leading-tight text-ink/75">
                            חדר: {lesson.room}
                          </p>
                        </button>
                      )
                    })}
                  </div>
                )
              })}
            </div>
          </div>
        </div>
      )}

      <Modal
        open={Boolean(selectedLesson)}
        onOpenChange={(open) => {
          if (!open) setSelectedLesson(null)
        }}
        title={selectedLesson?.courseName ?? ''}
        description={
          selectedLesson
            ? `${DAYS.find((d) => d.isoDay === selectedLesson.dayOfTheWeek)?.label ?? ''} · ${formatTimeRange(
                selectedLesson.startTime,
                selectedLesson.endTime,
              )}`
            : undefined
        }
        size="sm"
        footer={
          <Button variant="secondary" onClick={() => setSelectedLesson(null)}>
            סגירה
          </Button>
        }
      >
        {selectedLesson ? (
          <div className="flex flex-col gap-3.5 text-[14px]">
            <div className="flex items-center gap-2.5 text-ink">
              <User
                size={16}
                strokeWidth={1.75}
                className="text-muted"
                aria-hidden="true"
              />
              <span>מורה: {selectedLesson.instructorName}</span>
            </div>
            <div className="flex items-center gap-2.5 text-ink">
              <MapPin
                size={16}
                strokeWidth={1.75}
                className="text-muted"
                aria-hidden="true"
              />
              <span>חדר: {selectedLesson.room}</span>
            </div>
            <div className="flex items-center gap-2.5 text-ink">
              <Clock
                size={16}
                strokeWidth={1.75}
                className="text-muted"
                aria-hidden="true"
              />
              <span dir="ltr">
                {formatTimeRange(
                  selectedLesson.startTime,
                  selectedLesson.endTime,
                )}
              </span>
            </div>
          </div>
        ) : null}
      </Modal>
    </div>
  )
}
