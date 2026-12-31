import { useMemo, useState } from 'react'
import { ClipboardList } from 'lucide-react'
import {
  useStudentLessonEvents,
  useSubmitStudentJustification,
} from '@/features/student/queries'
import type {
  LessonEventType,
  StudentLessonEvent,
} from '@/features/student/types'
import { getErrorMessage } from '@/shared/api'
import { PageHeader } from '@/shared/layout'
import {
  AlertBanner,
  Button,
  EmptyState,
  FilterPills,
  FormField,
  Modal,
  Skeleton,
  StatusBadge,
  Textarea,
} from '@/shared/ui'

type EventFilter = 'ALL' | LessonEventType

const MAX_REASON_LENGTH = 400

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
  const eventsQuery = useStudentLessonEvents()
  const submitJustificationMutation = useSubmitStudentJustification()

  const [typeFilter, setTypeFilter] = useState<EventFilter>('ALL')
  const [selectedEvent, setSelectedEvent] =
    useState<StudentLessonEvent | null>(null)
  const [reason, setReason] = useState('')
  const [reasonError, setReasonError] = useState<string | null>(null)
  const [feedback, setFeedback] = useState<string | null>(null)

  const events = useMemo(() => eventsQuery.data ?? [], [eventsQuery.data])

  const filtered = useMemo(() => {
    if (typeFilter === 'ALL') return events
    return events.filter((event) => event.type === typeFilter)
  }, [events, typeFilter])

  const groupedByDate = useMemo(() => {
    const groups = new Map<string, StudentLessonEvent[]>()
    for (const item of filtered) {
      const existing = groups.get(item.date)
      if (existing) {
        existing.push(item)
      } else {
        groups.set(item.date, [item])
      }
    }
    return Array.from(groups.entries()).sort(([a], [b]) => b.localeCompare(a))
  }, [filtered])

  const handleCloseModal = (open: boolean) => {
    if (!open) {
      setSelectedEvent(null)
      setReason('')
      setReasonError(null)
    }
  }

  const handleSubmitJustification = async () => {
    if (!selectedEvent) return
    const trimmed = reason.trim()
    if (!trimmed) {
      setReasonError('יש להזין סיבה לבקשת ההצדקה.')
      return
    }
    setReasonError(null)
    try {
      await submitJustificationMutation.mutateAsync({
        eventId: selectedEvent.id,
        reason: trimmed,
      })
      setFeedback(
        `בקשת ההצדקה עבור ${selectedEvent.typeLabel} בשיעור ${selectedEvent.subject} נשלחה למורה.`,
      )
      handleCloseModal(false)
    } catch (error) {
      setReasonError(getErrorMessage(error))
    }
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="אירועי שיעור"
        subtitle="חיסורים, איחורים ומילים טובות שנרשמו בשיעורים"
      />

      {feedback ? <AlertBanner tone="success">{feedback}</AlertBanner> : null}

      <FilterPills<EventFilter>
        ariaLabel="סינון אירועי שיעור לפי סוג"
        value={typeFilter}
        onChange={setTypeFilter}
        options={[
          { value: 'ALL', label: 'הכל', count: events.length },
          {
            value: 'ABSENCE',
            label: 'חיסור',
            count: events.filter((e) => e.type === 'ABSENCE').length,
          },
          {
            value: 'LATE',
            label: 'איחור',
            count: events.filter((e) => e.type === 'LATE').length,
          },
          {
            value: 'GOOD_WORD',
            label: 'מילה טובה',
            count: events.filter((e) => e.type === 'GOOD_WORD').length,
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
                  const isJustifiable =
                    event.type === 'ABSENCE' || event.type === 'LATE'

                  return (
                    <div
                      key={event.id}
                      className="flex flex-wrap items-center justify-between gap-4 py-4"
                    >
                      <div className="min-w-0">
                        <p className="text-[19px] leading-snug font-semibold text-ink">
                          {event.typeLabel}
                        </p>
                        <p className="mt-1 text-[14px] text-muted">
                          {event.subject} - {event.teacherName}
                        </p>
                        <p className="mt-0.5 text-[13px] text-muted">
                          שיעור {event.periodNumber}
                          {event.notes ? ` · ${event.notes}` : ''}
                        </p>
                      </div>

                      <div className="shrink-0">
                        {event.type === 'GOOD_WORD' ? (
                          <StatusBadge tone="active" label="חיזוק חיובי" />
                        ) : event.justificationStatus === 'PENDING' ? (
                          <span className="inline-flex h-9 items-center justify-center rounded-card bg-[#aecef8] px-4 text-[14px] font-semibold text-white">
                            נשלחה בקשה
                          </span>
                        ) : event.justificationStatus === 'APPROVED' ? (
                          <StatusBadge
                            tone="active"
                            label="הצדקה אושרה"
                            withDot
                          />
                        ) : event.justificationStatus === 'REJECTED' ? (
                          <StatusBadge
                            tone="rejected"
                            label="הצדקה נדחתה"
                            withDot
                          />
                        ) : isJustifiable ? (
                          <Button
                            onClick={() => {
                              setFeedback(null)
                              setSelectedEvent(event)
                            }}
                          >
                            בקשת הצדקה
                          </Button>
                        ) : null}
                      </div>
                    </div>
                  )
                })}
              </div>
            </section>
          ))}
        </div>
      )}

      <Modal
        open={Boolean(selectedEvent)}
        onOpenChange={handleCloseModal}
        title="בקשת הצדקה"
        description={
          selectedEvent
            ? `${selectedEvent.typeLabel} · ${selectedEvent.subject} (שיעור ${selectedEvent.periodNumber})`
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
            htmlFor="student-justification-reason"
            required
            error={reasonError ?? undefined}
          >
            <Textarea
              id="student-justification-reason"
              value={reason}
              maxLength={MAX_REASON_LENGTH}
              hasError={Boolean(reasonError)}
              placeholder="פרט/י את סיבת החיסור או האיחור (לדוגמה: בדיקה רפואית, אירוע משפחתי)..."
              onChange={(event) => {
                setReason(event.target.value)
                if (reasonError) setReasonError(null)
              }}
            />
          </FormField>
          <p className="text-end text-[12px] text-placeholder" dir="ltr">
            {reason.length} / {MAX_REASON_LENGTH}
          </p>
        </div>
      </Modal>
    </div>
  )
}
