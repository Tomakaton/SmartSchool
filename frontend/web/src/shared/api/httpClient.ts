import { parseApiError } from './problemDetails'
import {
  clearStoredTokens,
  getStoredTokens,
  setStoredTokens,
} from './tokenStorage'
import { ApiError, type AuthTokenPair } from './types'

const API_BASE_URL =
  (import.meta.env.VITE_API_BASE_URL as string | undefined)?.replace(
    /\/$/,
    '',
  ) ?? ''

type QueryValue = string | number | boolean | null | undefined

export interface ApiRequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
  body?: unknown
  query?: Record<string, QueryValue>
  headers?: Record<string, string>
  signal?: AbortSignal
  skipAuth?: boolean
}

let activeRefreshPromise: Promise<AuthTokenPair | null> | null = null

function buildUrl(path: string, query?: Record<string, QueryValue>): string {
  const normalizedPath = path.startsWith('/') ? path : `/${path}`
  const base = `${API_BASE_URL}${normalizedPath}`

  if (!query) {
    return base
  }

  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined && value !== null && value !== '') {
      params.set(key, String(value))
    }
  }

  const serialized = params.toString()
  return serialized ? `${base}?${serialized}` : base
}

async function performSingleFlightRefresh(): Promise<AuthTokenPair | null> {
  if (activeRefreshPromise) {
    return activeRefreshPromise
  }

  const currentTokens = getStoredTokens()
  if (!currentTokens?.refreshToken) {
    clearStoredTokens()
    return null
  }

  activeRefreshPromise = (async () => {
    try {
      const response = await fetch(buildUrl('/api/auth/refresh'), {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Accept: 'application/json',
        },
        body: JSON.stringify({ refreshToken: currentTokens.refreshToken }),
      })

      if (!response.ok) {
        clearStoredTokens()
        return null
      }

      const rotated = (await response.json()) as AuthTokenPair
      setStoredTokens(rotated)
      return rotated
    } catch {
      clearStoredTokens()
      return null
    } finally {
      activeRefreshPromise = null
    }
  })()

  return activeRefreshPromise
}

async function executeRequest<T>(
  path: string,
  options: ApiRequestOptions,
  isRetry: boolean,
): Promise<T> {
  const method = options.method ?? 'GET'
  const headers: Record<string, string> = {
    Accept: 'application/json',
    ...options.headers,
  }

  if (options.body !== undefined) {
    headers['Content-Type'] = 'application/json'
  }

  if (!options.skipAuth) {
    const tokens = getStoredTokens()
    if (tokens?.accessToken) {
      headers.Authorization = `Bearer ${tokens.accessToken}`
    }
  }

  let response: Response
  try {
    response = await fetch(buildUrl(path, options.query), {
      method,
      headers,
      body:
        options.body !== undefined ? JSON.stringify(options.body) : undefined,
      signal: options.signal,
    })
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') {
      throw error
    }
    throw new ApiError({
      status: 0,
      title: 'NetworkError',
      detail: 'לא ניתן להתחבר לשרת. יש לבדוק את החיבור ולנסות שוב.',
    })
  }

  if (response.status === 401 && !options.skipAuth && !isRetry) {
    const refreshed = await performSingleFlightRefresh()
    if (refreshed) {
      return executeRequest<T>(path, options, true)
    }
  }

  if (!response.ok) {
    throw await parseApiError(response)
  }

  if (response.status === 204) {
    return undefined as T
  }

  const contentType = response.headers.get('content-type') ?? ''
  if (!contentType.includes('application/json')) {
    return undefined as T
  }

  return (await response.json()) as T
}

export function apiRequest<T>(
  path: string,
  options: ApiRequestOptions = {},
): Promise<T> {
  return executeRequest<T>(path, options, false)
}
