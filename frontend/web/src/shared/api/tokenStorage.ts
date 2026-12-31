import type { AuthTokenPair } from './types'

const STORAGE_KEY = 'smartschool.auth.tokens'

type TokenChangeListener = (tokens: AuthTokenPair | null) => void

const listeners = new Set<TokenChangeListener>()

function notify(tokens: AuthTokenPair | null) {
  for (const listener of listeners) {
    listener(tokens)
  }
}

export function getStoredTokens(): AuthTokenPair | null {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY)
    if (!raw) return null
    const parsed = JSON.parse(raw) as Partial<AuthTokenPair>
    if (
      typeof parsed.accessToken !== 'string' ||
      typeof parsed.refreshToken !== 'string' ||
      typeof parsed.accessTokenExpiresAt !== 'string' ||
      typeof parsed.refreshTokenExpiresAt !== 'string'
    ) {
      return null
    }
    return {
      accessToken: parsed.accessToken,
      accessTokenExpiresAt: parsed.accessTokenExpiresAt,
      refreshToken: parsed.refreshToken,
      refreshTokenExpiresAt: parsed.refreshTokenExpiresAt,
    }
  } catch {
    return null
  }
}

export function setStoredTokens(tokens: AuthTokenPair): void {
  try {
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(tokens))
  } catch {
    // Ignore storage quota errors in restricted browsing contexts.
  }
  notify(tokens)
}

export function clearStoredTokens(): void {
  try {
    window.localStorage.removeItem(STORAGE_KEY)
  } catch {
    // Ignore storage access errors.
  }
  notify(null)
}

export function subscribeToTokenChanges(
  listener: TokenChangeListener,
): () => void {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}
