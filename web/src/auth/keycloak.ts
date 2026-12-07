import { apiBaseUrl } from '../api/base'
import type { ApiErrorBody, AuthTokensResponse } from '../types/api'

export interface AuthSession {
  initialized: boolean
  authenticated: boolean
  roles: string[]
  hospitalId: string | null
  userName: string | null
}

interface StoredTokens {
  accessToken: string
  refreshToken: string
  idToken: string
}

interface TokenClaims {
  roles: string[]
  hospitalId: string | null
  userName: string | null
  expiresAt: number
}

export class AuthError extends Error {
  readonly status: number
  readonly code: string

  constructor(status: number, code: string, message: string) {
    super(message)
    this.name = 'AuthError'
    this.status = status
    this.code = code
  }
}

const storageKey = 'pulse:auth-tokens'
const refreshAheadSeconds = 30

let initialized = false
let tokens: StoredTokens | null = null
let claims: TokenClaims | null = null
let initialization: Promise<void> | null = null
let refreshPromise: Promise<boolean> | null = null
const listeners = new Set<() => void>()

function notify(): void {
  for (const listener of listeners) {
    listener()
  }
}

export function subscribeToAuth(listener: () => void): () => void {
  listeners.add(listener)

  return () => {
    listeners.delete(listener)
  }
}

function valuesFromClaim(value: unknown): string[] {
  if (!Array.isArray(value)) {
    return []
  }

  return value.filter((item): item is string => typeof item === 'string')
}

function decodeToken(token: string): TokenClaims | null {
  const parts = token.split('.')

  if (parts.length < 2) {
    return null
  }

  try {
    const encoded = parts[1].replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(parts[1].length / 4) * 4, '=')
    const binary = atob(encoded)
    const bytes = Uint8Array.from(binary, (character) => character.charCodeAt(0))
    const payload = JSON.parse(new TextDecoder().decode(bytes)) as Record<string, unknown>
    const realmAccess = payload.realm_access
    let roles = valuesFromClaim(payload.roles)

    if (roles.length === 0 && realmAccess !== null && typeof realmAccess === 'object') {
      roles = valuesFromClaim((realmAccess as Record<string, unknown>).roles)
    }

    const userName = typeof payload.preferred_username === 'string'
      ? payload.preferred_username
      : typeof payload.email === 'string'
        ? payload.email
        : null

    return {
      roles,
      hospitalId: typeof payload.hospital_id === 'string' ? payload.hospital_id : null,
      userName,
      expiresAt: typeof payload.exp === 'number' ? payload.exp : 0,
    }
  } catch {
    return null
  }
}

function readStoredTokens(): StoredTokens | null {
  const raw = sessionStorage.getItem(storageKey)

  if (!raw) {
    return null
  }

  try {
    const parsed = JSON.parse(raw) as Partial<StoredTokens>

    if (
      typeof parsed.accessToken !== 'string'
      || typeof parsed.refreshToken !== 'string'
      || typeof parsed.idToken !== 'string'
    ) {
      return null
    }

    return {
      accessToken: parsed.accessToken,
      refreshToken: parsed.refreshToken,
      idToken: parsed.idToken,
    }
  } catch {
    return null
  }
}

function persistTokens(): void {
  try {
    if (!tokens) {
      sessionStorage.removeItem(storageKey)
      return
    }

    sessionStorage.setItem(storageKey, JSON.stringify(tokens))
  } catch {
    return
  }
}

function clearTokens(): void {
  tokens = null
  claims = null
  persistTokens()
  notify()
}

function setTokens(response: AuthTokensResponse): void {
  const nextClaims = decodeToken(response.accessToken)

  if (!nextClaims) {
    clearTokens()
    throw new AuthError(0, 'REQUEST_FAILED', 'We could not finish signing you in. Please try again.')
  }

  tokens = {
    accessToken: response.accessToken,
    refreshToken: response.refreshToken,
    idToken: response.idToken,
  }
  claims = nextClaims
  persistTokens()
  notify()
}

function isExpiring(): boolean {
  if (!claims || claims.expiresAt <= 0) {
    return true
  }

  return claims.expiresAt * 1000 - Date.now() < refreshAheadSeconds * 1000
}

