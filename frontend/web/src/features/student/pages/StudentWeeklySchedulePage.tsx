import { useState } from 'react'
import { Calendar, Clock, MapPin, User } from 'lucide-react'
import { useStudentWeeklySchedule } from '@/features/student/queries'
import type {
  ScheduleColorKey,
  ScheduleDayOfWeek,
  StudentLessonBlock,
} from '@/features/student/types'
import { PageHeader } from '@/shared/layout'
import { Button, EmptyState, Modal, Skeleton } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'

const DAYS: readonly { dayOfWeek: ScheduleDayOfWeek; label: string }[] = [
  { dayOfWeek: 0, label: 'יום ראשון' },
  { dayOfWeek: 1, label: 'יום שני' },
  { dayOfWeek: 2, label: 'יום שלישי' },
  { dayOfWeek: 3, label: 'יום רביעי' },
  { dayOfWeek: 4, label: 'יום חמישי' },
  { dayOfWeek: 5, label: 'יום שישי' },
]

const START_HOUR = 8
const END_HOUR = 15
const HOUR_HEIGHT_PX = 96
const HOURS = Array.from(
  { length: END_HOUR - START_HOUR + 1 },
  (_, index) => START_HOUR + index,
)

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

function getDefaultSelectedDay(): ScheduleDayOfWeek {
  const jsDay = new Date().getDay()
  if (jsDay >= 0 && jsDay <= 5) {
    return jsDay as ScheduleDayOfWeek
  }
  return 0
}

function formatTimeRange(
  startHour: number,
  startMinute: number,
  durationMinutes: number,
): string {
  const totalStart = startHour * 60 + startMinute
  const totalEnd = totalStart + durationMinutes
  const formatPart = (mins: number) => {
    const h = Math.floor(mins / 60)
    const m = mins % 60
    return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`
  }
  return `${formatPart(totalStart)}–${formatPart(totalEnd)}`
}

export function StudentWeeklySchedulePage() {
  const scheduleQuery = useStudentWeeklySchedule()
  const [selectedDay, setSelectedDay] = useState<ScheduleDayOfWeek>(
    getDefaultSelectedDay,
  )
  const [selectedLesson, setSelectedLesson] =
    useState<StudentLessonBlock | null>(null)

  const lessons = scheduleQuery.data ?? []
  const totalGridHeight = (END_HOUR - START_HOUR + 0.5) * HOUR_HEIGHT_PX

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="מערכת שעות"
        subtitle="מערכת השיעורים השבועית — לחיצה על שיעור מציגה פרטים מלאים"
      />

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
                const isActive = day.dayOfWeek === selectedDay
                return (
                  <button
                    key={day.dayOfWeek}
                    type="button"
                    onClick={() => setSelectedDay(day.dayOfWeek)}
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
              {HOURS.map((hour) => {
                const topPx = (hour - START_HOUR) * HOUR_HEIGHT_PX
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
                  (lesson) => lesson.dayOfWeek === day.dayOfWeek,
                )

                return (
                  <div key={day.dayOfWeek} className="relative h-full">
                    {dayLessons.map((lesson) => {
                      const startOffsetHours =
                        lesson.startHour -
                        START_HOUR +
                        lesson.startMinute / 60
                      const topPx = startOffsetHours * HOUR_HEIGHT_PX
                      const heightPx = Math.max(
                        68,
                        (lesson.durationMinutes / 60) * HOUR_HEIGHT_PX,
                      )
                      const palette = SUBJECT_BLOCK_STYLES[lesson.colorKey]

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
                            {lesson.subject}
                          </p>
                          <p className="mt-0.5 truncate text-[12px] leading-tight text-ink/85">
                            {lesson.teacherName}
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
        title={selectedLesson?.subject ?? ''}
        description={
          selectedLesson
            ? `${DAYS.find((d) => d.dayOfWeek === selectedLesson.dayOfWeek)?.label ?? ''} · ${formatTimeRange(
                selectedLesson.startHour,
                selectedLesson.startMinute,
                selectedLesson.durationMinutes,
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
              <span>מורה: {selectedLesson.teacherName}</span>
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
                  selectedLesson.startHour,
                  selectedLesson.startMinute,
                  selectedLesson.durationMinutes,
                )}
              </span>
            </div>
            {selectedLesson.notes ? (
              <div className="mt-1 rounded-card border border-border-shell bg-sidebar p-3.5 text-[13px] text-ink">
                <p className="font-semibold text-muted">הערת מורה</p>
                <p className="mt-1">{selectedLesson.notes}</p>
              </div>
            ) : null}
          </div>
        ) : null}
      </Modal>
    </div>
  )
}
