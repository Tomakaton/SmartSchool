import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import * as Dialog from '@radix-ui/react-dialog'
import { useQuery } from '@tanstack/react-query'
import {
  ArrowRight,
  KeyRound,
  LogOut,
  User,
  UserCheck,
  X,
} from 'lucide-react'
import { z } from 'zod'
import { useAuth } from '@/app/authContextValue'
import { changePasswordRequest, getUserInfo } from '@/features/auth/api'
import { useStudentParentsInfo } from '@/features/student/queries'
import { useStudentScope } from '@/features/student/useStudentScope'
import { applyApiFieldErrors, getErrorMessage } from '@/shared/api'
import {
  AlertBanner,
  Button,
  FormField,
  Input,
  Skeleton,
  StatusBadge,
} from '@/shared/ui'
import { cn } from '@/shared/utils/cn'
import { GENDER_LABELS, getRoleLabel } from '@/shared/utils/enums'
import { formatDate, formatFullName } from '@/shared/utils/formatters'

type SettingsTab = 'personal' | 'account'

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

function DetailRow({
  label,
  value,
  dir,
}: {
  label: string
  value: string
  dir?: 'ltr' | 'rtl'
}) {
  return (
    <div>
      <p className="text-[14px] font-semibold text-ink">{label}</p>
      <p className="mt-0.5 text-[15px] text-muted" dir={dir}>
        {value}
      </p>
    </div>
  )
}

