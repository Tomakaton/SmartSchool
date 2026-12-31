import { ApiError, type ProblemDetails } from './types'

const STATUS_FALLBACK_MESSAGES: Record<number, string> = {
  400: 'הנתונים שנשלחו אינם תקינים. יש לבדוק את השדות ולנסות שוב.',
  401: 'פג תוקף ההתחברות או שפרטי הגישה שגויים. יש להתחבר מחדש.',
  403: 'אין לך הרשאה לבצע פעולה זו.',
  404: 'הפריט המבוקש לא נמצא.',
  409: 'הפעולה אינה ניתנת לביצוע עקב התנגשות עם המצב הנוכחי.',
  422: 'לא ניתן לעבד את הבקשה. יש לבדוק את הנתונים שהוזנו.',
}

const KNOWN_DETAIL_TRANSLATIONS: ReadonlyArray<{
  match: string
  hebrew: string
}> = [
  {
    match: 'invalid credentials',
    hebrew: 'כתובת הדוא"ל או הסיסמה שגויים.',
  },
  {
    match: 'not activated',
    hebrew: 'החשבון עדיין לא הופעל. יש להשלים הפעלה דרך הקישור שנשלח בדוא"ל.',
  },
  {
    match: 'revoke your own platform admin role',
    hebrew: 'לא ניתן להסיר את הרשאת מנהל המערכת של עצמך.',
  },
  {
    match: 'last active platform administrator',
    hebrew: 'לא ניתן להסיר את הרשאת מנהל המערכת הפעיל האחרון.',
  },
  {
    match: 'already been reviewed',
    hebrew: 'בקשת ההצטרפות כבר נסקרה ואינה ניתנת לעדכון.',
  },
  {
    match: 'rejection reason is required',
    hebrew: 'יש להזין סיבת דחייה בעת דחיית בקשת הצטרפות.',
  },
  {
    match: 'concurrent update',
    hebrew: 'בוצע עדכון מקביל בנתונים. יש לרענן ולנסות שוב.',
  },
  {
    match: 'user was not found',
    hebrew: 'המשתמש לא נמצא במערכת.',
  },
  {
    match: 'institution was not found',
    hebrew: 'המוסד לא נמצא במערכת.',
  },
  {
    match: 'registration request was not found',
    hebrew: 'בקשת ההצטרפות לא נמצאה.',
  },
  {
    match: 'current password',
    hebrew: 'הסיסמה הנוכחית שגויה.',
  },
]

function toCamelCaseKey(key: string): string {
  if (!key) return key
  const cleaned = key.replace(/^\$\./, '')
  return cleaned.charAt(0).toLowerCase() + cleaned.slice(1)
}

function translateDetail(detail: string | undefined, status: number): string {
  if (detail) {
    const normalized = detail.toLowerCase()
    const translated = KNOWN_DETAIL_TRANSLATIONS.find((entry) =>
      normalized.includes(entry.match),
    )
    if (translated) {
      return translated.hebrew
    }
    return detail
  }

  return (
    STATUS_FALLBACK_MESSAGES[status] ??
    'אירעה שגיאה בלתי צפויה בתקשורת עם השרת. יש לנסות שוב.'
  )
}

export async function parseApiError(response: Response): Promise<ApiError> {
  let payload: ProblemDetails | null = null

  try {
    const contentType = response.headers.get('content-type') ?? ''
    if (
      contentType.includes('application/json') ||
      contentType.includes('application/problem+json')
    ) {
      payload = (await response.json()) as ProblemDetails
    }
  } catch {
    payload = null
  }

  const fieldErrors: Record<string, string[]> = {}
  if (payload?.errors && typeof payload.errors === 'object') {
    for (const [rawKey, messages] of Object.entries(payload.errors)) {
      if (Array.isArray(messages) && messages.length > 0) {
        fieldErrors[toCamelCaseKey(rawKey)] = messages.map((message) =>
          String(message),
        )
      }
    }
  }

  const status = payload?.status ?? response.status
  const title = payload?.title ?? response.statusText ?? 'Error'
  const detail = translateDetail(payload?.detail, status)

  return new ApiError({
    status,
    title,
    detail,
    fieldErrors,
  })
}

export function getErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    return error.detail
  }
  if (error instanceof Error && error.message) {
    return error.message
  }
  return 'אירעה שגיאה בלתי צפויה. יש לנסות שוב.'
}

export function applyApiFieldErrors(
  error: unknown,
  onFieldError: (field: string, message: string) => void,
): boolean {
  if (!(error instanceof ApiError)) {
    return false
  }

  const entries = Object.entries(error.fieldErrors)
  if (entries.length === 0) {
    return false
  }

  for (const [field, messages] of entries) {
    const firstMessage = messages[0]
    if (firstMessage) {
      onFieldError(field, firstMessage)
    }
  }

  return true
}
