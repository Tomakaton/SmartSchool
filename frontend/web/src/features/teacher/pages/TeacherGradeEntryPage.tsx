import { useMemo, useState } from 'react'
import { Eye, EyeOff, Save } from 'lucide-react'
import { Link, useParams } from 'react-router-dom'
import {
  useAssessmentResults,
  useOfferingAssessments,
  useOfferingStudents,
  usePublishAssessment,
  useRecordAssessmentScores,
} from '@/features/teacher/queries'
import type {
  AssessmentResponse,
  AssessmentStudentGradeResponse,
  TeacherOfferingStudentResponse,
  TeacherScope,
} from '@/features/teacher/types'
import { useTeacherScope } from '@/features/teacher/useTeacherScope'
import { getErrorMessage } from '@/shared/api'
import {
  AlertBanner,
  Button,
  EmptyState,
  Input,
  Skeleton,
  StatusBadge,
} from '@/shared/ui'
import { ASSESSMENT_TYPE_LABELS } from '@/shared/utils/enums'
import {
  formatDateTime,
  formatFullName,
  getInitials,
} from '@/shared/utils/formatters'

interface MergedGradeRow {
  studentId: string
  fullName: string
  homeroom: string | null
  scoreText: string
  originalScore: number | null
  recordedAt: string | null
}

function buildInitialRows(
  students: readonly TeacherOfferingStudentResponse[],
  results: readonly AssessmentStudentGradeResponse[],
): MergedGradeRow[] {
  const resultMap = new Map<string, AssessmentStudentGradeResponse>()
  for (const res of results) {
    resultMap.set(res.studentId, res)
  }

  return students.map((student) => {
    const existing = resultMap.get(student.id)
    return {
      studentId: student.id,
      fullName: formatFullName(student.firstName, student.lastName),
      homeroom: student.homeroom,
      scoreText: existing ? String(existing.rawScore) : '',
      originalScore: existing ? existing.rawScore : null,
      recordedAt: existing ? existing.recordedAt : null,
    }
  })
}

