import { useMemo, useState } from 'react'
import { ClipboardList } from 'lucide-react'
import {
  useStudentLessonEvents,
  useSubmitStudentJustification,
} from '@/features/student/queries'
import type { StudentLessonEventResponse } from '@/features/student/types'
import { useStudentScope } from '@/features/student/useStudentScope'
import { getErrorMessage, type LessonEventType } from '@/shared/api'
import { PageHeader } from '@/shared/layout'
import {
  AlertBanner,
  Button,
  EmptyState,
  FilterPills,
  FormField,
  Modal,
  PaginationBar,
  Skeleton,
  StatusBadge,
  Textarea,
} from '@/shared/ui'
import { LESSON_EVENT_TYPE_LABELS } from '@/shared/utils/enums'
import { formatTimeOnly } from '@/shared/utils/formatters'

type EventFilter = 'ALL' | LessonEventType

const PAGE_SIZE = 20
const MAX_MESSAGE_LENGTH = 1000

function formatHebrewDateHeading(isoDate: string): string {
  const date = new Date(`${isoDate}T00:00:00`)
  if (Number.isNaN(date.getTime())) return isoDate
  const weekday = new Intl.DateTimeFormat('he-IL', {
    weekday: 'long',
  }).format(date)
  const formatted = new Intl.DateTimeFormat('he-IL', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  }).format(date)
  return `${weekday}, ${formatted}`
}

