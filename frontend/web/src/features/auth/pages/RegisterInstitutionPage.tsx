import { useState } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { Link, useNavigate } from 'react-router-dom'
import { z } from 'zod'
import { submitInstitutionRegistration } from '@/features/auth/api'
import {
  applyApiFieldErrors,
  getErrorMessage,
  type Gender,
} from '@/shared/api'
import { AlertBanner, Button, FormField, Input, Select } from '@/shared/ui'
import {
  GENDER_OPTIONS,
  INSTITUTION_TYPE_OPTIONS,
  TIME_ZONE_OPTIONS,
} from '@/shared/utils/enums'

const registerInstitutionSchema = z.object({
  institutionName: z
    .string()
    .trim()
    .min(1, 'יש להזין שם מוסד')
    .max(200, 'שם המוסד יכול להכיל עד 200 תווים'),
  institutionType: z
    .string()
    .trim()
    .min(1, 'יש לבחור סוג מוסד')
    .max(50, 'סוג המוסד יכול להכיל עד 50 תווים'),
  city: z.string().trim().max(200, 'שם העיר יכול להכיל עד 200 תווים'),
  street: z.string().trim().max(250, 'שם הרחוב יכול להכיל עד 250 תווים'),
  timeZoneId: z
    .string()
    .trim()
    .min(1, 'יש לבחור אזור זמן')
    .max(100, 'אזור הזמן יכול להכיל עד 100 תווים'),
  contactFirstName: z
    .string()
    .trim()
    .min(1, 'יש להזין שם פרטי')
    .max(100, 'שם פרטי יכול להכיל עד 100 תווים'),
  contactLastName: z
    .string()
    .trim()
    .min(1, 'יש להזין שם משפחה')
    .max(100, 'שם משפחה יכול להכיל עד 100 תווים'),
  contactEmail: z
    .string()
    .trim()
    .min(1, 'יש להזין כתובת אימייל')
    .email('כתובת האימייל אינה תקינה')
    .max(256, 'כתובת האימייל ארוכה מדי'),
  governmentId: z
    .string()
    .trim()
    .max(50, 'מספר תעודת זהות יכול להכיל עד 50 תווים'),
  dateOfBirth: z.string().trim(),
  gender: z.string().trim(),
  phoneNumber: z
    .string()
    .trim()
    .max(32, 'מספר הטלפון יכול להכיל עד 32 תווים'),
})

type RegisterInstitutionValues = z.infer<typeof registerInstitutionSchema>

const FORM_FIELD_NAMES = new Set<keyof RegisterInstitutionValues>([
  'institutionName',
  'institutionType',
  'city',
  'street',
  'timeZoneId',
  'contactFirstName',
  'contactLastName',
  'contactEmail',
  'governmentId',
  'dateOfBirth',
  'gender',
  'phoneNumber',
])

