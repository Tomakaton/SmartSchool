import { useState } from 'react'
import { GraduationCap, Plus } from 'lucide-react'
import { useNavigate, useParams } from 'react-router-dom'
import { CreateAssessmentModal } from '@/features/teacher/components/CreateAssessmentModal'
import {
  useClassAssessments,
  useTeacherClass,
} from '@/features/teacher/queries'
import type { AssessmentType } from '@/features/teacher/types'
import { PageHeader } from '@/shared/layout'
import {
  AlertBanner,
  Button,
  ClickableCardList,
  ClickableCardRow,
  EmptyState,
  Skeleton,
  StatusBadge,
} from '@/shared/ui'
import { formatDate } from '@/shared/utils/formatters'

const ASSESSMENT_TYPE_LABELS: Record<AssessmentType, string> = {
  EXAM: 'מבחן',
  QUIZ: 'בוחן',
  ASSIGNMENT: 'עבודה',
  PROJECT: 'פרויקט',
}

export function TeacherAssessmentsPage() {
  const { classId = '' } = useParams<{ classId: string }>()
  const navigate = useNavigate()
  const [createOpen, setCreateOpen] = useState(false)
  const [feedback, setFeedback] = useState<string | null>(null)

  const classQuery = useTeacherClass(classId)
  const assessmentsQuery = useClassAssessments(classId)

  const assessments = assessmentsQuery.data ?? []
  const cls = classQuery.data

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="מבחנים וציונים"
        subtitle={cls ? `${cls.subject} · כיתה ${cls.name}` : undefined}
        actions={
          <Button onClick={() => setCreateOpen(true)}>
            <Plus size={16} strokeWidth={1.75} aria-hidden="true" />
            הוספת הערכה
          </Button>
        }
      />

      {feedback ? <AlertBanner tone="success">{feedback}</AlertBanner> : null}

      {assessmentsQuery.isPending ? (
        <div className="flex flex-col gap-2.5">
          {Array.from({ length: 3 }, (_, index) => (
            <Skeleton key={index} className="h-16 w-full rounded-card" />
          ))}
        </div>
      ) : assessments.length === 0 ? (
        <EmptyState
          icon={GraduationCap}
          title="אין הערכות עדיין"
          description="ניתן להוסיף מבחן, בוחן או עבודה ולהזין ציונים עבור תלמידי הכיתה."
          action={
            <Button onClick={() => setCreateOpen(true)}>
              <Plus size={16} strokeWidth={1.75} aria-hidden="true" />
              הוספת הערכה
            </Button>
          }
        />
      ) : (
        <ClickableCardList
          hint="לחיצה על הערכה פותחת את מסך הזנת הציונים"
          gridClassName="grid-cols-[minmax(0,1.8fr)_minmax(0,0.7fr)_minmax(0,0.8fr)_minmax(0,0.6fr)_minmax(0,0.9fr)_minmax(0,0.7fr)]"
          columns={[
            { id: 'title', label: 'שם ההערכה' },
            { id: 'type', label: 'סוג' },
            { id: 'date', label: 'תאריך' },
            { id: 'weight', label: 'משקל' },
            { id: 'progress', label: 'הוזנו ציונים' },
            { id: 'average', label: 'ממוצע' },
          ]}
        >
          {assessments.map((assessment) => {
            const isComplete =
              assessment.gradedCount === assessment.totalStudents

            return (
              <ClickableCardRow
                key={assessment.id}
                trailing="chevron"
                ariaLabel={`הזנת ציונים עבור ${assessment.title}`}
                onClick={() =>
                  navigate(
                    `/teacher/classes/${classId}/assessments/${assessment.id}`,
                  )
                }
              >
                <div className="grid grid-cols-[minmax(0,1.8fr)_minmax(0,0.7fr)_minmax(0,0.8fr)_minmax(0,0.6fr)_minmax(0,0.9fr)_minmax(0,0.7fr)] items-center gap-4">
                  <span className="truncate text-[15px] font-medium text-ink">
                    {assessment.title}
                  </span>

                  <div>
                    <StatusBadge
                      tone={assessment.type === 'EXAM' ? 'info' : 'archived'}
                      label={ASSESSMENT_TYPE_LABELS[assessment.type]}
                    />
                  </div>

                  <span className="text-[14px] text-muted">
                    {formatDate(assessment.date)}
                  </span>

                  <span className="text-[14px] text-muted">
                    {assessment.weightPercent}%
                  </span>

                  <div>
                    <StatusBadge
                      tone={isComplete ? 'active' : 'pending'}
                      label={`${assessment.gradedCount} / ${assessment.totalStudents}`}
                    />
                  </div>

                  <span className="text-[15px] font-semibold text-ink tabular-nums">
                    {assessment.averageScore !== null
                      ? assessment.averageScore
                      : '—'}
                  </span>
                </div>
              </ClickableCardRow>
            )
          })}
        </ClickableCardList>
      )}

      <CreateAssessmentModal
        classId={classId}
        open={createOpen}
        onOpenChange={setCreateOpen}
        onCreated={(title) =>
          setFeedback(`ההערכה "${title}" נוצרה בהצלחה.`)
        }
      />
    </div>
  )
}
