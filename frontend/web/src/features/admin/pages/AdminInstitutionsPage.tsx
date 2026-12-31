import { useState } from 'react'
import { Building2, MoreHorizontal, Plus } from 'lucide-react'
import { CreateInstitutionModal } from '@/features/admin/components/CreateInstitutionModal'
import {
  useAdminInstitutionCounts,
  useAdminInstitutions,
  useUpdateInstitutionStatus,
} from '@/features/admin/queries'
import { getErrorMessage, type InstitutionStatus } from '@/shared/api'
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
  StatusMenu,
} from '@/shared/ui'
import {
  INSTITUTION_STATUS_MENU_OPTIONS,
  INSTITUTION_STATUS_META,
} from '@/shared/utils/enums'
import { formatDate } from '@/shared/utils/formatters'

type StatusFilter = 'ALL' | InstitutionStatus

const PAGE_SIZE = 10

export function AdminInstitutionsPage() {
  const [statusFilter, setStatusFilter] = useState<StatusFilter>('ALL')
  const [page, setPage] = useState(1)
  const [createOpen, setCreateOpen] = useState(false)
  const [openMenuId, setOpenMenuId] = useState<string | null>(null)
  const [feedback, setFeedback] = useState<{
    tone: 'success' | 'error'
    message: string
  } | null>(null)

  const counts = useAdminInstitutionCounts()
  const institutionsQuery = useAdminInstitutions({
    status: statusFilter === 'ALL' ? undefined : statusFilter,
    page,
    limit: PAGE_SIZE,
  })
  const updateStatusMutation = useUpdateInstitutionStatus()

  const items = institutionsQuery.data?.items ?? []
  const total = institutionsQuery.data?.total ?? 0
  const totalPages = Math.max(1, Math.ceil(total / PAGE_SIZE))
  const rangeStart = total === 0 ? 0 : (page - 1) * PAGE_SIZE + 1
  const rangeEnd = Math.min(page * PAGE_SIZE, total)

  const handleStatusChange = async (
    institutionId: string,
    institutionName: string,
    nextStatus: InstitutionStatus,
  ) => {
    setFeedback(null)
    try {
      await updateStatusMutation.mutateAsync({
        institutionId,
        status: nextStatus,
      })
      setFeedback({
        tone: 'success',
        message: `סטטוס המוסד "${institutionName}" עודכן ל-${INSTITUTION_STATUS_META[nextStatus].label}.`,
      })
    } catch (error) {
      setFeedback({
        tone: 'error',
        message: getErrorMessage(error),
      })
    }
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="מוסדות חינוך"
        subtitle="ניהול מוסדות הלימוד הפעילים והסטטוס התפעולי שלהם במערכת"
        actions={
          <Button onClick={() => setCreateOpen(true)}>
            <Plus size={16} strokeWidth={1.75} aria-hidden="true" />
            הוספת מוסד
          </Button>
        }
      />

      {/* KPI Summary Cards */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
        <div className="rounded-card border border-border-shell bg-canvas px-5 py-4">
          <p className="text-[13px] text-muted">סה״כ מוסדות</p>
          <p className="mt-1 text-[28px] leading-tight font-bold text-ink">
            {counts.isLoaded ? counts.total : '—'}
          </p>
        </div>

        <div className="rounded-card border border-border-shell bg-canvas px-5 py-4">
          <div className="flex items-center justify-between gap-2">
            <p className="text-[13px] text-muted">מוסדות פעילים</p>
            <span
              className="size-2.5 rounded-full bg-status-active-dot"
              aria-hidden="true"
            />
          </div>
          <p className="mt-1 text-[28px] leading-tight font-bold text-ink">
            {counts.isLoaded ? counts.active : '—'}
          </p>
        </div>

        <div className="rounded-card border border-border-shell bg-canvas px-5 py-4">
          <div className="flex items-center justify-between gap-2">
            <p className="text-[13px] text-muted">מושעים ובארכיון</p>
            <span
              className="size-2.5 rounded-full bg-status-pending-dot"
              aria-hidden="true"
            />
          </div>
          <p className="mt-1 text-[28px] leading-tight font-bold text-ink">
            {counts.isLoaded ? counts.suspended + counts.archived : '—'}
          </p>
        </div>
      </div>

      {feedback ? (
        <AlertBanner tone={feedback.tone}>{feedback.message}</AlertBanner>
      ) : null}

      <FilterPills<StatusFilter>
        ariaLabel="סינון מוסדות לפי סטטוס"
        value={statusFilter}
        onChange={(next) => {
          setStatusFilter(next)
          setPage(1)
        }}
        options={[
          {
            value: 'ALL',
            label: 'הכל',
            count: counts.isLoaded ? counts.total : undefined,
          },
          {
            value: 'ACTIVE',
            label: 'פעיל',
            count: counts.isLoaded ? counts.active : undefined,
          },
          {
            value: 'SUSPENDED',
            label: 'מושעה',
            count: counts.isLoaded ? counts.suspended : undefined,
          },
          {
            value: 'ARCHIVED',
            label: 'בארכיון',
            count: counts.isLoaded ? counts.archived : undefined,
          },
        ]}
      />

      {institutionsQuery.isError ? (
        <AlertBanner
          tone="error"
          title="שגיאה בטעינת המוסדות"
          action={
            <Button
              variant="secondary"
              size="sm"
              onClick={() => void institutionsQuery.refetch()}
            >
              נסה שוב
            </Button>
          }
        >
          {getErrorMessage(institutionsQuery.error)}
        </AlertBanner>
      ) : institutionsQuery.isPending ? (
        <div className="flex flex-col gap-2.5">
          {Array.from({ length: 5 }, (_, index) => (
            <Skeleton key={index} className="h-15.5 w-full rounded-card" />
          ))}
        </div>
      ) : items.length === 0 ? (
        <EmptyState
          icon={Building2}
          title="אין מוסדות להצגה"
          description={
            statusFilter === 'ALL'
              ? 'טרם נוספו מוסדות חינוך למערכת. ניתן ליצור מוסד חדש בלחיצה על הכפתור למעלה.'
              : 'לא נמצאו מוסדות בסטטוס שנבחר.'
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
                הצג את כל המוסדות
              </Button>
            ) : (
              <Button onClick={() => setCreateOpen(true)}>
                <Plus size={16} strokeWidth={1.75} aria-hidden="true" />
                הוספת מוסד
              </Button>
            )
          }
        />
      ) : (
        <ClickableCardList
          hint="לחיצה על שורה פותחת תפריט פעולות ושינוי סטטוס"
          gridClassName="grid-cols-[minmax(0,2fr)_minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)]"
          columns={[
            { id: 'name', label: 'שם המוסד' },
            { id: 'type', label: 'סוג מוסד' },
            { id: 'status', label: 'סטטוס' },
            { id: 'createdAt', label: 'תאריך יצירה' },
          ]}
        >
          {items.map((institution) => {
            const meta = INSTITUTION_STATUS_META[institution.status]
            const isMenuOpen = openMenuId === institution.id

            return (
              <ClickableCardRow
                key={institution.id}
                active={isMenuOpen}
                ariaLabel={`שינוי סטטוס עבור ${institution.name}`}
                onClick={() =>
                  setOpenMenuId(isMenuOpen ? null : institution.id)
                }
                trailing={
                  <StatusMenu<InstitutionStatus>
                    open={isMenuOpen}
                    onOpenChange={(open) =>
                      setOpenMenuId(open ? institution.id : null)
                    }
                    title="שינוי סטטוס מוסד"
                    value={institution.status}
                    options={INSTITUTION_STATUS_MENU_OPTIONS}
                    disabled={updateStatusMutation.isPending}
                    onSelect={(nextStatus) =>
                      void handleStatusChange(
                        institution.id,
                        institution.name,
                        nextStatus,
                      )
                    }
                    footerNote="שינוי הסטטוס משפיע באופן מיידי על הרשאות הגישה של משתמשי המוסד."
                    trigger={
                      <button
                        type="button"
                        aria-label={`פעולות עבור ${institution.name}`}
                        className="inline-flex size-7 items-center justify-center rounded-md text-placeholder transition-colors hover:bg-nav-active hover:text-ink data-[state=open]:bg-nav-active data-[state=open]:text-ink"
                      >
                        <MoreHorizontal size={18} strokeWidth={1.75} />
                      </button>
                    }
                  />
                }
              >
                <div className="grid grid-cols-[minmax(0,2fr)_minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)] items-center gap-4">
                  <span className="truncate text-[15px] font-medium text-ink">
                    {institution.name}
                  </span>
                  <span className="truncate text-[14px] text-muted">
                    {institution.institutionType}
                  </span>
                  <div>
                    <StatusBadge tone={meta.tone} label={meta.label} withDot />
                  </div>
                  <span className="text-[14px] text-muted">
                    {formatDate(institution.createdAt)}
                  </span>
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
        summary={`מציג ${rangeStart}–${rangeEnd} מתוך ${total} מוסדות`}
      />

      <CreateInstitutionModal
        open={createOpen}
        onOpenChange={setCreateOpen}
        onCreated={(name) =>
          setFeedback({
            tone: 'success',
            message: `המוסד "${name}" נוצר בהצלחה בסטטוס פעיל.`,
          })
        }
      />
    </div>
  )
}
