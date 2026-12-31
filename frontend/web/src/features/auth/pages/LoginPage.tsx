import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { GraduationCap } from 'lucide-react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { z } from 'zod'
import { useAuth } from '@/app/authContextValue'
import { applyApiFieldErrors, getErrorMessage } from '@/shared/api'
import { AlertBanner, Button, FormField, Input } from '@/shared/ui'

const loginSchema = z.object({
  identifier: z
    .string()
    .trim()
    .min(1, 'יש להזין כתובת אימייל')
    .email('כתובת האימייל אינה תקינה'),
  password: z.string().min(1, 'יש להזין סיסמה'),
})

type LoginFormValues = z.infer<typeof loginSchema>

interface LocationState {
  from?: { pathname?: string }
}

export function LoginPage() {
  const { login } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [serverError, setServerError] = useState<string | null>(null)

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<LoginFormValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: {
      identifier: '',
      password: '',
    },
  })

  const onSubmit = async (values: LoginFormValues) => {
    setServerError(null)
    try {
      const isPlatformAdmin = await login(values)
      const state = location.state as LocationState | null
      const fromPath = state?.from?.pathname
      if (fromPath && fromPath !== '/login') {
        navigate(fromPath, { replace: true })
        return
      }
      navigate(isPlatformAdmin ? '/admin/institutions' : '/portal', {
        replace: true,
      })
    } catch (error) {
      applyApiFieldErrors(error, (field, message) => {
        if (field === 'identifier' || field === 'password') {
          setError(field, { message })
        }
      })
      setServerError(getErrorMessage(error))
    }
  }

  return (
    <div className="flex min-h-dvh items-center justify-center bg-canvas px-6 py-12">
      <div className="flex w-full max-w-90 flex-col items-center">
        <div
          className="mb-6 flex size-20 items-center justify-center rounded-modal bg-nav-active text-ink"
          aria-hidden="true"
        >
          <GraduationCap size={40} strokeWidth={1.75} />
        </div>

        <h1 className="text-center text-[32px] leading-tight font-semibold text-ink">
          בית ספר חכם יותר.
        </h1>
        <p className="mt-2 text-center text-[18px] font-medium text-muted">
          התחבר אל משתמש הסמארטסקול שלך
        </p>

        <form
          onSubmit={handleSubmit(onSubmit)}
          className="mt-8 flex w-full flex-col gap-4"
          noValidate
        >
          {serverError ? (
            <AlertBanner tone="error">{serverError}</AlertBanner>
          ) : null}

          <FormField
            label="אימייל"
            htmlFor="login-email"
            error={errors.identifier?.message}
          >
            <Input
              id="login-email"
              type="email"
              autoComplete="username"
              dir="auto"
              className="text-right placeholder:text-right"
              placeholder="האימייל שלך..."
              hasError={Boolean(errors.identifier)}
              {...register('identifier')}
            />
          </FormField>

          <FormField
            label="סיסמה"
            htmlFor="login-password"
            error={errors.password?.message}
          >
            <Input
              id="login-password"
              type="password"
              autoComplete="current-password"
              placeholder="הסיסמה שלך..."
              hasError={Boolean(errors.password)}
              {...register('password')}
            />
          </FormField>

          <Button
            type="submit"
            loading={isSubmitting}
            className="mt-2 w-full"
          >
            התחבר
          </Button>
        </form>

        <p className="mt-6 text-center text-[15px] text-muted">
          רוצה להוסיף מוסד חדש למערכת?{' '}
          <Link
            to="/register-institution"
            className="font-medium text-ink underline underline-offset-4 transition-colors hover:text-primary"
          >
            שלח בקשה
          </Link>
        </p>
      </div>
    </div>
  )
}
