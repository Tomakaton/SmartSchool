import { useMemo, useState } from 'react'
import { BookOpen } from 'lucide-react'
import { useNavigate } from 'react-router-dom'
import { useTeacherCourseOfferings } from '@/features/teacher/queries'
import { useTeacherScope } from '@/features/teacher/useTeacherScope'
import { getErrorMessage } from '@/shared/api'
import { PageHeader } from '@/shared/layout'
import {
  AlertBanner,
  Button,
  ClickableCardList,
  ClickableCardRow,
  EmptyState,
  SearchInput,
  Skeleton,
  StatusBadge,
} from '@/shared/ui'

export function TeacherClassesPage() {
  const navigate = useNavigate()
  const { scope } = useTeacherScope()
  const offeringsQuery = useTeacherCourseOfferings(scope)
  const [search, setSearch] = useState('')

  const offerings = useMemo(
    () => offeringsQuery.data ?? [],
    [offeringsQuery.data],
  )

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase()
    if (!q) return offerings
    return offerings.filter(
      (offering) =>
        offering.name.toLowerCase().includes(q) ||
        offering.courseName.toLowerCase().includes(q) ||
        String(offering.gradeLevel).includes(q),
    )
  }, [offerings, search])

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="הכיתות שלי"
        subtitle="בחירת קבוצת לימוד לניהול נוכחות, אירועי שיעור, מבחנים וציונים"
      />

      <SearchInput
        value={search}
        onChange={setSearch}
        placeholder="חיפוש לפי שם קבוצה, קורס או שכבה..."
        className="max-w-110"
      />

      {offeringsQuery.isError ? (
        <AlertBanner
          tone="error"
          title="שגיאה בטעינת הכיתות"
          action={
            <Button
              variant="secondary"
              size="sm"
              onClick={() => void offeringsQuery.refetch()}
            >
              נסה שוב
            </Button>
          }
        >
          {getErrorMessage(offeringsQuery.error)}
        </AlertBanner>
      ) : offeringsQuery.isPending ? (
        <div className="flex flex-col gap-2.5">
          {Array.from({ length: 3 }, (_, index) => (
            <Skeleton key={index} className="h-18.5 w-full rounded-card" />
          ))}
        </div>
      ) : filtered.length === 0 ? (
        <EmptyState
          icon={BookOpen}
          title={
            search.trim()
              ? 'לא נמצאו כיתות תואמות'
              : 'אין קבוצות לימוד משויכות'
          }
          description={
            search.trim()
              ? 'נסו לשנות את מילות החיפוש כדי לראות כיתות נוספות.'
              : 'כאשר תשויך לקורסים פעילים במוסד, הם יופיעו כאן.'
          }
        />
      ) : (
        <ClickableCardList
          hint="לחיצה על כיתה פותחת את מסך הנוכחות ואירועי השיעור"
          gridClassName="grid-cols-[minmax(0,1.8fr)_minmax(0,0.8fr)_minmax(0,0.8fr)_minmax(0,0.9fr)]"
          columns={[
            { id: 'course', label: 'קורס וקבוצה' },
            { id: 'grade', label: 'שכבה' },
            { id: 'units', label: 'יחידות' },
            { id: 'students', label: 'תלמידים' },
          ]}
        >
          {filtered.map((offering) => (
            <ClickableCardRow
              key={offering.id}
              className="min-h-18.5"
              trailing="chevron"
              ariaLabel={`פתיחת ${offering.courseName} ${offering.name}`}
              onClick={() =>
                navigate(`/teacher/classes/${offering.id}/attendance`)
              }
            >
              <div className="grid grid-cols-[minmax(0,1.8fr)_minmax(0,0.8fr)_minmax(0,0.8fr)_minmax(0,0.9fr)] items-center gap-4">
                <div className="min-w-0">
                  <p className="truncate text-[15px] font-semibold text-ink">
                    {offering.courseName}
                  </p>
                  <p className="mt-0.5 truncate text-[13px] text-muted">
                    {offering.name}
                  </p>
                </div>

                <span className="text-[14px] text-muted">
                  שכבה {offering.gradeLevel}
                </span>

                <div>
                  <StatusBadge tone="info" label={`${offering.units} יח״ל`} />
                </div>

                <span className="text-[14px] text-ink">
                  {offering.studentCount} תלמידים
                </span>
              </div>
            </ClickableCardRow>
          ))}
        </ClickableCardList>
      )}
    </div>
  )
}
