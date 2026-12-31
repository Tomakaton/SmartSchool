import { CheckCircle2 } from 'lucide-react'
import { Link, useLocation } from 'react-router-dom'
import { Button } from '@/shared/ui'

interface ConfirmationState {
  institutionName?: string
  contactEmail?: string
}

export function RegisterInstitutionConfirmationPage() {
  const location = useLocation()
  const state = location.state as ConfirmationState | null

  return (
    <div className="flex min-h-dvh items-center justify-center bg-canvas px-6 py-12">
      <div className="flex max-w-170 flex-col items-center text-center">
        <div
          className="mb-8 flex size-28 items-center justify-center rounded-full bg-status-active-bg text-status-active-dot"
          aria-hidden="true"
        >
          <CheckCircle2 size={60} strokeWidth={1.75} />
        </div>

        <h1 className="text-[44px] leading-tight font-bold text-ink sm:text-[56px]">
          בקשתך התקבלה.
        </h1>

        <p className="mt-4 text-[20px] font-medium text-muted">
          כאשר בקשתך תאושר תקבל הודעת אישור באימייל
        </p>

        {state?.institutionName || state?.contactEmail ? (
          <div className="mt-6 rounded-card border border-border-shell bg-sidebar px-5 py-3.5 text-[14px] text-muted">
            {state.institutionName ? (
              <p className="font-medium text-ink">{state.institutionName}</p>
            ) : null}
            {state.contactEmail ? (
              <p className="mt-0.5" dir="ltr">
                {state.contactEmail}
              </p>
            ) : null}
          </div>
        ) : null}

        <div className="mt-8">
          <Link to="/login">
            <Button variant="secondary">חזרה למסך ההתחברות</Button>
          </Link>
        </div>
      </div>
    </div>
  )
}