export function StudentLessonEventsPage() {
  const { scope } = useStudentScope()
  const [page, setPage] = useState(1)
  const [typeFilter, setTypeFilter] = useState<EventFilter>('ALL')
  const [selectedEvent, setSelectedEvent] =
    useState<StudentLessonEventResponse | null>(null)
  const [message, setMessage] = useState('')
  const [messageError, setMessageError] = useState<string | null>(null)
  const [feedback, setFeedback] = useState<string | null>(null)
  const [submittedEventIds, setSubmittedEventIds] = useState<Set<number>>(
    () => new Set(),
  )

  const eventsQuery = useStudentLessonEvents(scope, { page, limit: PAGE_SIZE })
  const submitJustificationMutation = useSubmitStudentJustification(scope)

  const events = useMemo(
    () => eventsQuery.data?.items ?? [],
    [eventsQuery.data?.items],
  )

  const filtered = useMemo(() => {
    if (typeFilter === 'ALL') return events
    return events.filter((event) => event.type === typeFilter)
  }, [events, typeFilter])

  const groupedByDate = useMemo(() => {
    const groups = new Map<string, StudentLessonEventResponse[]>()
    for (const item of filtered) {
      const existing = groups.get(item.lesson.date)
      if (existing) {
        existing.push(item)
      } else {
        groups.set(item.lesson.date, [item])
      }
    }
    return Array.from(groups.entries()).sort(([a], [b]) => b.localeCompare(a))
  }, [filtered])

  const handleCloseModal = (open: boolean) => {
    if (!open) {
      setSelectedEvent(null)
      setMessage('')
      setMessageError(null)
    }
  }

  const handleSubmitJustification = async () => {
    if (!selectedEvent) return
    const trimmed = message.trim()
    if (!trimmed) {
      setMessageError('יש להזין סיבה לבקשת ההצדקה.')
      return
    }
    setMessageError(null)
    try {
      await submitJustificationMutation.mutateAsync({
        eventId: selectedEvent.id,
        payload: { message: trimmed },
      })
      setSubmittedEventIds((prev) => {
        const next = new Set(prev)
        next.add(selectedEvent.id)
        return next
      })
      const typeLabel =
        LESSON_EVENT_TYPE_LABELS[selectedEvent.type] ?? selectedEvent.type
      setFeedback(
        `בקשת ההצדקה עבור ${typeLabel} בשיעור ${selectedEvent.lesson.courseName} נשלחה למורה.`,
      )
      handleCloseModal(false)
    } catch (error) {
      setMessageError(getErrorMessage(error))
    }
  }

  const totalItems = eventsQuery.data?.total ?? 0
  const totalPages = Math.max(1, Math.ceil(totalItems / PAGE_SIZE))

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="אירועי שיעור"
        subtitle="חיסורים ואיחורים שנרשמו בשיעורים והגשת בקשות הצדקה"
      />

      {feedback ? <AlertBanner tone="success">{feedback}</AlertBanner> : null}

      {eventsQuery.isError ? (
        <AlertBanner tone="error">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <span>{getErrorMessage(eventsQuery.error)}</span>
            <Button
              variant="secondary"
              size="sm"
              onClick={() => void eventsQuery.refetch()}
            >
              ניסיון חוזר
            </Button>
          </div>
        </AlertBanner>
      ) : null}

      <FilterPills<EventFilter>
        ariaLabel="סינון אירועי שיעור לפי סוג"
        value={typeFilter}
        onChange={setTypeFilter}
        options={[
          { value: 'ALL', label: 'הכל', count: events.length },
          {
            value: 'ABSENT',
            label: LESSON_EVENT_TYPE_LABELS.ABSENT,
            count: events.filter((e) => e.type === 'ABSENT').length,
          },
          {
            value: 'LATE',
            label: LESSON_EVENT_TYPE_LABELS.LATE,
            count: events.filter((e) => e.type === 'LATE').length,
          },
        ]}
      />

      {eventsQuery.isPending ? (
        <div className="flex flex-col gap-3">
          {Array.from({ length: 4 }, (_, index) => (
            <Skeleton key={index} className="h-20 w-full rounded-card" />
          ))}
        </div>
      ) : groupedByDate.length === 0 ? (
        <EmptyState
          icon={ClipboardList}
          title="אין אירועי שיעור להצגה"
          description="לא נרשמו אירועי שיעור עבור הסינון שנבחר."
        />
      ) : (
        <div className="flex flex-col gap-8">
          {groupedByDate.map(([date, items]) => (
            <section key={date} className="flex flex-col">
              <h2 className="pb-3 text-[18px] font-medium text-ink">
                {formatHebrewDateHeading(date)}
              </h2>

              <div className="divide-y divide-border-divider border-t border-b border-border-divider">
                {items.map((event) => {
                  const typeLabel =
                    LESSON_EVENT_TYPE_LABELS[event.type] ?? event.type
                  const wasSubmitted = submittedEventIds.has(event.id)

                  return (
                    <div
                      key={event.id}
                      className="flex flex-wrap items-center justify-between gap-4 py-4"
                    >
                      <div className="min-w-0">
                        <p className="text-[19px] leading-snug font-semibold text-ink">
                          {typeLabel}
                        </p>
                        <p className="mt-1 text-[14px] text-muted">
                          {event.lesson.courseName} -{' '}
                          {event.lesson.instructorName}
                        </p>
                        <p className="mt-0.5 text-[13px] text-muted">
                          שעה{' '}
                          <span dir="ltr" className="tabular-nums">
                            {formatTimeOnly(event.lesson.startTime)}
                          </span>
                        </p>
                      </div>

                      <div className="shrink-0">
                        {event.isJustified ? (
                          <StatusBadge
                            tone="active"
                            label="הצדקה אושרה"
                            withDot
                          />
                        ) : wasSubmitted ? (
                          <span className="inline-flex h-9 items-center justify-center rounded-card bg-[#aecef8] px-4 text-[14px] font-semibold text-white">
                            נשלחה בקשה
                          </span>
                        ) : (
                          <Button
                            onClick={() => {
                              setFeedback(null)
                              setSelectedEvent(event)
                            }}
                          >
                            בקשת הצדקה
                          </Button>
                        )}
                      </div>
                    </div>
                  )
                })}
              </div>
            </section>
          ))}

          {totalPages > 1 ? (
            <PaginationBar
              page={page}
              totalPages={totalPages}
              summary={`סה״כ ${totalItems} אירועים`}
              onPageChange={(nextPage) => {
                setPage(nextPage)
                setTypeFilter('ALL')
              }}
            />
          ) : null}
        </div>
      )}

      <Modal
        open={Boolean(selectedEvent)}
        onOpenChange={handleCloseModal}
        title="בקשת הצדקה"
        description={
          selectedEvent
            ? `${LESSON_EVENT_TYPE_LABELS[selectedEvent.type] ?? selectedEvent.type} · ${selectedEvent.lesson.courseName} (${formatTimeOnly(selectedEvent.lesson.startTime)})`
            : undefined
        }
        size="sm"
        footer={
          <>
            <Button
              variant="secondary"
              onClick={() => handleCloseModal(false)}
            >
              ביטול
            </Button>
            <Button
              loading={submitJustificationMutation.isPending}
              onClick={() => void handleSubmitJustification()}
            >
              שליחת בקשה
            </Button>
          </>
        }
      >
        <div className="flex flex-col gap-3">
          <FormField
            label="סיבת ההצדקה"
            htmlFor="student-justification-message"
            required
            error={messageError ?? undefined}
          >
            <Textarea
              id="student-justification-message"
              value={message}
              maxLength={MAX_MESSAGE_LENGTH}
              hasError={Boolean(messageError)}
              placeholder="פרט/י את סיבת החיסור או האיחור (לדוגמה: בדיקה רפואית, אירוע משפחתי)..."
              onChange={(event) => {
                setMessage(event.target.value)
                if (messageError) setMessageError(null)
              }}
            />
          </FormField>
          <p className="text-end text-[12px] text-placeholder" dir="ltr">
            {message.length} / {MAX_MESSAGE_LENGTH}
          </p>
        </div>
      </Modal>
    </div>
  )
}