export function AccountSettingsModal({
  open,
  onOpenChange,
}: AccountSettingsModalProps) {
  const { user, memberships, primaryRoleLabel, logout } = useAuth()
  const { scope: studentScope } = useStudentScope()
  const [activeTab, setActiveTab] = useState<SettingsTab>('personal')
  const [showChangePassword, setShowChangePassword] = useState(false)
  const [serverError, setServerError] = useState<string | null>(null)
  const [successMessage, setSuccessMessage] = useState<string | null>(null)
  const [loggingOut, setLoggingOut] = useState(false)

  const userInfoQuery = useQuery({
    queryKey: ['users', user?.id, 'info'],
    queryFn: () => getUserInfo(user!.id),
    enabled: open && Boolean(user?.id),
    retry: false,
  })

  const parentsInfoQuery = useStudentParentsInfo(
    studentScope,
    open && activeTab === 'personal',
  )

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
      setShowChangePassword(false)
    }
    onOpenChange(nextOpen)
  }

  const onSubmitPassword = async (values: ChangePasswordValues) => {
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

  const info = userInfoQuery.data
  const displayName = formatFullName(
    info?.firstName ?? user?.firstName,
    info?.lastName ?? user?.lastName,
    user?.email ?? 'משתמש',
  )

  return (
    <Dialog.Root open={open} onOpenChange={handleClose}>
      <Dialog.Portal>
        <Dialog.Overlay className="fixed inset-0 z-50 bg-black/30 backdrop-blur-[1px]" />
        <Dialog.Content
          dir="rtl"
          aria-describedby={undefined}
          className="fixed top-1/2 left-1/2 z-50 flex h-[min(760px,calc(100dvh-32px))] w-[calc(100vw-32px)] max-w-250 -translate-x-1/2 -translate-y-1/2 flex-col overflow-hidden rounded-modal border border-border-card bg-canvas shadow-modal focus:outline-none md:flex-row"
        >
          {/* Start (Right) Settings Sidebar */}
          <aside className="flex shrink-0 flex-col justify-between border-b border-border-shell bg-sidebar p-5 md:w-72 md:border-e md:border-b-0">
            <div>
              <Dialog.Title className="text-[22px] font-semibold text-ink">
                הגדרות
              </Dialog.Title>

              <nav
                aria-label="תפריט הגדרות"
                className="mt-5 flex flex-row gap-1.5 md:flex-col"
              >
                <button
                  type="button"
                  onClick={() => {
                    setActiveTab('personal')
                    setShowChangePassword(false)
                  }}
                  className={cn(
                    'flex h-9 items-center gap-2.5 rounded-control px-3 text-[15px] text-ink transition-colors',
                    activeTab === 'personal'
                      ? 'bg-nav-active font-semibold'
                      : 'bg-transparent font-normal hover:bg-nav-active/60',
                  )}
                >
                  <User size={18} strokeWidth={1.75} aria-hidden="true" />
                  <span>פרטים אישיים</span>
                </button>

                <button
                  type="button"
                  onClick={() => {
                    setActiveTab('account')
                    setShowChangePassword(false)
                  }}
                  className={cn(
                    'flex h-9 items-center gap-2.5 rounded-control px-3 text-[15px] text-ink transition-colors',
                    activeTab === 'account'
                      ? 'bg-nav-active font-semibold'
                      : 'bg-transparent font-normal hover:bg-nav-active/60',
                  )}
                >
                  <UserCheck size={18} strokeWidth={1.75} aria-hidden="true" />
                  <span>פרטי משתמש</span>
                </button>
              </nav>
            </div>

            <div className="mt-4 pt-4 md:mt-0 md:border-t md:border-border-shell">
              <Button
                variant="danger"
                size="sm"
                loading={loggingOut}
                onClick={() => void handleLogout()}
                className="w-full justify-center"
              >
                <LogOut size={16} strokeWidth={1.75} aria-hidden="true" />
                להתנתקות
              </Button>
            </div>
          </aside>

          {/* Main Settings Content Pane */}
          <div className="relative flex-1 overflow-y-auto p-6 sm:p-8">
            <Dialog.Close asChild>
              <button
                type="button"
                aria-label="סגירת הגדרות"
                className="absolute end-5 top-5 inline-flex size-9 items-center justify-center rounded-control text-muted transition-colors hover:bg-nav-active hover:text-ink"
              >
                <X size={20} strokeWidth={1.75} aria-hidden="true" />
              </button>
            </Dialog.Close>

            {activeTab === 'personal' ? (
              <div className="flex flex-col gap-6 pe-10">
                <div>
                  <h2 className="text-[28px] leading-tight font-semibold text-ink">
                    פרטים אישיים
                  </h2>
                  <p className="mt-1 text-[14px] text-muted">
                    פרטי הזיהוי והקשר השמורים במערכת עבור {displayName}
                  </p>
                </div>

                {userInfoQuery.isPending ? (
                  <div className="grid grid-cols-1 gap-5 sm:grid-cols-2">
                    {Array.from({ length: 6 }, (_, index) => (
                      <Skeleton key={index} className="h-12 w-full" />
                    ))}
                  </div>
                ) : (
                  <div className="grid grid-cols-1 gap-x-8 gap-y-5 sm:grid-cols-2">
                    <DetailRow
                      label="שם משפחה"
                      value={info?.lastName ?? user?.lastName ?? '—'}
                    />
                    <DetailRow
                      label="שם פרטי"
                      value={info?.firstName ?? user?.firstName ?? '—'}
                    />
                    <DetailRow
                      label="תעודת זהות"
                      value={info?.governmentId ?? '—'}
                      dir="ltr"
                    />
                    <DetailRow
                      label="תאריך לידה"
                      value={formatDate(info?.dateOfBirth)}
                    />
                    <DetailRow
                      label="מגדר"
                      value={
                        info?.gender ? GENDER_LABELS[info.gender] : '—'
                      }
                    />
                    <DetailRow
                      label="טלפון"
                      value={info?.phoneNumber ?? '—'}
                      dir="ltr"
                    />
                  </div>
                )}

                {studentScope ? (
                  <div className="flex flex-col gap-4 border-t border-border-divider pt-6">
                    <div>
                      <h3 className="text-[18px] font-semibold text-ink">
                        פרטי הורים
                      </h3>
                      <p className="mt-0.5 text-[13px] text-muted">
                        הורים או אפוטרופוסים המקושרים לחשבון התלמיד
                      </p>
                    </div>

                    {parentsInfoQuery.isPending ? (
                      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                        <Skeleton className="h-28 w-full rounded-card" />
                        <Skeleton className="h-28 w-full rounded-card" />
                      </div>
                    ) : (parentsInfoQuery.data?.length ?? 0) === 0 ? (
                      <p className="text-[14px] text-muted">
                        לא נמצאו פרטי הורים מקושרים.
                      </p>
                    ) : (
                      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                        {parentsInfoQuery.data?.map((parent, index) => (
                          <div
                            key={parent.id}
                            className="flex flex-col gap-3 rounded-card border border-border-shell bg-sidebar/50 p-4"
                          >
                            <p className="text-[13px] font-semibold text-muted">
                              הורה {index + 1}
                            </p>
                            <div className="grid grid-cols-2 gap-x-4 gap-y-3">
                              <DetailRow
                                label="שם פרטי"
                                value={parent.firstName}
                              />
                              <DetailRow
                                label="שם משפחה"
                                value={parent.lastName}
                              />
                              <DetailRow
                                label="תעודת זהות"
                                value={parent.governmentId ?? '—'}
                                dir="ltr"
                              />
                              <DetailRow
                                label="טלפון"
                                value={parent.phoneNumber ?? '—'}
                                dir="ltr"
                              />
                            </div>
                          </div>
                        ))}
                      </div>
                    )}
                  </div>
                ) : null}
              </div>
            ) : !showChangePassword ? (
              <div className="flex flex-col gap-6 pe-10">
                <div>
                  <h2 className="text-[28px] leading-tight font-semibold text-ink">
                    פרטי משתמש
                  </h2>
                  <p className="mt-1 text-[14px] text-muted">
                    פרטי גישה, שיוכי מוסדות ואבטחת חשבון
                  </p>
                </div>

                <div className="grid grid-cols-1 gap-5 rounded-card border border-border-shell bg-sidebar/50 p-5 sm:grid-cols-2">
                  <DetailRow label="שם מלא" value={displayName} />
                  <DetailRow
                    label="דואר אלקטרוני"
                    value={user?.email ?? '—'}
                    dir="ltr"
                  />
                  <DetailRow label="תפקיד ראשי" value={primaryRoleLabel} />
                </div>

                {memberships.length > 0 ? (
                  <div className="flex flex-col gap-2.5">
                    <h3 className="text-[15px] font-semibold text-ink">
                      מוסדות משויכים ({memberships.length})
                    </h3>
                    {memberships.map((membership) => (
                      <div
                        key={`${membership.institutionId}-${membership.role}`}
                        className="flex items-center justify-between gap-3 rounded-card border border-border-shell bg-canvas px-4 py-3"
                      >
                        <span className="text-[14px] font-medium text-ink">
                          {membership.institutionName}
                        </span>
                        <StatusBadge
                          tone="info"
                          label={getRoleLabel(membership.role)}
                        />
                      </div>
                    ))}
                  </div>
                ) : null}

                <div className="flex flex-wrap items-center justify-between gap-4 border-t border-border-divider pt-5">
                  <div>
                    <h3 className="text-[16px] font-semibold text-ink">
                      סיסמה ואבטחה
                    </h3>
                    <p className="mt-0.5 text-[13px] text-muted">
                      עדכון הסיסמה מנתק חיבורים פעילים במכשירים אחרים.
                    </p>
                  </div>
                  <Button
                    variant="secondary"
                    onClick={() => {
                      setServerError(null)
                      setSuccessMessage(null)
                      setShowChangePassword(true)
                    }}
                  >
                    <KeyRound size={16} strokeWidth={1.75} aria-hidden="true" />
                    שינוי סיסמה
                  </Button>
                </div>
              </div>
            ) : (
              <div className="flex flex-col gap-6 pe-10">
                <div>
                  <button
                    type="button"
                    onClick={() => {
                      reset()
                      setServerError(null)
                      setSuccessMessage(null)
                      setShowChangePassword(false)
                    }}
                    className="mb-3 inline-flex items-center gap-1.5 text-[13px] font-medium text-muted transition-colors hover:text-ink"
                  >
                    <ArrowRight size={15} strokeWidth={1.75} aria-hidden="true" />
                    חזרה לפרטי משתמש
                  </button>
                  <h2 className="text-[28px] leading-tight font-semibold text-ink">
                    שינוי סיסמה
                  </h2>
                  <p className="mt-1 text-[14px] text-muted">
                    יש להזין סיסמה נוכחית וסיסמה חדשה באורך של לפחות 12 תווים
                  </p>
                </div>

                <form
                  onSubmit={handleSubmit(onSubmitPassword)}
                  className="flex max-w-110 flex-col gap-4"
                  noValidate
                >
                  {serverError ? (
                    <AlertBanner tone="error">{serverError}</AlertBanner>
                  ) : null}

                  {successMessage ? (
                    <AlertBanner tone="success">{successMessage}</AlertBanner>
                  ) : null}

                  <FormField
                    label="סיסמה נוכחית"
                    htmlFor="settings-current-password"
                    required
                    error={errors.currentPassword?.message}
                  >
                    <Input
                      id="settings-current-password"
                      type="password"
                      autoComplete="current-password"
                      hasError={Boolean(errors.currentPassword)}
                      {...register('currentPassword')}
                    />
                  </FormField>

                  <FormField
                    label="סיסמה חדשה"
                    htmlFor="settings-new-password"
                    required
                    hint="לפחות 12 תווים"
                    error={errors.newPassword?.message}
                  >
                    <Input
                      id="settings-new-password"
                      type="password"
                      autoComplete="new-password"
                      hasError={Boolean(errors.newPassword)}
                      {...register('newPassword')}
                    />
                  </FormField>

                  <FormField
                    label="אימות סיסמה חדשה"
                    htmlFor="settings-confirm-password"
                    required
                    error={errors.confirmPassword?.message}
                  >
                    <Input
                      id="settings-confirm-password"
                      type="password"
                      autoComplete="new-password"
                      hasError={Boolean(errors.confirmPassword)}
                      {...register('confirmPassword')}
                    />
                  </FormField>

                  <div className="flex items-center gap-2.5 pt-2">
                    <Button type="submit" loading={isSubmitting}>
                      שמירת סיסמה חדשה
                    </Button>
                    <Button
                      variant="secondary"
                      onClick={() => {
                        reset()
                        setShowChangePassword(false)
                      }}
                    >
                      ביטול
                    </Button>
                  </div>
                </form>
              </div>
            )}
          </div>
        </Dialog.Content>
      </Dialog.Portal>
    </Dialog.Root>
  )
}