async function authFetch<T>(path: string, body: unknown, timeoutMs: number): Promise<T> {
  const controller = new AbortController()
  const timer = window.setTimeout(() => controller.abort(), timeoutMs)

  try {
    const response = await fetch(`${apiBaseUrl}${path}`, {
      method: 'POST',
      headers: {
        Accept: 'application/json',
        'Content-Type': 'application/json',
      },
      body: JSON.stringify(body),
      signal: controller.signal,
    })
    const text = await response.text()
    let parsed: Partial<ApiErrorBody> = {}

    if (text) {
      try {
        parsed = JSON.parse(text) as Partial<ApiErrorBody>
      } catch {
        parsed = {}
      }
    }

    if (!response.ok) {
      throw new AuthError(
        response.status,
        parsed.code ?? 'REQUEST_FAILED',
        parsed.message ?? 'That did not work. Please try again.',
      )
    }

    if (!text) {
      return undefined as T
    }

    try {
      return JSON.parse(text) as T
    } catch {
      throw new AuthError(0, 'REQUEST_FAILED', 'We could not complete that. Please try again.')
    }
  } catch (error) {
    if (error instanceof AuthError) {
      throw error
    }

    const name = error instanceof Error ? error.name : ''
    throw new AuthError(
      0,
      name === 'AbortError' ? 'REQUEST_TIMEOUT' : 'NETWORK_UNAVAILABLE',
      name === 'AbortError'
        ? 'Pulse is taking too long to respond. Please try again.'
        : 'We could not connect. Check your internet connection and try again.',
    )
  } finally {
    window.clearTimeout(timer)
  }
}

function refreshTokens(): Promise<boolean> {
  if (refreshPromise) {
    return refreshPromise
  }

  const current = tokens

  if (!current) {
    return Promise.resolve(false)
  }

  refreshPromise = (async () => {
    try {
      const response = await authFetch<AuthTokensResponse>(
        '/api/v1/auth/refresh',
        { refreshToken: current.refreshToken },
        15000,
      )
      setTokens(response)
      return true
    } catch (error) {
      if (error instanceof AuthError && (error.status === 400 || error.status === 401)) {
        clearTokens()
      }

      return false
    } finally {
      refreshPromise = null
    }
  })()

  return refreshPromise
}

export function initializeAuth(): Promise<void> {
  if (!initialization) {
    initialized = false
    notify()

    initialization = (async () => {
      const stored = readStoredTokens()

      if (!stored) {
        initialized = true
        notify()
        return
      }

      tokens = stored
      claims = decodeToken(stored.accessToken)

      if (!claims) {
        clearTokens()
        initialized = true
        notify()
        return
      }

      if (isExpiring()) {
        const refreshed = await refreshTokens()

        if (!refreshed && claims && claims.expiresAt * 1000 <= Date.now()) {
          clearTokens()
        }
      }

      initialized = true
      notify()
    })()
  }

  return initialization
}

export function getAuthSession(): AuthSession {
  const authenticated = initialized
    && tokens !== null
    && claims !== null
    && claims.expiresAt * 1000 > Date.now()

  return {
    initialized,
    authenticated,
    roles: authenticated && claims ? claims.roles : [],
    hospitalId: authenticated && claims ? claims.hospitalId : null,
    userName: authenticated && claims ? claims.userName : null,
  }
}

export async function getAccessToken(): Promise<string | null> {
  if (!tokens || !claims) {
    return null
  }

  if (isExpiring()) {
    const refreshed = await refreshTokens()

    if (!refreshed || !tokens || isExpiring()) {
      throw new Error('SIGN_IN_EXPIRED')
    }
  }

  return tokens.accessToken
}

export async function signIn(email: string, password: string): Promise<void> {
  if (!initialized) {
    await initializeAuth()
  }

  clearTokens()
  const response = await authFetch<AuthTokensResponse>('/api/v1/auth/login', { email, password }, 15000)
  setTokens(response)
}

export async function signOut(): Promise<void> {
  const current = tokens

  if (current) {
    try {
      await authFetch<void>(
        '/api/v1/auth/logout',
        { refreshToken: current.refreshToken, idToken: current.idToken || undefined },
        8000,
      )
    } catch {
      clearTokens()
      return
    }
  }

  clearTokens()
}

export function consumeSignInNext(): string {
  const nextPath = sessionStorage.getItem('pulse:sign-in-next')
  sessionStorage.removeItem('pulse:sign-in-next')
  return nextPath && nextPath.startsWith('/') && !nextPath.startsWith('//') ? nextPath : '/app'
}
