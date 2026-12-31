import { type FormEvent, useState } from 'react'
import { Users } from 'lucide-react'
import { useNavigate } from 'react-router-dom'
import { useAdminUsers } from '@/features/admin/queries'
import { getErrorMessage } from '@/shared/api'
import { PageHeader } from '@/shared/layout'
import {
  AlertBanner,
  Button,
  ClickableCardList,
  ClickableCardRow,
  EmptyState,
  PaginationBar,
  SearchInput,
  Skeleton,
  StatusBadge,
} from '@/shared/ui'
import {
  formatDate,
  formatFullName,
  getInitials,
} from '@/shared/utils/formatters'

const PAGE_SIZE = 10

export function AdminUsersPage() {
  const navigate = useNavigate()
  const [searchInput, setSearchInput] = useState('')
  const [submittedQuery, setSubmittedQuery] = useState('')
  const [page, setPage] = useState(1)

  const usersQuery = useAdminUsers({
    query: submittedQuery || undefined,
    page,
    limit: PAGE_SIZE,
  })

  const items = usersQuery.data?.items ?? []
  const total = usersQuery.data?.total ?? 0
  const totalPages = Math.max(1, Math.ceil(total / PAGE_SIZE))
  const rangeStart = total === 0 ? 0 : (page - 1) * PAGE_SIZE + 1
  const rangeEnd = Math.min(page * PAGE_SIZE, total)

  const handleSearchSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setSubmittedQuery(searchInput.trim())
    setPage(1)
  }

  const handleSearchChange = (nextValue: string) => {
    setSearchInput(nextValue)
    if (nextValue === '' && submittedQuery !== '') {
      setSubmittedQuery('')
      setPage(1)
    }
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="משתמשי המערכת"
        subtitle="חיפוש וניהול משתמשים, שיוכי מוסדות והרשאות מערכת גלובליות"
      />

      <form
        onSubmit={handleSearchSubmit}
        className="flex items-center gap-2.5"
        role="search"
      >
        <SearchInput
          value={searchInput}
          onChange={handleSearchChange}
          placeholder="חיפוש לפי אימייל, שם פרטי, שם משפחה או תעודת זהות..."
          aria-label="חיפוש משתמשים"
          className="flex-1"
        />
        <Button type="submit" variant="secondary">
          חיפוש
        </Button>
      </form>

      {usersQuery.isError ? (
        <AlertBanner
          tone="error"
          title="שגיאה בטעינת המשתמשים"
          action={
            <Button
              variant="secondary"
              size="sm"
              onClick={() => void usersQuery.refetch()}
            >
              נסה שוב
            </Button>
          }
        >
          {getErrorMessage(usersQuery.error)}
        </AlertBanner>
      ) : usersQuery.isPending ? (
        <div className="flex flex-col gap-2.5">
          {Array.from({ length: 5 }, (_, index) => (
            <Skeleton key={index} className="h-16 w-full rounded-card" />
          ))}
        </div>
      ) : items.length === 0 ? (
        <EmptyState
          icon={Users}
          title="לא נמצאו משתמשים"
          description={
            submittedQuery
              ? `לא נמצאו משתמשים התואמים לחיפוש "${submittedQuery}".`
              : 'אין עדיין משתמשים רשומים במערכת.'
          }
          action={
            submittedQuery ? (
              <Button
                variant="secondary"
                onClick={() => {
                  setSearchInput('')
                  setSubmittedQuery('')
                  setPage(1)
                }}
              >
                ניקוי חיפוש
              </Button>
            ) : undefined
          }
        />
      ) : (
        <ClickableCardList
          hint="לחיצה על משתמש פותחת פרטי שיוכים למוסדות וניהול הרשאת מנהל מערכת"
          gridClassName="grid-cols-[minmax(0,1.5fr)_minmax(0,1.5fr)_minmax(0,1fr)_minmax(0,0.8fr)]"
          columns={[
            { id: 'user', label: 'משתמש' },
            { id: 'email', label: 'דואר אלקטרוני' },
            { id: 'status', label: 'סטטוס חשבון' },
            { id: 'createdAt', label: 'הצטרפות' },
          ]}
        >
          {items.map((user) => {
            const fullName = formatFullName(
              user.firstName,
              user.lastName,
              user.email,
            )
            const initials = getInitials(
              user.firstName,
              user.lastName,
              user.email,
            )

            return (
              <ClickableCardRow
                key={user.userId}
                className="min-h-16"
                trailing="chevron"
                ariaLabel={`פתיחת פרטי המשתמש ${fullName}`}
                onClick={() =>
                  navigate(`/admin/users/${user.userId}`, {
                    state: { user },
                  })
                }
              >
                <div className="grid grid-cols-[minmax(0,1.5fr)_minmax(0,1.5fr)_minmax(0,1fr)_minmax(0,0.8fr)] items-center gap-4">
                  <div className="flex min-w-0 items-center gap-3">
                    <span
                      className="flex size-8.5 shrink-0 items-center justify-center rounded-full bg-nav-active text-[12px] font-semibold text-ink"
                      aria-hidden="true"
                    >
                      {initials}
                    </span>
                    <span className="truncate text-[15px] font-medium text-ink">
                      {fullName}
                    </span>
                  </div>

                  <span
                    className="truncate text-[14px] text-muted"
                    dir="ltr"
                  >
                    {user.email}
                  </span>

                  <div>
                    <StatusBadge
                      tone={user.isActivated ? 'active' : 'pending'}
                      label={user.isActivated ? 'פעיל' : 'ממתין להפעלה'}
                      withDot
                    />
                  </div>

                  <span className="text-[14px] text-muted">
                    {formatDate(user.createdAt)}
                  </span>
                </div>
              </ClickableCardRow>
            )
          })}
        </ClickableCardList>
      )}

      <PaginationBar
        page={page}
        totalPages={totalPages}
        onPageChange={setPage}
        summary={`מציג ${rangeStart}–${rangeEnd} מתוך ${total} משתמשים`}
      />
    </div>
  )
}
