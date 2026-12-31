import { useMemo, useState } from 'react'
import { Save } from 'lucide-react'
import { Link, useParams } from 'react-router-dom'
import {
  useAssessmentGrades,
  useSaveAssessmentGrades,
} from '@/features/teacher/queries'
import type {
  AssessmentType,
  StudentGradeEntryRow,
  TeacherAssessmentSummary,
} from '@/features/teacher/types'
import {
  AlertBanner,
  Button,
  EmptyState,
  Input,
  Skeleton,
  StatusBadge,
} from '@/shared/ui'
import { formatDate, getInitials } from '@/shared/utils/formatters'

const ASSESSMENT_TYPE_LABELS: Record<AssessmentType, string> = {
  EXAM: 'מבחן',
  QUIZ: 'בוחן',
  ASSIGNMENT: 'עבודה',
  PROJECT: 'פרויקט',
}

function GradeEntryEditor({
  classId,
  assessment,
  initialEntries,
}: {
  classId: string
  assessment: TeacherAssessmentSummary
  initialEntries: readonly StudentGradeEntryRow[]
}) {
  const saveMutation = useSaveAssessmentGrades(classId, assessment.id)
  const [entries, setEntries] = useState<StudentGradeEntryRow[]>(() =>
    initialEntries.map((row) => ({ ...row })),
  )
  const [isDirty, setIsDirty] = useState(false)
  const [savedBanner, setSavedBanner] = useState(false)
  const [validationError, setValidationError] = useState<string | null>(null)

  const stats = useMemo(() => {
    const scored = entries.filter(
      (row) => row.score !== null && !Number.isNaN(row.score),
    )
    const avg =
      scored.length > 0
        ? Math.round(
            (scored.reduce((acc, row) => acc + (row.score ?? 0), 0) /
              scored.length) *
              10,
          ) / 10
        : null
    return {
      gradedCount: scored.length,
      total: entries.length,
      average: avg,
    }
  }, [entries])

  const handleScoreChange = (studentId: string, rawValue: string) => {
    setSavedBanner(false)
    setValidationError(null)
    setIsDirty(true)
    setEntries((prev) =>
      prev.map((row) => {
        if (row.studentId !== studentId) return row
        if (rawValue.trim() === '') {
          return { ...row, score: null }
        }
        const parsed = Number(rawValue)
        return { ...row, score: Number.isNaN(parsed) ? null : parsed }
      }),
    )
  }

  const handleCommentChange = (studentId: string, comment: string) => {
    setSavedBanner(false)
    setIsDirty(true)
    setEntries((prev) =>
      prev.map((row) =>
        row.studentId === studentId ? { ...row, comment } : row,
      ),
    )
  }

  const handleSave = async () => {
    const invalid = entries.find(
      (row) => row.score !== null && (row.score < 0 || row.score > 100),
    )
    if (invalid) {
      setValidationError(
        `הציון של ${invalid.fullName} חייב להיות בין 0 ל-100.`,
      )
      return
    }
    setValidationError(null)
    await saveMutation.mutateAsync(entries)
    setIsDirty(false)
    setSavedBanner(true)
  }

  return (
    <div className="flex flex-col gap-6">
      {/* Header & Summary Card */}
      <div className="flex flex-wrap items-center justify-between gap-4 rounded-card border border-border-shell bg-sidebar p-5">
        <div>
          <div className="flex flex-wrap items-center gap-2.5">
            <h1 className="text-[24px] font-bold text-ink">
              {assessment.title}
            </h1>
            <StatusBadge
              tone="info"
              label={ASSESSMENT_TYPE_LABELS[assessment.type]}
            />
          </div>
          <p className="mt-1 text-[14px] text-muted">
            תאריך: {formatDate(assessment.date)} · משקל:{' '}
            {assessment.weightPercent}% · הוזנו: {stats.gradedCount} מתוך{' '}
            {stats.total} · ממוצע כיתתי:{' '}
            <strong className="text-ink">
              {stats.average !== null ? stats.average : '—'}
            </strong>
          </p>
        </div>

        <Button
          loading={saveMutation.isPending}
          disabled={!isDirty}
          onClick={() => void handleSave()}
        >
          <Save size={16} strokeWidth={1.75} aria-hidden="true" />
          שמירת ציונים
        </Button>
      </div>

      {validationError ? (
        <AlertBanner tone="error">{validationError}</AlertBanner>
      ) : null}

      {savedBanner ? (
        <AlertBanner tone="success">
          הציונים נשמרו בהצלחה ועדכנו את ממוצע ההערכה.
        </AlertBanner>
      ) : null}

      {/* Grade Entry Rows */}
      <div className="rounded-card border border-border-shell bg-canvas">
        <div className="grid grid-cols-[minmax(0,1.4fr)_120px_minmax(0,1.8fr)] items-center gap-4 border-b border-border-shell bg-sidebar px-5 py-3 text-[13px] font-semibold text-muted">
          <span>תלמיד</span>
          <span>ציון (0–100)</span>
          <span>הערה מילולית</span>
        </div>

        <div className="divide-y divide-border-divider">
          {entries.map((row) => {
            const [first, ...rest] = row.fullName.split(' ')
            const initials = getInitials(first, rest.join(' '))
            const hasScoreError =
              row.score !== null && (row.score < 0 || row.score > 100)

            return (
              <div
                key={row.studentId}
                className="grid grid-cols-[minmax(0,1.4fr)_120px_minmax(0,1.8fr)] items-center gap-4 px-5 py-3"
              >
                <div className="flex min-w-0 items-center gap-3">
                  <span
                    className="flex size-8.5 shrink-0 items-center justify-center rounded-full bg-nav-active text-[12px] font-semibold text-ink"
                    aria-hidden="true"
                  >
                    {initials}
                  </span>
                  <span className="truncate text-[15px] font-medium text-ink">
                    {row.fullName}
                  </span>
                </div>

                <Input
                  type="number"
                  min={0}
                  max={100}
                  dir="ltr"
                  className="text-center tabular-nums"
                  placeholder="—"
                  aria-label={`ציון עבור ${row.fullName}`}
                  hasError={hasScoreError}
                  value={row.score === null ? '' : String(row.score)}
                  onChange={(event) =>
                    handleScoreChange(row.studentId, event.target.value)
                  }
                />

                <Input
                  placeholder="הערה לתלמיד (אופציונלי)..."
                  aria-label={`הערה עבור ${row.fullName}`}
                  value={row.comment}
                  onChange={(event) =>
                    handleCommentChange(row.studentId, event.target.value)
                  }
                />
              </div>
            )
          })}
        </div>
      </div>
    </div>
  )
}

