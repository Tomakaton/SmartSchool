import { useState } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useCreateInstitution } from '@/features/admin/queries'
import { applyApiFieldErrors, getErrorMessage } from '@/shared/api'
import { AlertBanner, Button, FormField, Input, Modal, Select } from '@/shared/ui'
import {
  INSTITUTION_TYPE_OPTIONS,
  TIME_ZONE_OPTIONS,
} from '@/shared/utils/enums'

const createInstitutionSchema = z.object({
  name: z
    .string()
    .trim()
    .min(1, 'יש להזין שם מוסד')
    .max(200, 'שם המוסד יכול להכיל עד 200 תווים'),
  institutionType: z
    .string()
    .trim()
    .min(1, 'יש לבחור סוג מוסד')
    .max(50, 'סוג המוסד יכול להכיל עד 50 תווים'),
  address: z.string().trim().max(500, 'הכתובת יכולה להכיל עד 500 תווים'),
  timeZoneId: z
    .string()
    .trim()
    .min(1, 'יש לבחור אזור זמן')
    .max(100, 'אזור הזמן יכול להכיל עד 100 תווים'),
  adminFirstName: z
    .string()
    .trim()
    .min(1, 'יש להזין שם פרטי')
    .max(100, 'שם פרטי יכול להכיל עד 100 תווים'),
  adminLastName: z
    .string()
    .trim()
    .min(1, 'יש להזין שם משפחה')
    .max(100, 'שם משפחה יכול להכיל עד 100 תווים'),
  adminEmail: z
    .string()
    .trim()
    .min(1, 'יש להזין כתובת דואר אלקטרוני')
    .email('כתובת הדואר האלקטרוני אינה תקינה')
    .max(256, 'כתובת הדואר האלקטרוני ארוכה מדי'),
})

type CreateInstitutionValues = z.infer<typeof createInstitutionSchema>

const FORM_FIELDS = new Set<keyof CreateInstitutionValues>([
  'name',
  'institutionType',
  'address',
  'timeZoneId',
  'adminFirstName',
  'adminLastName',
  'adminEmail',
])

export interface CreateInstitutionModalProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  onCreated?: (institutionName: string) => void
}

export function CreateInstitutionModal({
  open,
  onOpenChange,
  onCreated,
}: CreateInstitutionModalProps) {
  const createMutation = useCreateInstitution()
  const [serverError, setServerError] = useState<string | null>(null)

  const {
    register,
    control,
    handleSubmit,
    reset,
    setError,
    formState: { errors },
  } = useForm<CreateInstitutionValues>({
    resolver: zodResolver(createInstitutionSchema),
    defaultValues: {
      name: '',
      institutionType: 'תיכון',
      address: '',
      timeZoneId: 'Asia/Jerusalem',
      adminFirstName: '',
      adminLastName: '',
      adminEmail: '',
    },
  })

  const handleClose = (nextOpen: boolean) => {
    if (!nextOpen) {
      reset()
      setServerError(null)
    }
    onOpenChange(nextOpen)
  }

  const onSubmit = async (values: CreateInstitutionValues) => {
    setServerError(null)
    try {
      const created = await createMutation.mutateAsync({
        name: values.name,
        institutionType: values.institutionType,
        address: values.address || null,
        timeZoneId: values.timeZoneId,
        adminFirstName: values.adminFirstName,
        adminLastName: values.adminLastName,
        adminEmail: values.adminEmail,
      })
      onCreated?.(created.name)
      handleClose(false)
    } catch (error) {
      applyApiFieldErrors(error, (field, message) => {
        if (FORM_FIELDS.has(field as keyof CreateInstitutionValues)) {
          setError(field as keyof CreateInstitutionValues, { message })
        }
      })
      setServerError(getErrorMessage(error))
    }
  }

  return (
    <Modal
      open={open}
      onOpenChange={handleClose}
      title="הוספת מוסד חדש"
      description="המוסד ייווצר בסטטוס פעיל ויוגדר לו מנהל מוסד ראשוני"
      size="lg"
      footer={
        <>
          <Button variant="secondary" onClick={() => handleClose(false)}>
            ביטול
          </Button>
          <Button
            type="submit"
            form="create-institution-form"
            loading={createMutation.isPending}
          >
            יצירת מוסד
          </Button>
        </>
      }
    >
      <form
        id="create-institution-form"
        onSubmit={handleSubmit(onSubmit)}
        className="flex flex-col gap-6"
        noValidate
      >
        {serverError ? (
          <AlertBanner tone="error">{serverError}</AlertBanner>
        ) : null}

        <section className="flex flex-col gap-4">
          <h3 className="text-[16px] font-semibold text-ink">פרטי המוסד</h3>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <FormField
              label="שם המוסד"
              htmlFor="create-inst-name"
              required
              error={errors.name?.message}
            >
              <Input
                id="create-inst-name"
                placeholder="לדוגמה: תיכון בליך רמת גן"
                hasError={Boolean(errors.name)}
                {...register('name')}
              />
            </FormField>

            <FormField
              label="סוג מוסד"
              htmlFor="create-inst-type"
              required
              error={errors.institutionType?.message}
            >
              <Controller
                name="institutionType"
                control={control}
                render={({ field }) => (
                  <Select
                    id="create-inst-type"
                    value={field.value}
                    onValueChange={field.onChange}
                    options={INSTITUTION_TYPE_OPTIONS}
                    hasError={Boolean(errors.institutionType)}
                  />
                )}
              />
            </FormField>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <FormField
              label="כתובת (אופציונלי)"
              htmlFor="create-inst-address"
              error={errors.address?.message}
            >
              <Input
                id="create-inst-address"
                placeholder="רחוב, מספר בית ועיר..."
                hasError={Boolean(errors.address)}
                {...register('address')}
              />
            </FormField>

            <FormField
              label="אזור זמן"
              htmlFor="create-inst-tz"
              required
              error={errors.timeZoneId?.message}
            >
              <Controller
                name="timeZoneId"
                control={control}
                render={({ field }) => (
                  <Select
                    id="create-inst-tz"
                    value={field.value}
                    onValueChange={field.onChange}
                    options={TIME_ZONE_OPTIONS}
                    hasError={Boolean(errors.timeZoneId)}
                  />
                )}
              />
            </FormField>
          </div>
        </section>

        <section className="flex flex-col gap-4 border-t border-border-divider pt-5">
          <h3 className="text-[16px] font-semibold text-ink">
            מנהל מוסד ראשוני
          </h3>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <FormField
              label="שם פרטי"
              htmlFor="create-admin-first"
              required
              error={errors.adminFirstName?.message}
            >
              <Input
                id="create-admin-first"
                placeholder="שם פרטי של המנהל/ת..."
                hasError={Boolean(errors.adminFirstName)}
                {...register('adminFirstName')}
              />
            </FormField>

            <FormField
              label="שם משפחה"
              htmlFor="create-admin-last"
              required
              error={errors.adminLastName?.message}
            >
              <Input
                id="create-admin-last"
                placeholder="שם משפחה של המנהל/ת..."
                hasError={Boolean(errors.adminLastName)}
                {...register('adminLastName')}
              />
            </FormField>
          </div>

          <FormField
            label="דואר אלקטרוני"
            htmlFor="create-admin-email"
            required
            error={errors.adminEmail?.message}
          >
            <Input
              id="create-admin-email"
              type="email"
              dir="ltr"
              className="text-start"
              placeholder="admin@school.edu.il"
              hasError={Boolean(errors.adminEmail)}
              {...register('adminEmail')}
            />
          </FormField>
        </section>
      </form>
    </Modal>
  )
}
