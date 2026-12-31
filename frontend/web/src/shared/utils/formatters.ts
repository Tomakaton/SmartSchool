export function formatDate(value: string | null | undefined): string {
  if (!value) return '—'
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) {
    return value
  }
  return new Intl.DateTimeFormat('he-IL', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  }).format(date)
}

export function formatDateTime(value: string | null | undefined): string {
  if (!value) return '—'
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) {
    return value
  }
  const datePart = new Intl.DateTimeFormat('he-IL', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  }).format(date)
  const timePart = new Intl.DateTimeFormat('he-IL', {
    hour: '2-digit',
    minute: '2-digit',
  }).format(date)
  return `${datePart} · ${timePart}`
}

export function formatFullName(
  firstName: string | null | undefined,
  lastName: string | null | undefined,
  fallback = 'ללא שם',
): string {
  const parts = [firstName?.trim(), lastName?.trim()].filter(Boolean)
  return parts.length > 0 ? parts.join(' ') : fallback
}

export function getInitials(
  firstName: string | null | undefined,
  lastName: string | null | undefined,
  email?: string,
): string {
  const first = firstName?.trim().charAt(0) ?? ''
  const last = lastName?.trim().charAt(0) ?? ''
  const combined = `${first}${last}`.trim()
  if (combined) return combined
  return email?.trim().charAt(0).toUpperCase() || '?'
}

export function isAssignmentActive(validTo: string | null): boolean {
  if (!validTo) return true
  const end = new Date(`${validTo}T23:59:59`)
  if (Number.isNaN(end.getTime())) return true
  return end.getTime() >= Date.now()
}

/**
 * Converts a JS Date into ISO day-of-week numbering matching LessonTemplate.cs
 * (1 = Monday ... 7 = Sunday).
 */
export function toIsoDayOfWeek(date: Date): number {
  const jsDay = date.getDay()
  return jsDay === 0 ? 7 : jsDay
}

export function formatTimeOnly(value: string): string {
  const match = value.match(/^(\d{2}:\d{2})/)
  return match ? match[1] : value
}