export function TeacherGradeEntryPage() {
  const { classId = '', assessmentId = '' } = useParams<{
    classId: string
    assessmentId: string
  }>()

  const gradesQuery = useAssessmentGrades(classId, assessmentId)
  const assessment = gradesQuery.data?.assessment ?? null
  const entries = gradesQuery.data?.entries ?? []

  return (
    <div className="flex flex-col gap-6">
      <nav
        aria-label="פירורי לחם"
        className="flex items-center gap-2 text-[14px] text-muted"
      >
        <Link
          to={`/teacher/classes/${classId}/assessments`}
          className="transition-colors hover:text-ink hover:underline"
        >
          מבחנים וציונים
        </Link>
        <span aria-hidden="true">/</span>
        <span className="font-medium text-ink">
          {assessment?.title ?? 'הזנת ציונים'}
        </span>
      </nav>

      {gradesQuery.isPending ? (
        <div className="flex flex-col gap-3">
          <Skeleton className="h-24 w-full rounded-card" />
          <Skeleton className="h-64 w-full rounded-card" />
        </div>
      ) : !assessment ? (
        <EmptyState
          title="ההערכה לא נמצאה"
          description="ייתכן שההערכה הוסרה או שהקישור שגוי."
          action={
            <Link to={`/teacher/classes/${classId}/assessments`}>
              <Button variant="secondary">חזרה לרשימת ההערכות</Button>
            </Link>
          }
        />
      ) : (
        <GradeEntryEditor
          key={assessment.id}
          classId={classId}
          assessment={assessment}
          initialEntries={entries}
        />
      )}
    </div>
  )
}
