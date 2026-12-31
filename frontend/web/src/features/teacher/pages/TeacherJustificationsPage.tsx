import { useMemo, useState } from 'react'
import { FileCheck2 } from 'lucide-react'
import { useNavigate } from 'react-router-dom'
import { useTeacherJustificationRequests } from '@/features/teacher/queries'
import type { TeacherJustificationStatus } from '@/features/teacher/types'
import { PageHeader } from '@/shared/layout'
import {
  Button,
  ClickableCardList,
  ClickableCardRow,
  EmptyState,
  FilterPills,
  Skeleton,
  StatusBadge,
  type StatusTone,
} from '@/shared/ui'
import { formatDate } from '@/shared/utils/formatters'

type JustificationFilter = 'ALL' | TeacherJustificationStatus

const STATUS_META: Record<
  TeacherJustificationStatus,
  { label: string; tone: StatusTone }
> = {
  PENDING: { label: 'ממתינה', tone: 'pending' },
  APPROVED: { label: 'אושרה', tone: 'active' },
  REJECTED: { label: 'נדחתה', tone: 'rejected' },
}

export function TeacherJustificationsPage() {
  const navigate = useNavigate()
  const [statusFilter, setStatusFilter] =
    useState<JustificationFilter>('PENDING')

  const allQuery = useTeacherJustificationRequests()
  const allItems = useMemo(() => allQuery.data ?? [], [allQuery.data])

  const filtered = useMemo(() => {
    if (statusFilter === 'ALL') return allItems
    return allItems.filter((item) => item.status === statusFilter)
  }, [allItems, statusFilter])

  const counts = useMemo(
    () => ({
      ALL: allItems.length,
      PENDING: allItems.filter((i) => i.status === 'PENDING').length,
      APPROVED: allItems.filter((i) => i.status === 'APPROVED').length,
      REJECTED: allItems.filter((i) => i.status === 'REJECTED').length,
    }),
    [allItems],
  )

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="בקשות הצדקה"
        subtitle="סקירה, אישור ודחייה של בקשות הצדקה לחיסורים ואיחורים של תלמידים"
      />

      <FilterPills<JustificationFilter>
        ariaLabel="סינון בקשות הצדקה לפי סטטוס"
        value={statusFilter}
        onChange={setStatusFilter}
        options={[
          { value: 'PENDING', label: 'ממתינות', count: counts.PENDING },
          { value: 'APPROVED', label: 'אושרו', count: counts.APPROVED },
          { value: 'REJECTED', label: 'נדחו', count: counts.REJECTED },
          { value: 'ALL', label: 'הכל', count: counts.ALL },
        ]}
      />

      {allQuery.isPending ? (
        <div className="flex flex-col gap-2.5">
          {Array.from({ length: 4 }, (_, index) => (
            <Skeleton key={index} className="h-18.5 w-full rounded-card" />
          ))}
        </div>
      ) : filtered.length === 0 ? (
        <EmptyState
          icon={FileCheck2}
          title="אין בקשות הצדקה להצגה"
          description={
            statusFilter === 'PENDING'
              ? 'כל בקשות ההצדקה הממתינות כבר טופלו.'
              : 'לא נמצאו בקשות הצדקה בסטטוס שנבחר.'
          }
          action={
            statusFilter !== 'ALL' ? (
              <Button
                variant="secondary"
                onClick={() => setStatusFilter('ALL')}
              >
                הצג את כל הבקשות
              </Button>
            ) : undefined
          }
        />
      ) : (
        <ClickableCardList
          hint="לחיצה על בקשה פותחת את הפרטים המלאים ואפשרות אישור או דחייה"
          gridClassName="grid-cols-[minmax(0,1.4fr)_minmax(0,1.5fr)_minmax(0,0.9fr)_minmax(0,0.8fr)]"
          columns={[
            { id: 'student', label: 'תלמיד וכיתה' },
            { id: 'event', label: 'אירוע ושיעור' },
            { id: 'submittedAt', label: 'תאריך הגשה' },
            { id: 'status', label: 'סטטוס' },
          ]}
        >
          {filtered.map((request) => {
            const meta = STATUS_META[request.status]
            const eventLabel = request.eventType === 'ABSENCE' ? 'חיסור' : 'איחור'

            return (
              <ClickableCardRow
                key={request.id}
                className="min-h-18.5"
                trailing="chevron"
                ariaLabel={`סקירת בקשת הצדקה של ${request.studentName}`}
                onClick={() => navigate(`/teacher/justifications/${request.id}`)}
              >
                <div className="grid grid-cols-[minmax(0,1.4fr)_minmax(0,1.5fr)_minmax(0,0.9fr)_minmax(0,0.8fr)] items-center gap-4">
                  <div className="min-w-0">
                    <p className="truncate text-[15px] font-medium text-ink">
                      {request.studentName}
                    </p>
                    <p className="mt-0.5 truncate text-[13px] text-muted">
                      כיתה {request.className} · {request.subject}
                    </p>
                  </div>

                  <div className="min-w-0">
                    <p className="truncate text-[14px] font-medium text-ink">
                      {eventLabel} · שיעור {request.periodNumber}
                    </p>
                    <p className="mt-0.5 truncate text-[13px] text-muted">
                      {formatDate(request.eventDate)}
                    </p>
                  </div>

                  <span className="text-[14px] text-muted">
                    {formatDate(request.submittedAt)}
                  </span>

                  <div>
                    <StatusBadge tone={meta.tone} label={meta.label} withDot />
                  </div>
                </div>
              </ClickableCardRow>
            )
          })}
        </ClickableCardList>
      )}
    </div>
  )
}
