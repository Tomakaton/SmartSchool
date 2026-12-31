import { useState } from 'react'
import { Inbox } from 'lucide-react'
import { ReviewRegistrationRequestModal } from '@/features/admin/components/ReviewRegistrationRequestModal'
import {
  useAdminRegistrationRequestCounts,
  useAdminRegistrationRequests,
} from '@/features/admin/queries'
import type { AdminRegistrationRequestSummaryResponse } from '@/features/admin/types'
import {
  getErrorMessage,
  type InstitutionRegistrationRequestStatus,
} from '@/shared/api'
import { PageHeader } from '@/shared/layout'
import {
  AlertBanner,
  Button,
  ClickableCardList,
  ClickableCardRow,
  EmptyState,
  FilterPills,
  PaginationBar,
  Skeleton,
  StatusBadge,
} from '@/shared/ui'
import { REGISTRATION_REQUEST_STATUS_META } from '@/shared/utils/enums'
import { formatDate, formatFullName } from '@/shared/utils/formatters'

type RequestFilter = 'ALL' | InstitutionRegistrationRequestStatus

const PAGE_SIZE = 10

export function AdminRegistrationRequestsPage() {
  const [statusFilter, setStatusFilter] = useState<RequestFilter>('PENDING')
  const [page, setPage] = useState(1)
  const [selectedRequest, setSelectedRequest] =
    useState<AdminRegistrationRequestSummaryResponse | null>(null)
  const [feedbackMessage, setFeedbackMessage] = useState<string | null>(null)

  const counts = useAdminRegistrationRequestCounts()
  const requestsQuery = useAdminRegistrationRequests({
    status: statusFilter === 'ALL' ? undefined : statusFilter,
    page,
    limit: PAGE_SIZE,
  })

  const items = requestsQuery.data?.items ?? []
  const total = requestsQuery.data?.total ?? 0
  const totalPages = Math.max(1, Math.ceil(total / PAGE_SIZE))
  const rangeStart = total === 0 ? 0 : (page - 1) * PAGE_SIZE + 1
  const rangeEnd = Math.min(page * PAGE_SIZE, total)

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="בקשות הצטרפות"
        subtitle="סקירה, אישור ודחייה של בקשות לפתיחת מוסדות חדשים במערכת"
      />

      {feedbackMessage ? (
        <AlertBanner tone="success">{feedbackMessage}</AlertBanner>
      ) : null}

      <FilterPills<RequestFilter>
        ariaLabel="סינון בקשות הצטרפות לפי סטטוס"
        value={statusFilter}
        onChange={(next) => {
          setStatusFilter(next)
          setPage(1)
        }}
        options={[
          {
            value: 'PENDING',
            label: 'ממתינות',
            count: counts.isLoaded ? counts.pending : undefined,
          },
          {
            value: 'APPROVED',
            label: 'אושרו',
            count: counts.isLoaded ? counts.approved : undefined,
          },
          {
            value: 'REJECTED',
            label: 'נדחו',
            count: counts.isLoaded ? counts.rejected : undefined,
          },
          {
            value: 'ALL',
            label: 'הכל',
            count: counts.isLoaded ? counts.total : undefined,
          },
        ]}
      />

      {requestsQuery.isError ? (
        <AlertBanner
          tone="error"
          title="שגיאה בטעינת בקשות ההצטרפות"
          action={
            <Button
              variant="secondary"
              size="sm"
              onClick={() => void requestsQuery.refetch()}
            >
              נסה שוב
            </Button>
          }
        >
          {getErrorMessage(requestsQuery.error)}
        </AlertBanner>
      ) : requestsQuery.isPending ? (
        <div className="flex flex-col gap-2.5">
          {Array.from({ length: 5 }, (_, index) => (
            <Skeleton key={index} className="h-18.5 w-full rounded-card" />
          ))}
        </div>
      ) : items.length === 0 ? (
        <EmptyState
          icon={Inbox}
          title="אין בקשות הצטרפות להצגה"
          description={
            statusFilter === 'PENDING'
              ? 'אין כרגע בקשות ממתינות לסקירה.'
              : 'לא נמצאו בקשות הצטרפות בסטטוס שנבחר.'
          }
          action={
            statusFilter !== 'ALL' ? (
              <Button
                variant="secondary"
                onClick={() => {
                  setStatusFilter('ALL')
                  setPage(1)
                }}
              >
                הצג את כל הבקשות
              </Button>
            ) : undefined
          }
        />
      ) : (
        <ClickableCardList
          hint="לחיצה על בקשה פותחת סקירה מלאה"
          gridClassName="grid-cols-[minmax(0,1.6fr)_minmax(0,1.4fr)_minmax(0,0.9fr)_minmax(0,0.8fr)]"
          columns={[
            { id: 'institution', label: 'שם המוסד וסוג' },
            { id: 'contact', label: 'איש קשר' },
            { id: 'submittedAt', label: 'תאריך הגשה' },
            { id: 'status', label: 'סטטוס' },
          ]}
        >
          {items.map((request) => {
            const statusMeta = REGISTRATION_REQUEST_STATUS_META[request.status]
            const contactName = formatFullName(
              request.contactFirstName,
              request.contactLastName,
              request.contactEmail,
            )

            return (
              <ClickableCardRow
                key={request.id}
                className="min-h-18.5"
                trailing="chevron"
                ariaLabel={`סקירת בקשת הצטרפות עבור ${request.institutionName}`}
                onClick={() => {
                  setFeedbackMessage(null)
                  setSelectedRequest(request)
                }}
              >
                <div className="grid grid-cols-[minmax(0,1.6fr)_minmax(0,1.4fr)_minmax(0,0.9fr)_minmax(0,0.8fr)] items-center gap-4">
                  <div className="min-w-0">
                    <p className="truncate text-[15px] font-medium text-ink">
                      {request.institutionName}
                    </p>
                    <p className="mt-0.5 truncate text-[13px] text-muted">
                      {request.institutionType}
                    </p>
                  </div>

                  <div className="min-w-0">
                    <p className="truncate text-[14px] font-medium text-ink">
                      {contactName}
                    </p>
                    <p
                      className="mt-0.5 truncate text-[13px] text-muted"
                      dir="ltr"
                    >
                      {request.contactEmail}
                    </p>
                  </div>

                  <span className="text-[14px] text-muted">
                    {formatDate(request.submittedAt)}
                  </span>

                  <div>
                    <StatusBadge
                      tone={statusMeta.tone}
                      label={statusMeta.label}
                      withDot
                    />
                  </div>
                </div>
              </ClickableCardRow>
            )
          })}
        </ClickableCardList>
      )}

      <PaginationBar
        page={page}
        totalPages={totalPages}
        onPageChange={setPage}
        summary={`מציג ${rangeStart}–${rangeEnd} מתוך ${total} בקשות`}
      />

      <ReviewRegistrationRequestModal
        request={selectedRequest}
        onOpenChange={(open) => {
          if (!open) setSelectedRequest(null)
        }}
        onReviewed={(message) => setFeedbackMessage(message)}
      />
    </div>
  )
}