function GradeEntryEditor({
  scope,
  classId,
  assessment,
  initialRows,
}: {
  scope: TeacherScope
  classId: string
  assessment: AssessmentResponse
  initialRows: readonly MergedGradeRow[]
}) {
  const recordMutation = useRecordAssessmentScores(
    scope,
    classId,
    assessment.id,
  )
  const publishMutation = usePublishAssessment(scope, classId, assessment.id)

  const [rows, setRows] = useState<MergedGradeRow[]>(() =>
    initialRows.map((row) => ({ ...row })),
  )
  const [feedback, setFeedback] = useState<{
    tone: 'success' | 'error'
    message: string
  } | null>(null)

  const dirtyRows = useMemo(
    () =>
      rows.filter((row) => {
        const trimmed = row.scoreText.trim()
        if (!trimmed) return false
        const parsed = Number(trimmed)
        if (Number.isNaN(parsed)) return true
        return parsed !== row.originalScore
      }),
    [rows],
  )

  const stats = useMemo(() => {
    const validScores: number[] = []
    for (const row of rows) {
      const trimmed = row.scoreText.trim()
      if (!trimmed) continue
      const parsed = Number(trimmed)
      if (!Number.isNaN(parsed)) {
        validScores.push(parsed)
      }
    }
    const avg =
      validScores.length > 0
        ? Math.round(
            (validScores.reduce((acc, value) => acc + value, 0) /
              validScores.length) *
              10,
          ) / 10
        : null
    return {
      gradedCount: validScores.length,
      total: rows.length,
      average: avg,
    }
  }, [rows])

  const handleScoreChange = (studentId: string, scoreText: string) => {
    setFeedback(null)
    setRows((prev) =>
      prev.map((row) =>
        row.studentId === studentId ? { ...row, scoreText } : row,
      ),
    )
  }

  const handleSave = async () => {
    setFeedback(null)
    const toSave: { studentId: string; rawScore: number }[] = []

    for (const row of dirtyRows) {
      const parsed = Number(row.scoreText.trim())
      if (
        !Number.isInteger(parsed) ||
        parsed < 0 ||
        parsed > assessment.maxScore
      ) {
        setFeedback({
          tone: 'error',
          message: `הציון של ${row.fullName} חייב להיות מספר שלם בין 0 ל-${assessment.maxScore}.`,
        })
        return
      }
      toSave.push({ studentId: row.studentId, rawScore: parsed })
    }

    if (toSave.length === 0) return

    try {
      await recordMutation.mutateAsync(toSave)
      setRows((prev) =>
        prev.map((row) => {
          const saved = toSave.find((item) => item.studentId === row.studentId)
          return saved ? { ...row, originalScore: saved.rawScore } : row
        }),
      )
      setFeedback({
        tone: 'success',
        message: `נשמרו ${toSave.length} ציונים בהצלחה.`,
      })
    } catch (error) {
      setFeedback({
        tone: 'error',
        message: getErrorMessage(error),
      })
    }
  }

  const handleTogglePublish = async () => {
    setFeedback(null)
    try {
      await publishMutation.mutateAsync(!assessment.isPublished)
      setFeedback({
        tone: 'success',
        message: !assessment.isPublished
          ? 'ההערכה פורסמה בהצלחה לתלמידים והציון הסופי חושב מחדש.'
          : 'פרסום ההערכה בוטל והיא הועברה למצב טיוטה.',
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
      <div className="flex flex-wrap items-center justify-between gap-4 rounded-card border border-border-shell bg-sidebar p-5">
        <div>
          <div className="flex flex-wrap items-center gap-2.5">
            <h1 className="text-[24px] font-bold text-ink">
              {assessment.name}
            </h1>
            <StatusBadge
              tone="info"
              label={ASSESSMENT_TYPE_LABELS[assessment.type]}
            />
            <StatusBadge
              tone={assessment.isPublished ? 'active' : 'pending'}
              label={assessment.isPublished ? 'מפורסם' : 'טיוטה'}
              withDot
            />
          </div>
          <p className="mt-1 text-[14px] text-muted">
            משקל: {assessment.weight}% · ציון מרבי: {assessment.maxScore} ·
            הוזנו: {stats.gradedCount} מתוך {stats.total} · ממוצע כיתתי:{' '}
            <strong className="text-ink">
              {stats.average !== null ? stats.average : '—'}
            </strong>
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2.5">
          <Button
            variant="secondary"
            loading={publishMutation.isPending}
            onClick={() => void handleTogglePublish()}
          >
            {assessment.isPublished ? (
              <>
                <EyeOff size={16} strokeWidth={1.75} aria-hidden="true" />
                ביטול פרסום
              </>
            ) : (
              <>
                <Eye size={16} strokeWidth={1.75} aria-hidden="true" />
                פרסום הערכה
              </>
            )}
          </Button>

          <Button
            loading={recordMutation.isPending}
            disabled={dirtyRows.length === 0}
            onClick={() => void handleSave()}
          >
            <Save size={16} strokeWidth={1.75} aria-hidden="true" />
            שמירת ציונים
          </Button>
        </div>
      </div>

      {feedback ? (
        <AlertBanner tone={feedback.tone}>{feedback.message}</AlertBanner>
      ) : null}

      <div className="rounded-card border border-border-shell bg-canvas">
        <div className="grid grid-cols-[minmax(0,1.6fr)_140px_minmax(0,1fr)] items-center gap-4 border-b border-border-shell bg-sidebar px-5 py-3 text-[13px] font-semibold text-muted">
          <span>תלמיד</span>
          <span>ציון (0–{assessment.maxScore})</span>
          <span>עודכן לאחרונה</span>
        </div>

        <div className="divide-y divide-border-divider">
          {rows.map((row) => {
            const [first, ...rest] = row.fullName.split(' ')
            const initials = getInitials(first, rest.join(' '))
            const parsed =
              row.scoreText.trim() === '' ? null : Number(row.scoreText.trim())
            const hasScoreError =
              parsed !== null &&
              (!Number.isInteger(parsed) ||
                parsed < 0 ||
                parsed > assessment.maxScore)

            return (
              <div
                key={row.studentId}
                className="grid grid-cols-[minmax(0,1.6fr)_140px_minmax(0,1fr)] items-center gap-4 px-5 py-3"
              >
                <div className="flex min-w-0 items-center gap-3">
                  <span
                    className="flex size-8.5 shrink-0 items-center justify-center rounded-full bg-nav-active text-[12px] font-semibold text-ink"
                    aria-hidden="true"
                  >
                    {initials}
                  </span>
                  <div className="min-w-0">
                    <p className="truncate text-[15px] font-medium text-ink">
                      {row.fullName}
                    </p>
                    {row.homeroom ? (
                      <p className="text-[12px] text-muted">
                        כיתת אם: {row.homeroom}
                      </p>
                    ) : null}
                  </div>
                </div>

                <Input
                  type="number"
                  min={0}
                  max={assessment.maxScore}
                  step={1}
                  dir="ltr"
                  className="text-center tabular-nums"
                  placeholder="—"
                  aria-label={`ציון עבור ${row.fullName}`}
                  hasError={hasScoreError}
                  value={row.scoreText}
                  onChange={(event) =>
                    handleScoreChange(row.studentId, event.target.value)
                  }
                />

                <span className="text-[13px] text-muted">
                  {row.recordedAt ? formatDateTime(row.recordedAt) : 'טרם הוזן'}
                </span>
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
  const { scope } = useTeacherScope()

  const assessmentsQuery = useOfferingAssessments(scope, classId)
  const studentsQuery = useOfferingStudents(scope, classId)
  const resultsQuery = useAssessmentResults(scope, classId, assessmentId)

  const assessment =
    (assessmentsQuery.data ?? []).find((item) => item.id === assessmentId) ??
    null

  const initialRows = useMemo(
    () =>
      buildInitialRows(studentsQuery.data ?? [], resultsQuery.data ?? []),
    [studentsQuery.data, resultsQuery.data],
  )

  const isLoading =
    assessmentsQuery.isPending ||
    studentsQuery.isPending ||
    resultsQuery.isPending

  const error =
    assessmentsQuery.error ?? studentsQuery.error ?? resultsQuery.error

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
          {assessment?.name ?? 'הזנת ציונים'}
        </span>
      </nav>

      {error ? (
        <AlertBanner tone="error">{getErrorMessage(error)}</AlertBanner>
      ) : isLoading ? (
        <div className="flex flex-col gap-3">
          <Skeleton className="h-24 w-full rounded-card" />
          <Skeleton className="h-64 w-full rounded-card" />
        </div>
      ) : !scope || !assessment ? (
        <EmptyState
          title="ההערכה לא נמצאה"
          description="ייתכן שההערכה הוסרה או שהקישור שגוי."
          action={
            <Link
              to={`/teacher/classes/${classId}/assessments`}
              className="inline-flex h-9.5 items-center justify-center rounded-control border border-border-input bg-canvas px-4 text-[14px] font-medium text-ink transition-colors duration-150 hover:border-border-card-hover hover:bg-row-hover"
            >
              חזרה לרשימת ההערכות
            </Link>
          }
        />
      ) : (
        <GradeEntryEditor
          key={`${assessment.id}-${resultsQuery.dataUpdatedAt}`}
          scope={scope}
          classId={classId}
          assessment={assessment}
          initialRows={initialRows}
        />
      )}
    </div>
  )
}
