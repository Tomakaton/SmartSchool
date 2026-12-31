import { useState } from 'react'
import { Link, useLocation, useParams } from 'react-router-dom'
import {
  useJustificationRequestDetail,
  useReviewJustificationRequest,
} from '@/features/teacher/queries'
import type { AggregatedJustificationItem } from '@/features/teacher/types'
import { useTeacherScope } from '@/features/teacher/useTeacherScope'
import { getErrorMessage } from '@/shared/api'
import {
  AlertBanner,
  Button,
  EmptyState,
  Skeleton,
  StatusBadge,
} from '@/shared/ui'
import { formatDateTime, getInitials } from '@/shared/utils/formatters'

interface DetailLocationState {
  summary?: AggregatedJustificationItem
}

export function TeacherJustificationDetailPage() {
  const { offeringId = '', requestId = '' } = useParams<{
    offeringId: string
    requestId: string
  }>()
  const location = useLocation()
  const { scope } = useTeacherScope()

  const numericRequestId = Number(requestId)
  const state = location.state as DetailLocationState | null
  const summary = state?.summary

  const detailQuery = useJustificationRequestDetail(
    scope,
    offeringId,
    numericRequestId,
  )
  const reviewMutation = useReviewJustificationRequest(
    scope,
    offeringId,
    numericRequestId,
  )

  const [feedback, setFeedback] = useState<{
    tone: 'success' | 'error'
    message: string
  } | null>(null)
  const [pendingAction, setPendingAction] = useState<
    'APPROVE' | 'REJECT' | null
  >(null)

  const detail = detailQuery.data
  const displayName =
    summary?.studentName ??
    (detail ? `תלמיד (${detail.studentId.slice(0, 8)}…)` : 'פרטי בקשה')

  const handleReview = async (isJustified: boolean) => {
    setFeedback(null)
    setPendingAction(isJustified ? 'APPROVE' : 'REJECT')
    try {
      await reviewMutation.mutateAsync(isJustified)
      setFeedback({
        tone: 'success',
        message: isJustified
          ? 'בקשת ההצדקה אושרה בהצלחה והאירוע סומן כמוצדק.'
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
        <span className="font-medium text-ink">{displayName}</span>
      </nav>

      {detailQuery.isError ? (
        <AlertBanner tone="error">
          {getErrorMessage(detailQuery.error)}
        </AlertBanner>
      ) : detailQuery.isPending ? (
        <div className="flex flex-col gap-4">
          <Skeleton className="h-28 w-full rounded-card" />
          <Skeleton className="h-44 w-full rounded-card" />
        </div>
      ) : !detail ? (
        <EmptyState
          title="בקשת ההצדקה לא נמצאה"
          description="ייתכן שהבקשה הוסרה או שהקישור אינו תקין."
          action={
            <Link
              to="/teacher/justifications"
              className="inline-flex h-9.5 items-center justify-center rounded-control border border-border-input bg-canvas px-4 text-[14px] font-medium text-ink transition-colors duration-150 hover:border-border-card-hover hover:bg-row-hover"
            >
              חזרה לבקשות הצדקה
            </Link>
          }
        />
      ) : (
        <>
          {feedback ? (
            <AlertBanner tone={feedback.tone}>{feedback.message}</AlertBanner>
          ) : null}

          <section className="flex flex-wrap items-center justify-between gap-4 rounded-card border border-border-shell bg-sidebar p-6">
            <div className="flex min-w-0 items-center gap-4">
              <div
                className="flex size-14 shrink-0 items-center justify-center rounded-full bg-status-info-bg text-[18px] font-bold text-status-info-text"
                aria-hidden="true"
              >
                {(() => {
                  const [first, ...rest] = displayName.split(' ')
                  return getInitials(first, rest.join(' '))
                })()}
              </div>
              <div className="min-w-0">
                <h1 className="truncate text-[24px] leading-tight font-bold text-ink">
                  {displayName}
                </h1>
                <p className="mt-1 text-[14px] text-muted">
                  {summary
                    ? `${summary.courseName} · ${summary.offeringName} · `
                    : ''}
                  הוגשה ב-{formatDateTime(detail.sentAt)} · אירוע #
                  {detail.lessonEventId}
                </p>
              </div>
            </div>

            <StatusBadge
              tone={detail.wasHandled ? 'active' : 'pending'}
              label={detail.wasHandled ? 'טופלה' : 'ממתינה לטיפול'}
              withDot
            />
          </section>

          <section className="flex flex-col gap-4 rounded-card border border-border-shell bg-canvas p-6">
            <h2 className="text-[16px] font-semibold text-ink">
              פירוט הבקשה מהתלמיד
            </h2>
            <p className="text-[15px] leading-relaxed whitespace-pre-wrap text-ink">
              {detail.message}
            </p>
          </section>

          <section className="flex flex-col gap-4 rounded-card border border-border-shell bg-canvas p-6">
            <h2 className="text-[18px] font-semibold text-ink">החלטת מורה</h2>

            {!detail.wasHandled ? (
              <div className="flex flex-wrap items-center justify-between gap-4">
                <p className="text-[14px] text-muted">
                  אישור הבקשה יסמן את אירוע השיעור כמוצדק באופן מיידי.
                </p>
                <div className="flex items-center gap-2.5">
                  <Button
                    variant="danger"
                    loading={pendingAction === 'REJECT'}
                    disabled={reviewMutation.isPending}
                    onClick={() => void handleReview(false)}
                  >
                    דחיית בקשה
                  </Button>
                  <Button
                    variant="primary"
                    loading={pendingAction === 'APPROVE'}
                    disabled={reviewMutation.isPending}
                    onClick={() => void handleReview(true)}
                  >
                    אישור הצדקה
                  </Button>
                </div>
              </div>
            ) : (
              <AlertBanner tone="info">
                בקשת הצדקה זו כבר טופלה ואינה ממתינה להחלטה נוספת.
              </AlertBanner>
            )}
          </section>
        </>
      )}
    </div>
  )
}
