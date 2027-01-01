import { useMemo, useState } from 'react'
import { CheckSquare } from 'lucide-react'
import {
  useStudentFinalOutcomes,
  useStudentGrades,
} from '@/features/student/queries'
import { useStudentScope } from '@/features/student/useStudentScope'
import { getErrorMessage } from '@/shared/api'
import { PageHeader } from '@/shared/layout'
import {
  AlertBanner,
  Button,
  EmptyState,
  FilterPills,
  PaginationBar,
  Skeleton,
  StatusBadge,
} from '@/shared/ui'
import { ASSESSMENT_TYPE_LABELS } from '@/shared/utils/enums'
import { formatDate } from '@/shared/utils/formatters'

const PAGE_SIZE = 20

export function StudentGradesPage() {
  const { scope } = useStudentScope()
  const [page, setPage] = useState(1)
  const [courseFilter, setCourseFilter] = useState<string>('ALL')

  const gradesQuery = useStudentGrades(scope, { page, limit: PAGE_SIZE })
  const finalOutcomesQuery = useStudentFinalOutcomes(scope)

  const grades = useMemo(
    () => gradesQuery.data?.items ?? [],
    [gradesQuery.data?.items],
  )
  const finalOutcomes = useMemo(
    () => finalOutcomesQuery.data ?? [],
    [finalOutcomesQuery.data],
  )

  const courses = useMemo(() => {
    return Array.from(new Set(grades.map((g) => g.assessment.courseName)))
  }, [grades])

  const activeCourseFilter =
    courseFilter === 'ALL' || courses.includes(courseFilter)
      ? courseFilter
      : 'ALL'

  const filtered = useMemo(() => {
    if (activeCourseFilter === 'ALL') return grades
    return grades.filter((g) => g.assessment.courseName === activeCourseFilter)
  }, [grades, activeCourseFilter])

  const averageScore = useMemo(() => {
    if (filtered.length === 0) return null
    const sum = filtered.reduce((acc, item) => acc + item.score, 0)
    return Math.round((sum / filtered.length) * 10) / 10
  }, [filtered])

  const totalItems = gradesQuery.data?.total ?? 0
  const totalPages = Math.max(1, Math.ceil(totalItems / PAGE_SIZE))

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="ציונים"
        subtitle="ציוני מבחנים, בחנים, עבודות וציונים סופיים בקורסים"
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

      {gradesQuery.isError ? (
        <AlertBanner tone="error">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <span>{getErrorMessage(gradesQuery.error)}</span>
            <Button
              variant="secondary"
              size="sm"
              onClick={() => void gradesQuery.refetch()}
            >
              ניסיון חוזר
            </Button>
          </div>
        </AlertBanner>
      ) : null}

      {finalOutcomes.length > 0 ? (
        <section className="flex flex-col gap-3">
          <h2 className="text-[18px] font-medium text-ink">
            ציונים סופיים בקורסים
          </h2>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {finalOutcomes.map((outcome) => (
              <div
                key={outcome.courseOfferingId}
                className="flex items-center justify-between gap-4 rounded-card border border-border-card bg-canvas px-5 py-4 shadow-card"
              >
                <div className="min-w-0">
                  <p className="truncate text-[16px] font-semibold text-ink">
                    {outcome.courseName}
                  </p>
                  <div className="mt-1.5 flex flex-wrap items-center gap-2">
                    <StatusBadge
                      tone={outcome.isFinal ? 'active' : 'pending'}
                      label={outcome.isFinal ? 'סופי' : 'ביניים'}
                      withDot
                    />
                    <span className="text-[12px] text-muted">
                      עודכן {formatDate(outcome.calculatedAt)}
                    </span>
                  </div>
                </div>
                <span className="shrink-0 text-[28px] leading-none font-semibold text-ink tabular-nums">
                  {Math.round(outcome.finalScore * 10) / 10}
                </span>
              </div>
            ))}
          </div>
        </section>
      ) : null}

      {courses.length > 1 ? (
        <FilterPills
          ariaLabel="סינון ציונים לפי קורס"
          value={activeCourseFilter}
          onChange={setCourseFilter}
          options={[
            { value: 'ALL', label: 'הכל', count: grades.length },
            ...courses.map((course) => ({
              value: course,
              label: course,
              count: grades.filter((g) => g.assessment.courseName === course)
                .length,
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
      ) : filtered.length === 0 ? (
        <EmptyState
          icon={CheckSquare}
          title="אין ציונים להצגה"
          description="טרם פורסמו ציונים עבור הסינון שנבחר."
        />
      ) : (
        <div className="flex flex-col gap-6">
          <div className="divide-y divide-border-divider border-t border-b border-border-divider">
            {filtered.map((item) => {
              const typeLabel =
                ASSESSMENT_TYPE_LABELS[item.assessment.type] ??
                item.assessment.type
              return (
                <div
                  key={item.id}
                  className="flex items-center justify-between gap-6 py-4"
                >
                  <div className="min-w-0">
                    <p className="text-[19px] leading-snug font-semibold text-ink">
                      {item.assessment.name} ({typeLabel})
                    </p>
                    <p className="mt-1 text-[14px] text-muted">
                      {item.assessment.courseName} -{' '}
                      {item.assessment.instructorName}
                    </p>
                    <p className="mt-0.5 text-[13px] text-muted">
                      משקל: {item.assessment.weight}%
                      {item.assessment.maxScore !== 100
                        ? ` · מתוך ${item.assessment.maxScore}`
                        : ''}
                    </p>
                  </div>

                  <div className="shrink-0 text-[32px] leading-none font-semibold text-ink tabular-nums">
                    {item.score}
                  </div>
                </div>
              )
            })}
          </div>

          {totalPages > 1 ? (
            <PaginationBar
              page={page}
              totalPages={totalPages}
              summary={`סה״כ ${totalItems} ציונים`}
              onPageChange={(nextPage) => {
                setPage(nextPage)
                setCourseFilter('ALL')
              }}
            />
          ) : null}
        </div>
      )}
    </div>
  )
}
