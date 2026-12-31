import { useMemo, useState } from 'react'
import { GraduationCap, Plus, Trash2 } from 'lucide-react'
import { useNavigate, useParams } from 'react-router-dom'
import { CreateAssessmentModal } from '@/features/teacher/components/CreateAssessmentModal'
import {
  useDeleteOfferingAssessment,
  useOfferingAssessments,
  useTeacherCourseOfferings,
} from '@/features/teacher/queries'
import { useTeacherScope } from '@/features/teacher/useTeacherScope'
import { getErrorMessage } from '@/shared/api'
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
import { ASSESSMENT_TYPE_LABELS } from '@/shared/utils/enums'

export function TeacherAssessmentsPage() {
  const { classId = '' } = useParams<{ classId: string }>()
  const navigate = useNavigate()
  const { scope } = useTeacherScope()
  const [createOpen, setCreateOpen] = useState(false)
  const [feedback, setFeedback] = useState<{
    tone: 'success' | 'error'
    message: string
  } | null>(null)

  const offeringsQuery = useTeacherCourseOfferings(scope)
  const assessmentsQuery = useOfferingAssessments(scope, classId)
  const deleteMutation = useDeleteOfferingAssessment(scope, classId)

  const offering = (offeringsQuery.data ?? []).find((o) => o.id === classId)
  const assessments = useMemo(
    () => assessmentsQuery.data ?? [],
    [assessmentsQuery.data],
  )
  const totalWeight = useMemo(
    () => assessments.reduce((sum, item) => sum + item.weight, 0),
    [assessments],
  )

  const handleDelete = async (assessmentId: string, name: string) => {
    setFeedback(null)
    try {
      await deleteMutation.mutateAsync(assessmentId)
      setFeedback({
        tone: 'success',
        message: `ההערכה "${name}" נמחקה.`,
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
        title="מבחנים וציונים"
        subtitle={
          offering ? `${offering.courseName} · ${offering.name}` : undefined
        }
        actions={
          <div className="flex flex-wrap items-center gap-2.5">
            {assessments.length > 0 ? (
              <StatusBadge
                tone={totalWeight === 100 ? 'active' : 'pending'}
                label={`סה״כ משקל: ${totalWeight}% / 100%`}
              />
            ) : null}
            <Button onClick={() => setCreateOpen(true)}>
              <Plus size={16} strokeWidth={1.75} aria-hidden="true" />
              הוספת הערכה
            </Button>
          </div>
        }
      />

      {feedback ? (
        <AlertBanner tone={feedback.tone}>{feedback.message}</AlertBanner>
      ) : null}

      {assessmentsQuery.isError ? (
        <AlertBanner
          tone="error"
          title="שגיאה בטעינת ההערכות"
          action={
            <Button
              variant="secondary"
              size="sm"
              onClick={() => void assessmentsQuery.refetch()}
            >
              נסה שוב
            </Button>
          }
        >
          {getErrorMessage(assessmentsQuery.error)}
        </AlertBanner>
      ) : assessmentsQuery.isPending ? (
        <div className="flex flex-col gap-2.5">
          {Array.from({ length: 3 }, (_, index) => (
            <Skeleton key={index} className="h-16 w-full rounded-card" />
          ))}
        </div>
      ) : assessments.length === 0 ? (
        <EmptyState
          icon={GraduationCap}
          title="אין הערכות עדיין"
          description="ניתן להוסיף מבחן, בוחן או עבודה ולהזין ציונים עבור תלמידי הקבוצה."
          action={
            <Button onClick={() => setCreateOpen(true)}>
              <Plus size={16} strokeWidth={1.75} aria-hidden="true" />
              הוספת הערכה
            </Button>
          }
        />
      ) : (
        <ClickableCardList
          hint="לחיצה על הערכה פותחת את מסך הזנת הציונים והפרסום"
          gridClassName="grid-cols-[minmax(0,1.8fr)_minmax(0,0.8fr)_minmax(0,0.6fr)_minmax(0,0.7fr)_minmax(0,0.8fr)]"
          columns={[
            { id: 'name', label: 'שם ההערכה' },
            { id: 'type', label: 'סוג' },
            { id: 'weight', label: 'משקל' },
            { id: 'maxScore', label: 'ציון מרבי' },
            { id: 'status', label: 'סטטוס פרסום' },
          ]}
        >
          {assessments.map((assessment) => (
            <ClickableCardRow
              key={assessment.id}
              trailing={
                !assessment.isPublished ? (
                  <button
                    type="button"
                    aria-label={`מחיקת ההערכה ${assessment.name}`}
                    disabled={deleteMutation.isPending}
                    onClick={() =>
                      void handleDelete(assessment.id, assessment.name)
                    }
                    className="inline-flex size-7 items-center justify-center rounded-md text-placeholder transition-colors hover:bg-danger-bg hover:text-danger-text"
                  >
                    <Trash2 size={15} strokeWidth={1.75} aria-hidden="true" />
                  </button>
                ) : (
                  'chevron'
                )
              }
              ariaLabel={`הזנת ציונים עבור ${assessment.name}`}
              onClick={() =>
                navigate(
                  `/teacher/classes/${classId}/assessments/${assessment.id}`,
                )
              }
            >
              <div className="grid grid-cols-[minmax(0,1.8fr)_minmax(0,0.8fr)_minmax(0,0.6fr)_minmax(0,0.7fr)_minmax(0,0.8fr)] items-center gap-4">
                <div className="min-w-0">
                  <p className="truncate text-[15px] font-medium text-ink">
                    {assessment.name}
                  </p>
                  {assessment.isExternal ? (
                    <p className="text-[12px] text-muted">הערכה חיצונית</p>
                  ) : null}
                </div>

                <div>
                  <StatusBadge
                    tone={
                      assessment.type === 'EXAM' || assessment.type === 'TEST'
                        ? 'info'
                        : 'archived'
                    }
                    label={ASSESSMENT_TYPE_LABELS[assessment.type]}
                  />
                </div>

                <span className="text-[14px] text-muted">
                  {assessment.weight}%
                </span>

                <span className="text-[14px] text-muted tabular-nums">
                  {assessment.maxScore}
                </span>

                <div>
                  <StatusBadge
                    tone={assessment.isPublished ? 'active' : 'pending'}
                    label={assessment.isPublished ? 'מפורסם' : 'טיוטה'}
                    withDot
                  />
                </div>
              </div>
            </ClickableCardRow>
          ))}
        </ClickableCardList>
      )}

      <CreateAssessmentModal
        classId={classId}
        open={createOpen}
        onOpenChange={setCreateOpen}
        onCreated={(name) =>
          setFeedback({
            tone: 'success',
            message: `ההערכה "${name}" נוצרה בהצלחה.`,
          })
        }
      />
    </div>
  )
}
