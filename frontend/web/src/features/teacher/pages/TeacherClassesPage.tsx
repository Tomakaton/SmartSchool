import { useMemo, useState } from 'react'
import { BookOpen } from 'lucide-react'
import { useNavigate } from 'react-router-dom'
import { useTeacherClasses } from '@/features/teacher/queries'
import { PageHeader } from '@/shared/layout'
import {
  ClickableCardList,
  ClickableCardRow,
  EmptyState,
  SearchInput,
  Skeleton,
  StatusBadge,
} from '@/shared/ui'

export function TeacherClassesPage() {
  const navigate = useNavigate()
  const classesQuery = useTeacherClasses()
  const [search, setSearch] = useState('')

  const classes = useMemo(() => classesQuery.data ?? [], [classesQuery.data])

  const filtered = useMemo(() => {
    const q = search.trim()
    if (!q) return classes
    return classes.filter(
      (cls) =>
        cls.name.includes(q) ||
        cls.subject.includes(q) ||
        cls.room.includes(q),
    )
  }, [classes, search])

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="הכיתות שלי"
        subtitle="בחירת כיתה לניהול נוכחות, אירועי שיעור, מבחנים וציונים"
      />

      <SearchInput
        value={search}
        onChange={setSearch}
        placeholder="חיפוש לפי שם כיתה, מקצוע או חדר..."
        className="max-w-110"
      />

      {classesQuery.isPending ? (
        <div className="flex flex-col gap-2.5">
          {Array.from({ length: 3 }, (_, index) => (
            <Skeleton key={index} className="h-18.5 w-full rounded-card" />
          ))}
        </div>
      ) : filtered.length === 0 ? (
        <EmptyState
          icon={BookOpen}
          title="לא נמצאו כיתות תואמות"
          description="נסו לשנות את מילות החיפוש כדי לראות כיתות נוספות."
        />
      ) : (
        <ClickableCardList
          hint="לחיצה על כיתה פותחת את מסך הנוכחות ואירועי השיעור"
          gridClassName="grid-cols-[minmax(0,1.6fr)_minmax(0,0.7fr)_minmax(0,0.8fr)_minmax(0,0.8fr)_minmax(0,1.3fr)]"
          columns={[
            { id: 'class', label: 'כיתה ומקצוע' },
            { id: 'room', label: 'חדר' },
            { id: 'students', label: 'תלמידים' },
            { id: 'hours', label: 'ש״ש' },
            { id: 'nextLesson', label: 'שיעור קרוב' },
          ]}
        >
          {filtered.map((cls) => (
            <ClickableCardRow
              key={cls.id}
              className="min-h-18.5"
              trailing="chevron"
              ariaLabel={`פתיחת כיתה ${cls.subject} ${cls.name}`}
              onClick={() => navigate(`/teacher/classes/${cls.id}/attendance`)}
            >
              <div className="grid grid-cols-[minmax(0,1.6fr)_minmax(0,0.7fr)_minmax(0,0.8fr)_minmax(0,0.8fr)_minmax(0,1.3fr)] items-center gap-4">
                <div className="min-w-0">
                  <p className="truncate text-[15px] font-semibold text-ink">
                    {cls.subject}
                  </p>
                  <p className="mt-0.5 truncate text-[13px] text-muted">
                    כיתה {cls.name} · {cls.gradeLevel}
                  </p>
                </div>

                <span className="text-[14px] text-muted">חדר {cls.room}</span>

                <span className="text-[14px] text-ink">
                  {cls.studentCount} תלמידים
                </span>

                <span className="text-[14px] text-muted">
                  {cls.weeklyHours} שעות
                </span>

                <div>
                  <StatusBadge tone="info" label={cls.nextLessonLabel} />
                </div>
              </div>
            </ClickableCardRow>
          ))}
        </ClickableCardList>
      )}
    </div>
  )
}
