import { useState } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useCreateOfferingAssessment } from '@/features/teacher/queries'
import { useTeacherScope } from '@/features/teacher/useTeacherScope'
import {
  applyApiFieldErrors,
  getErrorMessage,
  type AssessmentType,
} from '@/shared/api'
import { AlertBanner, Button, FormField, Input, Modal, Select } from '@/shared/ui'
import { ASSESSMENT_TYPE_OPTIONS } from '@/shared/utils/enums'

const createAssessmentSchema = z.object({
  name: z
    .string()
    .trim()
    .min(1, 'יש להזין שם הערכה')
    .max(200, 'שם ההערכה יכול להכיל עד 200 תווים'),
  type: z.enum([
    'TEST',
    'QUIZ',
    'PROJECT',
    'HOMEWORK',
    'EXAM',
    'LAB',
    'PARTICIPATION',
    'OTHER',
  ]),
  weight: z
    .number({ message: 'יש להזין משקל מספרי' })
    .int('המשקל חייב להיות מספר שלם')
    .min(1, 'המשקל חייב להיות לפחות 1%')
    .max(100, 'המשקל לא יכול לעלות על 100%'),
  maxScore: z
    .number({ message: 'יש להזין ציון מרבי' })
    .int('הציון המרבי חייב להיות מספר שלם')
    .min(1, 'הציון המרבי חייב להיות לפחות 1'),
  isExternal: z.boolean(),
})

type CreateAssessmentValues = z.infer<typeof createAssessmentSchema>

export interface CreateAssessmentModalProps {
  classId: string
  open: boolean
  onOpenChange: (open: boolean) => void
  onCreated?: (name: string) => void
}

export function CreateAssessmentModal({
  classId,
  open,
  onOpenChange,
  onCreated,
}: CreateAssessmentModalProps) {
  const { scope } = useTeacherScope()
  const createMutation = useCreateOfferingAssessment(scope, classId)
  const [serverError, setServerError] = useState<string | null>(null)

  const {
    register,
    control,
    handleSubmit,
    reset,
    setError,
    formState: { errors },
  } = useForm<CreateAssessmentValues>({
    resolver: zodResolver(createAssessmentSchema),
    defaultValues: {
      name: '',
      type: 'TEST',
      weight: 25,
      maxScore: 100,
      isExternal: false,
    },
  })

  const handleClose = (nextOpen: boolean) => {
    if (!nextOpen) {
      reset()
      setServerError(null)
    }
    onOpenChange(nextOpen)
  }

  const onSubmit = async (values: CreateAssessmentValues) => {
    setServerError(null)
    try {
      const created = await createMutation.mutateAsync({
        name: values.name,
        type: values.type as AssessmentType,
        weight: values.weight,
        maxScore: values.maxScore,
        isExternal: values.isExternal,
      })
      onCreated?.(created.name)
      handleClose(false)
    } catch (error) {
      applyApiFieldErrors(error, (field, message) => {
        if (
          field === 'name' ||
          field === 'type' ||
          field === 'weight' ||
          field === 'maxScore'
        ) {
          setError(field, { message })
        }
      })
      setServerError(getErrorMessage(error))
    }
  }

  return (
    <Modal
      open={open}
      onOpenChange={handleClose}
      title="הוספת הערכה חדשה"
      description="לאחר היצירה ניתן להזין ציונים לכל תלמיד ולפרסם את ההערכה"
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
        {serverError ? (
          <AlertBanner tone="error">{serverError}</AlertBanner>
        ) : null}

        <FormField
          label="שם ההערכה"
          htmlFor="asm-name"
          required
          error={errors.name?.message}
        >
          <Input
            id="asm-name"
            placeholder="לדוגמה: בוחן בנושא נגזרות"
            hasError={Boolean(errors.name)}
            {...register('name')}
          />
        </FormField>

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

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <FormField
            label="משקל (%)"
            htmlFor="asm-weight"
            required
            error={errors.weight?.message}
          >
            <Input
              id="asm-weight"
              type="number"
              min={1}
              max={100}
              dir="ltr"
              className="text-start"
              hasError={Boolean(errors.weight)}
              {...register('weight', { valueAsNumber: true })}
            />
          </FormField>

          <FormField
            label="ציון מרבי"
            htmlFor="asm-max-score"
            required
            error={errors.maxScore?.message}
          >
            <Input
              id="asm-max-score"
              type="number"
              min={1}
              dir="ltr"
              className="text-start"
              hasError={Boolean(errors.maxScore)}
              {...register('maxScore', { valueAsNumber: true })}
            />
          </FormField>
        </div>

        <label className="flex cursor-pointer items-center gap-2.5 pt-1 text-[14px] text-ink">
          <input
            type="checkbox"
            className="size-4 rounded-xs accent-primary"
            {...register('isExternal')}
          />
          <span>הערכה חיצונית (לדוגמה: בחינת בגרות)</span>
        </label>
      </form>
    </Modal>
  )
}
