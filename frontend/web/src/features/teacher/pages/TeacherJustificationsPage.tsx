import { useMemo, useState } from 'react'
import { FileCheck2 } from 'lucide-react'
import { useNavigate } from 'react-router-dom'
import { useAggregatedTeacherJustifications } from '@/features/teacher/queries'
import { useTeacherScope } from '@/features/teacher/useTeacherScope'
import { getErrorMessage } from '@/shared/api'
import { PageHeader } from '@/shared/layout'
import {
  AlertBanner,
  Button,
  ClickableCardList,
  ClickableCardRow,
  EmptyState,
  FilterPills,
  Skeleton,
  StatusBadge,
} from '@/shared/ui'

type JustificationFilter = 'PENDING' | 'HANDLED' | 'ALL'

export function TeacherJustificationsPage() {
  const navigate = useNavigate()
  const { scope } = useTeacherScope()
  const [statusFilter, setStatusFilter] =
    useState<JustificationFilter>('PENDING')

  const allQuery = useAggregatedTeacherJustifications(scope)
  const allItems = useMemo(() => allQuery.data ?? [], [allQuery.data])

  const filtered = useMemo(() => {
    if (statusFilter === 'PENDING') {
      return allItems.filter((item) => !item.wasHandled)
    }
    if (statusFilter === 'HANDLED') {
      return allItems.filter((item) => item.wasHandled)
    }
    return allItems
  }, [allItems, statusFilter])

  const counts = useMemo(
    () => ({
      ALL: allItems.length,
      PENDING: allItems.filter((i) => !i.wasHandled).length,
      HANDLED: allItems.filter((i) => i.wasHandled).length,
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
          { value: 'HANDLED', label: 'טופלו', count: counts.HANDLED },
          { value: 'ALL', label: 'הכל', count: counts.ALL },
        ]}
      />

      {allQuery.isError ? (
        <AlertBanner
          tone="error"
          title="שגיאה בטעינת בקשות ההצדקה"
          action={
            <Button
              variant="secondary"
              size="sm"
              onClick={() => void allQuery.refetch()}
            >
              נסה שוב
            </Button>
          }
        >
          {getErrorMessage(allQuery.error)}
        </AlertBanner>
      ) : allQuery.isPending ? (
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
              : 'לא נמצאו בקשות הצדקה בסינון שנבחר.'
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
          hint="לחיצה על בקשה פותחת את ההודעה המלאה ואפשרות אישור או דחייה"
          gridClassName="grid-cols-[minmax(0,1.5fr)_minmax(0,1.4fr)_minmax(0,0.8fr)_minmax(0,0.8fr)]"
          columns={[
            { id: 'student', label: 'תלמיד' },
            { id: 'offering', label: 'קורס וקבוצה' },
            { id: 'eventId', label: 'מזהה אירוע' },
            { id: 'status', label: 'סטטוס' },
          ]}
        >
          {filtered.map((request) => (
            <ClickableCardRow
              key={`${request.offeringId}-${request.id}`}
              className="min-h-18.5"
              trailing="chevron"
              ariaLabel={`סקירת בקשת הצדקה של ${request.studentName}`}
              onClick={() =>
                navigate(
                  `/teacher/justifications/${request.offeringId}/${request.id}`,
                  { state: { summary: request } },
                )
              }
            >
              <div className="grid grid-cols-[minmax(0,1.5fr)_minmax(0,1.4fr)_minmax(0,0.8fr)_minmax(0,0.8fr)] items-center gap-4">
                <span className="truncate text-[15px] font-medium text-ink">
                  {request.studentName}
                </span>

                <div className="min-w-0">
                  <p className="truncate text-[14px] font-medium text-ink">
                    {request.courseName}
                  </p>
                  <p className="mt-0.5 truncate text-[13px] text-muted">
                    {request.offeringName}
                  </p>
                </div>

                <span className="text-[14px] text-muted tabular-nums">
                  #{request.lessonEventId}
                </span>

                <div>
                  <StatusBadge
                    tone={request.wasHandled ? 'active' : 'pending'}
                    label={request.wasHandled ? 'טופלה' : 'ממתינה'}
                    withDot
                  />
                </div>
              </div>
            </ClickableCardRow>
          ))}
        </ClickableCardList>
      )}
    </div>
  )
}
