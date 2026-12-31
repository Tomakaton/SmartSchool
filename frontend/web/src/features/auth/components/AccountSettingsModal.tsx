import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { LogOut } from 'lucide-react'
import { z } from 'zod'
import { useAuth } from '@/app/authContextValue'
import { changePasswordRequest } from '@/features/auth/api'
import { applyApiFieldErrors, getErrorMessage } from '@/shared/api'
import { AlertBanner, Button, FormField, Input, Modal } from '@/shared/ui'
import { formatFullName } from '@/shared/utils/formatters'

const changePasswordSchema = z
  .object({
    currentPassword: z.string().min(1, 'יש להזין את הסיסמה הנוכחית'),
    newPassword: z
      .string()
      .min(12, 'הסיסמה החדשה חייבת להכיל לפחות 12 תווים'),
    confirmPassword: z.string().min(1, 'יש לאשר את הסיסמה החדשה'),
  })
  .refine((data) => data.newPassword === data.confirmPassword, {
    message: 'הסיסמאות אינן תואמות',
    path: ['confirmPassword'],
  })

type ChangePasswordValues = z.infer<typeof changePasswordSchema>

export interface AccountSettingsModalProps {
  open: boolean
  onOpenChange: (open: boolean) => void
}

export function AccountSettingsModal({
  open,
  onOpenChange,
}: AccountSettingsModalProps) {
  const { user, primaryRoleLabel, logout } = useAuth()
  const [serverError, setServerError] = useState<string | null>(null)
  const [successMessage, setSuccessMessage] = useState<string | null>(null)
  const [loggingOut, setLoggingOut] = useState(false)

  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<ChangePasswordValues>({
    resolver: zodResolver(changePasswordSchema),
    defaultValues: {
      currentPassword: '',
      newPassword: '',
      confirmPassword: '',
    },
  })

  const handleClose = (nextOpen: boolean) => {
    if (!nextOpen) {
      reset()
      setServerError(null)
      setSuccessMessage(null)
    }
    onOpenChange(nextOpen)
  }

  const onSubmit = async (values: ChangePasswordValues) => {
    setServerError(null)
    setSuccessMessage(null)
    try {
      await changePasswordRequest({
        currentPassword: values.currentPassword,
        newPassword: values.newPassword,
      })
      reset()
      setSuccessMessage(
        'הסיסמה עודכנה בהצלחה. כל החיבורים הקיימים נותקו מטעמי אבטחה — מומלץ להתחבר מחדש.',
      )
    } catch (error) {
      applyApiFieldErrors(error, (field, message) => {
        if (field === 'currentPassword' || field === 'newPassword') {
          setError(field, { message })
        }
      })
      setServerError(getErrorMessage(error))
    }
  }

  const handleLogout = async () => {
    setLoggingOut(true)
    try {
      await logout()
      handleClose(false)
    } finally {
      setLoggingOut(false)
    }
  }

  const displayName = formatFullName(
    user?.firstName,
    user?.lastName,
    user?.email ?? 'משתמש',
  )

  return (
    <Modal
      open={open}
      onOpenChange={handleClose}
      title="הגדרות חשבון"
      description="פרטי המשתמש המחובר ושינוי סיסמה"
      size="md"
      footer={
        <div className="flex w-full items-center justify-between gap-3">
          <Button
            variant="danger"
            loading={loggingOut}
            onClick={() => void handleLogout()}
          >
            <LogOut size={16} strokeWidth={1.75} aria-hidden="true" />
            התנתקות
          </Button>
          <Button variant="secondary" onClick={() => handleClose(false)}>
            סגירה
          </Button>
        </div>
      }
    >
      <div className="flex flex-col gap-6">
        <div className="rounded-card border border-border-shell bg-sidebar p-4">
          <p className="text-[16px] font-semibold text-ink">{displayName}</p>
          <p className="mt-0.5 text-[14px] text-muted" dir="ltr">
            {user?.email}
          </p>
          <p className="mt-1 text-[13px] text-muted">{primaryRoleLabel}</p>
        </div>

        <form
          onSubmit={handleSubmit(onSubmit)}
          className="flex flex-col gap-4"
          noValidate
        >
          <h3 className="text-[16px] font-semibold text-ink">שינוי סיסמה</h3>

          {serverError ? (
            <AlertBanner tone="error">{serverError}</AlertBanner>
          ) : null}

          {successMessage ? (
            <AlertBanner tone="success">{successMessage}</AlertBanner>
          ) : null}

          <FormField
            label="סיסמה נוכחית"
            htmlFor="account-current-password"
            required
            error={errors.currentPassword?.message}
          >
            <Input
              id="account-current-password"
              type="password"
              autoComplete="current-password"
              hasError={Boolean(errors.currentPassword)}
              {...register('currentPassword')}
            />
          </FormField>

          <FormField
            label="סיסמה חדשה"
            htmlFor="account-new-password"
            required
            hint="לפחות 12 תווים"
            error={errors.newPassword?.message}
          >
            <Input
              id="account-new-password"
              type="password"
              autoComplete="new-password"
              hasError={Boolean(errors.newPassword)}
              {...register('newPassword')}
            />
          </FormField>

          <FormField
            label="אימות סיסמה חדשה"
            htmlFor="account-confirm-password"
            required
            error={errors.confirmPassword?.message}
          >
            <Input
              id="account-confirm-password"
              type="password"
              autoComplete="new-password"
              hasError={Boolean(errors.confirmPassword)}
              {...register('confirmPassword')}
            />
          </FormField>

          <div className="flex justify-end pt-1">
            <Button type="submit" loading={isSubmitting}>
              עדכון סיסמה
            </Button>
          </div>
        </form>
      </div>
    </Modal>
  )
}
