import { useState } from 'react'
import { Paperclip } from 'lucide-react'
import { Link, useParams } from 'react-router-dom'
import {
  useReviewTeacherJustification,
  useTeacherJustificationRequest,
} from '@/features/teacher/queries'
import type { TeacherJustificationStatus } from '@/features/teacher/types'
import { getErrorMessage } from '@/shared/api'
import {
  AlertBanner,
  Button,
  EmptyState,
  FormField,
  Skeleton,
  StatusBadge,
  Textarea,
  type StatusTone,
} from '@/shared/ui'
import {
  formatDate,
  formatDateTime,
  getInitials,
} from '@/shared/utils/formatters'

const MAX_NOTE_LENGTH = 500

const STATUS_META: Record<
  TeacherJustificationStatus,
  { label: string; tone: StatusTone }
> = {
  PENDING: { label: 'ממתינה לטיפול', tone: 'pending' },
  APPROVED: { label: 'אושרה', tone: 'active' },
  REJECTED: { label: 'נדחתה', tone: 'rejected' },
}

export function TeacherJustificationDetailPage() {
  const { requestId = '' } = useParams<{ requestId: string }>()
  const requestQuery = useTeacherJustificationRequest(requestId)
  const reviewMutation = useReviewTeacherJustification(requestId)

  const [decisionNote, setDecisionNote] = useState('')
  const [noteError, setNoteError] = useState<string | null>(null)
  const [feedback, setFeedback] = useState<{
    tone: 'success' | 'error'
    message: string
  } | null>(null)
  const [pendingAction, setPendingAction] = useState<
    'APPROVED' | 'REJECTED' | null
  >(null)

  const request = requestQuery.data

  const handleDecision = async (decision: 'APPROVED' | 'REJECTED') => {
    setFeedback(null)
    const trimmed = decisionNote.trim()
    if (decision === 'REJECTED' && !trimmed) {
      setNoteError('יש להזין הערת מורה בעת דחיית בקשת הצדקה.')
      return
    }
    setNoteError(null)
    setPendingAction(decision)
    try {
      await reviewMutation.mutateAsync({
        decision,
        note: trimmed || undefined,
      })
      setFeedback({
        tone: 'success',
        message:
          decision === 'APPROVED'
            ? 'בקשת ההצדקה אושרה בהצלחה.'
            : 'בקשת ההצדקה נדחתה.',
      })
    } catch (error) {
      setFeedback({
        tone: 'error',
        message: getErrorMessage(error),
      })
    } finally {
      setPendingAction(null)
    }
  }

  return (
    <div className="flex flex-col gap-6">
      <nav
        aria-label="פירורי לחם"
        className="flex items-center gap-2 text-[14px] text-muted"
      >
        <Link
          to="/teacher/justifications"
          className="transition-colors hover:text-ink hover:underline"
        >
          בקשות הצדקה
        </Link>
        <span aria-hidden="true">/</span>
        <span className="font-medium text-ink">
          {request?.studentName ?? 'פרטי בקשה'}
        </span>
      </nav>

      {requestQuery.isPending ? (
        <div className="flex flex-col gap-4">
          <Skeleton className="h-28 w-full rounded-card" />
          <Skeleton className="h-44 w-full rounded-card" />
        </div>
      ) : !request ? (
        <EmptyState
          title="בקשת ההצדקה לא נמצאה"
          description="ייתכן שהבקשה הוסרה או שהקישור אינו תקין."
          action={
            <Link to="/teacher/justifications">
              <Button variant="secondary">חזרה לבקשות הצדקה</Button>
            </Link>
          }
        />
      ) : (
        <>
          {feedback ? (
            <AlertBanner tone={feedback.tone}>{feedback.message}</AlertBanner>
          ) : null}

          {/* Student & Event Header Card */}
          <section className="flex flex-wrap items-center justify-between gap-4 rounded-card border border-border-shell bg-sidebar p-6">
            <div className="flex min-w-0 items-center gap-4">
              <div
                className="flex size-14 shrink-0 items-center justify-center rounded-full bg-status-info-bg text-[18px] font-bold text-status-info-text"
                aria-hidden="true"
              >
                {(() => {
                  const [first, ...rest] = request.studentName.split(' ')
                  return getInitials(first, rest.join(' '))
                })()}
              </div>
              <div className="min-w-0">
                <h1 className="truncate text-[24px] leading-tight font-bold text-ink">
                  {request.studentName}
                </h1>
                <p className="mt-1 text-[14px] text-muted">
                  כיתה {request.className} · {request.subject} · הוגשה ב-
                  {formatDateTime(request.submittedAt)}
                </p>
              </div>
            </div>

            <StatusBadge
              tone={STATUS_META[request.status].tone}
              label={STATUS_META[request.status].label}
              withDot
            />
          </section>

          {/* Event Details & Student Explanation */}
          <section className="flex flex-col gap-5 rounded-card border border-border-shell bg-canvas p-6">
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
              <div>
                <p className="text-[12px] text-muted">סוג אירוע</p>
                <p className="mt-0.5 text-[15px] font-medium text-ink">
                  {request.eventType === 'ABSENCE' ? 'חיסור' : 'איחור'}
                </p>
              </div>
              <div>
                <p className="text-[12px] text-muted">תאריך השיעור</p>
                <p className="mt-0.5 text-[15px] font-medium text-ink">
                  {formatDate(request.eventDate)}
                </p>
              </div>
              <div>
                <p className="text-[12px] text-muted">מספר שיעור</p>
                <p className="mt-0.5 text-[15px] font-medium text-ink">
                  שיעור {request.periodNumber}
                </p>
              </div>
            </div>

            <div className="border-t border-border-divider pt-4">
              <h2 className="text-[15px] font-semibold text-ink">
                פירוט הבקשה מהתלמיד
              </h2>
              <p className="mt-2 text-[15px] leading-relaxed text-ink">
                {request.reason}
              </p>

              {request.attachmentName ? (
                <div className="mt-4 inline-flex items-center gap-2 rounded-control border border-border-shell bg-sidebar px-3 py-2 text-[13px] font-medium text-ink">
                  <Paperclip
                    size={15}
                    strokeWidth={1.75}
                    className="text-muted"
                    aria-hidden="true"
                  />
                  <span>{request.attachmentName}</span>
                </div>
              ) : null}
            </div>
          </section>

          {/* Teacher Decision Card */}
          <section className="flex flex-col gap-4 rounded-card border border-border-shell bg-canvas p-6">
            <h2 className="text-[18px] font-semibold text-ink">החלטת מורה</h2>

            {request.status === 'PENDING' ? (
              <>
                <FormField
                  label="הערת מורה (חובה בעת דחייה, אופציונלי בעת אישור)"
                  htmlFor="teacher-justification-note"
                  error={noteError ?? undefined}
                >
                  <Textarea
                    id="teacher-justification-note"
                    value={decisionNote}
                    maxLength={MAX_NOTE_LENGTH}
                    hasError={Boolean(noteError)}
                    placeholder="הוסף/י הערה קצרה לתלמיד..."
                    onChange={(event) => {
                      setDecisionNote(event.target.value)
                      if (noteError) setNoteError(null)
                    }}
                  />
                </FormField>

                <div className="flex flex-wrap items-center justify-between gap-3">
                  <span className="text-[12px] text-placeholder" dir="ltr">
                    {decisionNote.length} / {MAX_NOTE_LENGTH}
                  </span>

                  <div className="flex items-center gap-2.5">
                    <Button
                      variant="danger"
                      loading={pendingAction === 'REJECTED'}
                      disabled={reviewMutation.isPending}
                      onClick={() => void handleDecision('REJECTED')}
                    >
                      דחיית בקשה
                    </Button>
                    <Button
                      variant="primary"
                      loading={pendingAction === 'APPROVED'}
                      disabled={reviewMutation.isPending}
                      onClick={() => void handleDecision('APPROVED')}
                    >
                      אישור הצדקה
                    </Button>
                  </div>
                </div>
              </>
            ) : (
              <AlertBanner
                tone={request.status === 'APPROVED' ? 'success' : 'error'}
              >
                <p className="font-medium">
                  סטטוס הבקשה: {STATUS_META[request.status].label}
                </p>
                {request.teacherDecisionNote ? (
                  <p className="mt-1">{request.teacherDecisionNote}</p>
                ) : null}
              </AlertBanner>
            )}
          </section>
        </>
      )}
    </div>
  )
}
