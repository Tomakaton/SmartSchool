import { useMemo, useState } from 'react'
import { CheckSquare } from 'lucide-react'
import { useStudentGrades } from '@/features/student/queries'
import type { StudentGradeItem } from '@/features/student/types'
import { PageHeader } from '@/shared/layout'
import {
  EmptyState,
  FilterPills,
  Skeleton,
  StatusBadge,
} from '@/shared/ui'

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

export function StudentGradesPage() {
  const gradesQuery = useStudentGrades()
  const [subjectFilter, setSubjectFilter] = useState<string>('ALL')

  const grades = useMemo(() => gradesQuery.data ?? [], [gradesQuery.data])

  const subjects = useMemo(() => {
    const unique = Array.from(new Set(grades.map((g) => g.subject)))
    return unique
  }, [grades])

  const filtered = useMemo(() => {
    if (subjectFilter === 'ALL') return grades
    return grades.filter((g) => g.subject === subjectFilter)
  }, [grades, subjectFilter])

  const averageScore = useMemo(() => {
    if (filtered.length === 0) return null
    const sum = filtered.reduce((acc, item) => acc + item.score, 0)
    return Math.round((sum / filtered.length) * 10) / 10
  }, [filtered])

  const groupedByDate = useMemo(() => {
    const groups = new Map<string, StudentGradeItem[]>()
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

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="ציונים"
        subtitle="ציוני מבחנים, בחנים ועבודות מסודרים לפי תאריך"
        actions={
          averageScore !== null ? (
            <StatusBadge
              tone="info"
              label={`ממוצע: ${averageScore}`}
              className="h-8 px-4 text-[14px]"
            />
          ) : null
        }
      />

      {subjects.length > 1 ? (
        <FilterPills
          ariaLabel="סינון ציונים לפי מקצוע"
          value={subjectFilter}
          onChange={setSubjectFilter}
          options={[
            { value: 'ALL', label: 'הכל', count: grades.length },
            ...subjects.map((subject) => ({
              value: subject,
              label: subject,
              count: grades.filter((g) => g.subject === subject).length,
            })),
          ]}
        />
      ) : null}

      {gradesQuery.isPending ? (
        <div className="flex flex-col gap-3">
          {Array.from({ length: 4 }, (_, index) => (
            <Skeleton key={index} className="h-20 w-full rounded-card" />
          ))}
        </div>
      ) : groupedByDate.length === 0 ? (
        <EmptyState
          icon={CheckSquare}
          title="אין ציונים להצגה"
          description="טרם פורסמו ציונים עבור הסינון שנבחר."
        />
      ) : (
        <div className="flex flex-col gap-8">
          {groupedByDate.map(([date, items]) => (
            <section key={date} className="flex flex-col">
              <h2 className="pb-3 text-[18px] font-medium text-ink">
                {formatHebrewDateHeading(date)}
              </h2>

              <div className="divide-y divide-border-divider border-t border-b border-border-divider">
                {items.map((item) => (
                  <div
                    key={item.id}
                    className="flex items-center justify-between gap-6 py-4"
                  >
                    <div className="min-w-0">
                      <p className="text-[19px] leading-snug font-semibold text-ink">
                        {item.title} ({item.assessmentTypeLabel})
                      </p>
                      <p className="mt-1 text-[14px] text-muted">
                        {item.subject} - {item.teacherName}
                      </p>
                      <p className="mt-0.5 text-[13px] text-muted">
                        משקל : {item.weightPercent}%
                      </p>
                    </div>

                    <div className="shrink-0 text-[32px] leading-none font-semibold text-ink tabular-nums">
                      {item.score}
                    </div>
                  </div>
                ))}
              </div>
            </section>
          ))}
        </div>
      )}
    </div>
  )
}