export function RegisterInstitutionPage() {
  const navigate = useNavigate()
  const [serverError, setServerError] = useState<string | null>(null)

  const {
    register,
    control,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<RegisterInstitutionValues>({
    resolver: zodResolver(registerInstitutionSchema),
    defaultValues: {
      institutionName: '',
      institutionType: 'בית ספר יסודי',
      city: '',
      street: '',
      timeZoneId: 'Asia/Jerusalem',
      contactFirstName: '',
      contactLastName: '',
      contactEmail: '',
      governmentId: '',
      dateOfBirth: '',
      gender: '',
      phoneNumber: '',
    },
  })

  const onSubmit = async (values: RegisterInstitutionValues) => {
    setServerError(null)
    const combinedAddress =
      [values.street, values.city].filter(Boolean).join(', ') || null

    try {
      const created = await submitInstitutionRegistration({
        institutionName: values.institutionName,
        institutionType: values.institutionType,
        address: combinedAddress,
        timeZoneId: values.timeZoneId,
        contactEmail: values.contactEmail,
        contactFirstName: values.contactFirstName,
        contactLastName: values.contactLastName,
        governmentId: values.governmentId || null,
        dateOfBirth: values.dateOfBirth || null,
        gender: (values.gender || null) as Gender | null,
        phoneNumber: values.phoneNumber || null,
      })

      navigate('/register-institution/confirmation', {
        replace: true,
        state: {
          institutionName: created.institutionName,
          contactEmail: created.contactEmail,
        },
      })
    } catch (error) {
      applyApiFieldErrors(error, (field, message) => {
        if (FORM_FIELD_NAMES.has(field as keyof RegisterInstitutionValues)) {
          setError(field as keyof RegisterInstitutionValues, { message })
        }
      })
      setServerError(getErrorMessage(error))
    }
  }

  return (
    <div className="flex min-h-dvh items-center justify-center bg-canvas px-6 py-12">
      <div className="w-full max-w-153">
        <h1 className="text-[32px] leading-tight font-semibold text-ink">
          הוסף מוסד חדש+
        </h1>
        <p className="mt-1.5 text-[18px] font-medium text-muted">
          לניהול פשוט ואפקטיבי
        </p>

        <form
          onSubmit={handleSubmit(onSubmit)}
          className="mt-8 flex flex-col gap-7"
          noValidate
        >
          {serverError ? (
            <AlertBanner tone="error">{serverError}</AlertBanner>
          ) : null}

          <section className="flex flex-col gap-4">
            <h2 className="text-[20px] font-semibold text-ink">פרטי המוסד</h2>

            <div className="grid grid-cols-1 gap-4 sm:grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)]">
              <FormField
                label="שם מוסד"
                htmlFor="reg-inst-name"
                required
                error={errors.institutionName?.message}
              >
                <Input
                  id="reg-inst-name"
                  placeholder="שם המוסד שלך..."
                  hasError={Boolean(errors.institutionName)}
                  {...register('institutionName')}
                />
              </FormField>

              <FormField
                label="סוג מוסד"
                htmlFor="reg-inst-type"
                required
                error={errors.institutionType?.message}
              >
                <Controller
                  name="institutionType"
                  control={control}
                  render={({ field }) => (
                    <Select
                      id="reg-inst-type"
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
                label="עיר"
                htmlFor="reg-inst-city"
                error={errors.city?.message}
              >
                <Input
                  id="reg-inst-city"
                  placeholder="שם העיר בו נמצא המוסד..."
                  hasError={Boolean(errors.city)}
                  {...register('city')}
                />
              </FormField>

              <FormField
                label="רחוב"
                htmlFor="reg-inst-street"
                error={errors.street?.message}
              >
                <Input
                  id="reg-inst-street"
                  placeholder="שם הרחוב בו נמצא המוסד..."
                  hasError={Boolean(errors.street)}
                  {...register('street')}
                />
              </FormField>
            </div>

            <FormField
              label="אזור זמן"
              htmlFor="reg-inst-tz"
              required
              error={errors.timeZoneId?.message}
            >
              <Controller
                name="timeZoneId"
                control={control}
                render={({ field }) => (
                  <Select
                    id="reg-inst-tz"
                    value={field.value}
                    onValueChange={field.onChange}
                    options={TIME_ZONE_OPTIONS}
                    hasError={Boolean(errors.timeZoneId)}
                  />
                )}
              />
            </FormField>
          </section>

          <section className="flex flex-col gap-4 border-t border-border-divider pt-6">
            <h2 className="text-[20px] font-semibold text-ink">
              פרטי המנהל/ת
            </h2>

            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <FormField
                label="שם פרטי"
                htmlFor="reg-contact-first"
                required
                error={errors.contactFirstName?.message}
              >
                <Input
                  id="reg-contact-first"
                  placeholder="שם פרטי"
                  hasError={Boolean(errors.contactFirstName)}
                  {...register('contactFirstName')}
                />
              </FormField>

              <FormField
                label="שם משפחה"
                htmlFor="reg-contact-last"
                required
                error={errors.contactLastName?.message}
              >
                <Input
                  id="reg-contact-last"
                  placeholder="שם משפחה"
                  hasError={Boolean(errors.contactLastName)}
                  {...register('contactLastName')}
                />
              </FormField>
            </div>

            <FormField
              label="אימייל"
              htmlFor="reg-contact-email"
              required
              hint="לאחר אישור הבקשה יישלח קישור הפעלה והגדרת סיסמה לכתובת זו."
              error={errors.contactEmail?.message}
            >
              <Input
                id="reg-contact-email"
                type="email"
                dir="ltr"
                className="text-start"
                placeholder="admin@school.edu.il"
                hasError={Boolean(errors.contactEmail)}
                {...register('contactEmail')}
              />
            </FormField>

            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <FormField
                label="מספר תעודת זהות"
                htmlFor="reg-gov-id"
                error={errors.governmentId?.message}
              >
                <Input
                  id="reg-gov-id"
                  placeholder="מספר הזהות שלך..."
                  hasError={Boolean(errors.governmentId)}
                  {...register('governmentId')}
                />
              </FormField>

              <FormField
                label="תאריך לידה"
                htmlFor="reg-dob"
                error={errors.dateOfBirth?.message}
              >
                <Input
                  id="reg-dob"
                  type="date"
                  hasError={Boolean(errors.dateOfBirth)}
                  {...register('dateOfBirth')}
                />
              </FormField>
            </div>

            <div className="grid grid-cols-1 gap-4 sm:grid-cols-[minmax(0,1fr)_minmax(0,1.5fr)]">
              <FormField
                label="מגדר"
                htmlFor="reg-gender"
                error={errors.gender?.message}
              >
                <Controller
                  name="gender"
                  control={control}
                  render={({ field }) => (
                    <Select
                      id="reg-gender"
                      value={field.value || undefined}
                      onValueChange={field.onChange}
                      options={GENDER_OPTIONS}
                      placeholder="בחירה..."
                      hasError={Boolean(errors.gender)}
                    />
                  )}
                />
              </FormField>

              <FormField
                label="מספר טלפון"
                htmlFor="reg-phone"
                error={errors.phoneNumber?.message}
              >
                <Input
                  id="reg-phone"
                  type="tel"
                  dir="ltr"
                  className="text-start"
                  placeholder="+972 50-000-0000"
                  hasError={Boolean(errors.phoneNumber)}
                  {...register('phoneNumber')}
                />
              </FormField>
            </div>
          </section>

          <div className="flex flex-col gap-3 pt-1">
            <Button type="submit" loading={isSubmitting} className="w-full">
              שלח בקשה
            </Button>

            <p className="text-center text-[14px] text-muted">
              כבר יש לך חשבון פעיל?{' '}
              <Link
                to="/login"
                className="font-medium text-ink underline underline-offset-4 transition-colors hover:text-primary"
              >
                חזרה להתחברות
              </Link>
            </p>
          </div>
        </form>
      </div>
    </div>
  )
}
