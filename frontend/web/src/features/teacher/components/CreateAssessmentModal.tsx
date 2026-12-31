import { Controller, useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useCreateClassAssessment } from '@/features/teacher/queries'
import type { AssessmentType } from '@/features/teacher/types'
import { Button, FormField, Input, Modal, Select } from '@/shared/ui'

const ASSESSMENT_TYPE_OPTIONS = [
  { value: 'EXAM', label: 'מבחן' },
  { value: 'QUIZ', label: 'בוחן' },
  { value: 'ASSIGNMENT', label: 'עבודה' },
  { value: 'PROJECT', label: 'פרויקט' },
]

const createAssessmentSchema = z.object({
  title: z
    .string()
    .trim()
    .min(1, 'יש להזין שם הערכה')
    .max(120, 'שם ההערכה יכול להכיל עד 120 תווים'),
  type: z.enum(['EXAM', 'QUIZ', 'ASSIGNMENT', 'PROJECT']),
  date: z.string().min(1, 'יש לבחור תאריך'),
  weightPercent: z
    .number({ message: 'יש להזין משקל מספרי' })
    .min(1, 'המשקל חייב להיות לפחות 1%')
    .max(100, 'המשקל לא יכול לעלות על 100%'),
})

type CreateAssessmentValues = z.infer<typeof createAssessmentSchema>

export interface CreateAssessmentModalProps {
  classId: string
  open: boolean
  onOpenChange: (open: boolean) => void
  onCreated?: (title: string) => void
}

export function CreateAssessmentModal({
  classId,
  open,
  onOpenChange,
  onCreated,
}: CreateAssessmentModalProps) {
  const createMutation = useCreateClassAssessment(classId)

  const {
    register,
    control,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<CreateAssessmentValues>({
    resolver: zodResolver(createAssessmentSchema),
    defaultValues: {
      title: '',
      type: 'EXAM',
      date: new Date().toISOString().slice(0, 10),
      weightPercent: 25,
    },
  })

  const handleClose = (nextOpen: boolean) => {
    if (!nextOpen) {
      reset()
    }
    onOpenChange(nextOpen)
  }

  const onSubmit = async (values: CreateAssessmentValues) => {
    const created = await createMutation.mutateAsync({
      title: values.title,
      type: values.type as AssessmentType,
      date: values.date,
      weightPercent: values.weightPercent,
    })
    onCreated?.(created.title)
    handleClose(false)
  }

  return (
    <Modal
      open={open}
      onOpenChange={handleClose}
      title="הוספת הערכה חדשה"
      description="לאחר היצירה ניתן להזין ציונים והערות לכל תלמיד בכיתה"
      size="md"
      footer={
        <>
          <Button variant="secondary" onClick={() => handleClose(false)}>
            ביטול
          </Button>
          <Button
            type="submit"
            form="create-assessment-form"
            loading={createMutation.isPending}
          >
            יצירת הערכה
          </Button>
        </>
      }
    >
      <form
        id="create-assessment-form"
        onSubmit={handleSubmit(onSubmit)}
        className="flex flex-col gap-4"
        noValidate
      >
        <FormField
          label="שם ההערכה"
          htmlFor="asm-title"
          required
          error={errors.title?.message}
        >
          <Input
            id="asm-title"
            placeholder="לדוגמה: בוחן בנושא נגזרות"
            hasError={Boolean(errors.title)}
            {...register('title')}
          />
        </FormField>

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <FormField
            label="סוג הערכה"
            htmlFor="asm-type"
            required
            error={errors.type?.message}
          >
            <Controller
              name="type"
              control={control}
              render={({ field }) => (
                <Select
                  id="asm-type"
                  value={field.value}
                  onValueChange={field.onChange}
                  options={ASSESSMENT_TYPE_OPTIONS}
                  hasError={Boolean(errors.type)}
                />
              )}
            />
          </FormField>

          <FormField
            label="משקל (%)"
            htmlFor="asm-weight"
            required
            error={errors.weightPercent?.message}
          >
            <Input
              id="asm-weight"
              type="number"
              min={1}
              max={100}
              dir="ltr"
              className="text-start"
              hasError={Boolean(errors.weightPercent)}
              {...register('weightPercent', { valueAsNumber: true })}
            />
          </FormField>
        </div>

        <FormField
          label="תאריך ההערכה"
          htmlFor="asm-date"
          required
          error={errors.date?.message}
        >
          <Input
            id="asm-date"
            type="date"
            hasError={Boolean(errors.date)}
            {...register('date')}
          />
        </FormField>
      </form>
    </Modal>
  )
}
