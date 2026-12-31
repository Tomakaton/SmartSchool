import { useState } from 'react'
import { useReviewRegistrationRequest } from '@/features/admin/queries'
import type { AdminRegistrationRequestSummaryResponse } from '@/features/admin/types'
import { getErrorMessage } from '@/shared/api'
import {
  AlertBanner,
  Button,
  FormField,
  Modal,
  StatusBadge,
  Textarea,
} from '@/shared/ui'
import { REGISTRATION_REQUEST_STATUS_META } from '@/shared/utils/enums'
import { formatDateTime, formatFullName } from '@/shared/utils/formatters'

const MAX_REJECTION_REASON_LENGTH = 500

export interface ReviewRegistrationRequestModalProps {
  request: AdminRegistrationRequestSummaryResponse | null
  onOpenChange: (open: boolean) => void
  onReviewed?: (message: string) => void
}

export function ReviewRegistrationRequestModal({
  request,
  onOpenChange,
  onReviewed,
}: ReviewRegistrationRequestModalProps) {
  const reviewMutation = useReviewRegistrationRequest()
  const [rejectionReason, setRejectionReason] = useState('')
  const [reasonError, setReasonError] = useState<string | null>(null)
  const [serverError, setServerError] = useState<string | null>(null)
  const [pendingAction, setPendingAction] = useState<
    'APPROVED' | 'REJECTED' | null
  >(null)

  const handleClose = (nextOpen: boolean) => {
    if (!nextOpen) {
      setRejectionReason('')
      setReasonError(null)
      setServerError(null)
      setPendingAction(null)
    }
    onOpenChange(nextOpen)
  }

  if (!request) {
    return null
  }

  const isPending = request.status === 'PENDING'
  const statusMeta = REGISTRATION_REQUEST_STATUS_META[request.status]
  const contactName = formatFullName(
    request.contactFirstName,
    request.contactLastName,
    request.contactEmail,
  )

  const handleApprove = async () => {
    setReasonError(null)
    setServerError(null)
    setPendingAction('APPROVED')
    try {
      // Backend requires omitting rejectionReason when approving.
      await reviewMutation.mutateAsync({
        requestId: request.id,
        payload: { decision: 'APPROVED' },
      })
      onReviewed?.(
        `בקשת ההצטרפות של "${request.institutionName}" אושרה והמוסד נפתח בהצלחה.`,
      )
      handleClose(false)
    } catch (error) {
      setServerError(getErrorMessage(error))
    } finally {
      setPendingAction(null)
    }
  }

  const handleReject = async () => {
    setServerError(null)
    const trimmed = rejectionReason.trim()
    if (!trimmed) {
      setReasonError('יש להזין סיבת דחייה לפני דחיית הבקשה.')
      return
    }
    if (trimmed.length > MAX_REJECTION_REASON_LENGTH) {
      setReasonError(
        `סיבת הדחייה יכולה להכיל עד ${MAX_REJECTION_REASON_LENGTH} תווים.`,
      )
      return
    }

    setReasonError(null)
    setPendingAction('REJECTED')
    try {
      await reviewMutation.mutateAsync({
        requestId: request.id,
        payload: {
          decision: 'REJECTED',
          rejectionReason: trimmed,
        },
      })
      onReviewed?.(`בקשת ההצטרפות של "${request.institutionName}" נדחתה.`)
      handleClose(false)
    } catch (error) {
      setServerError(getErrorMessage(error))
    } finally {
      setPendingAction(null)
    }
  }

  return (
    <Modal
      open={Boolean(request)}
      onOpenChange={handleClose}
      title="סקירת בקשת הצטרפות"
      description={`הוגשה בתאריך ${formatDateTime(request.submittedAt)}`}
      size="lg"
      footer={
        isPending ? (
          <div className="flex w-full flex-wrap items-center justify-between gap-3">
            <Button
              variant="secondary"
              disabled={reviewMutation.isPending}
              onClick={() => handleClose(false)}
            >
              ביטול
            </Button>

            <div className="flex items-center gap-2.5">
              <Button
                variant="danger"
                loading={pendingAction === 'REJECTED'}
                disabled={reviewMutation.isPending}
                onClick={() => void handleReject()}
              >
                דחיית בקשה
              </Button>
              <Button
                variant="primary"
                loading={pendingAction === 'APPROVED'}
                disabled={reviewMutation.isPending}
                onClick={() => void handleApprove()}
              >
                אישור ופתיחת מוסד
              </Button>
            </div>
          </div>
        ) : (
          <Button variant="secondary" onClick={() => handleClose(false)}>
            סגירה
          </Button>
        )
      }
    >
      <div className="flex flex-col gap-6">
        {serverError ? (
          <AlertBanner tone="error">{serverError}</AlertBanner>
        ) : null}

        <div className="grid grid-cols-1 gap-6 rounded-card border border-border-shell bg-sidebar/50 p-5 sm:grid-cols-2 sm:divide-x sm:divide-border-shell">
          <div className="flex flex-col gap-3">
            <h3 className="text-[15px] font-semibold text-ink">פרטי המוסד</h3>

            <div>
              <p className="text-[12px] text-muted">שם המוסד</p>
              <p className="mt-0.5 text-[14px] font-medium text-ink">
                {request.institutionName}
              </p>
            </div>

            <div>
              <p className="text-[12px] text-muted">סוג מוסד</p>
              <p className="mt-0.5 text-[14px] font-medium text-ink">
                {request.institutionType}
              </p>
            </div>

            <div>
              <p className="text-[12px] text-muted">סטטוס נוכחי</p>
              <div className="mt-1">
                <StatusBadge
                  tone={statusMeta.tone}
                  label={statusMeta.label}
                  withDot
                />
              </div>
            </div>
          </div>

          <div className="flex flex-col gap-3 sm:ps-6">
            <h3 className="text-[15px] font-semibold text-ink">
              איש קשר ומנהל ראשוני
            </h3>

            <div>
              <p className="text-[12px] text-muted">שם מלא</p>
              <p className="mt-0.5 text-[14px] font-medium text-ink">
                {contactName}
              </p>
            </div>

            <div>
              <p className="text-[12px] text-muted">דואר אלקטרוני</p>
              <p className="mt-0.5 text-[14px] font-medium text-ink" dir="ltr">
                {request.contactEmail}
              </p>
            </div>

            <div>
              <p className="text-[12px] text-muted">תפקיד שיוקצה באישור</p>
              <p className="mt-0.5 text-[14px] font-medium text-ink">
                מנהל מוסד (INSTITUTION_ADMIN)
              </p>
            </div>
          </div>
        </div>

        {isPending ? (
          <section className="flex flex-col gap-3 border-t border-border-divider pt-5">
            <h3 className="text-[16px] font-semibold text-ink">
              החלטת מנהל מערכת
            </h3>

            <FormField
              label="סיבת דחייה (חובה בעת דחייה בלבד)"
              htmlFor="review-rejection-reason"
              error={reasonError ?? undefined}
            >
              <Textarea
                id="review-rejection-reason"
                value={rejectionReason}
                maxLength={MAX_REJECTION_REASON_LENGTH}
                hasError={Boolean(reasonError)}
                placeholder="פרט/י את סיבת הדחייה שתישמר בתיעוד הבקשה (לדוגמה: פרטי מוסד חסרים או בקשה כפולה)..."
                onChange={(event) => {
                  setRejectionReason(event.target.value)
                  if (reasonError) setReasonError(null)
                }}
              />
            </FormField>

            <div className="flex items-center justify-between text-[12px] text-placeholder">
              <span>בעת אישור הבקשה, שדה סיבת הדחייה אינו נשלח לשרת.</span>
              <span dir="ltr">
                {rejectionReason.length} / {MAX_REJECTION_REASON_LENGTH}
              </span>
            </div>
          </section>
        ) : (
          <AlertBanner tone={request.status === 'APPROVED' ? 'success' : 'info'}>
            בקשה זו כבר טופלה וסטטוסה הסופי הוא <strong>{statusMeta.label}</strong>.
          </AlertBanner>
        )}
      </div>
    </Modal>
  )
}
