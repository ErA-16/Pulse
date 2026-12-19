import { apiRequest, setUnauthorizedHandler } from '../api/client'
import type { AuthSessionResponse } from '../types/api'

export interface AuthSession {
  initialized: boolean
  authenticated: boolean
  roles: string[]
  hospitalId: string | null
  userName: string | null
}

let initialized = false
let authenticated = false
let roles: string[] = []
let hospitalId: string | null = null
let userName: string | null = null
let initialization: Promise<void> | null = null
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

function applySession(response: AuthSessionResponse): void {
  authenticated = response.authenticated === true
  roles = authenticated && Array.isArray(response.roles)
    ? response.roles.filter((role): role is string => typeof role === 'string')
    : []
  hospitalId = authenticated && typeof response.hospitalId === 'string' ? response.hospitalId : null
  userName = authenticated && typeof response.userName === 'string' ? response.userName : null
  initialized = true
  notify()
}

function clearSession(): void {
  authenticated = false
  roles = []
  hospitalId = null
  userName = null
  initialized = true
  notify()
}

setUnauthorizedHandler(() => {
  if (authenticated || !initialized) {
    clearSession()
  }
})

export function initializeAuth(): Promise<void> {
  if (!initialization) {
    initialized = false
    notify()

    initialization = (async () => {
      try {
        const response = await apiRequest<AuthSessionResponse>('/api/v1/auth/session', {}, 10000)
        applySession(response)
      } catch {
        clearSession()
      }
    })()
  }

  return initialization
}

export function getAuthSession(): AuthSession {
  return {
    initialized,
    authenticated,
    roles,
    hospitalId,
    userName,
  }
}

export async function requestPasswordReset(email: string): Promise<void> {
  await apiRequest<{ message: string }>('/api/v1/auth/forgot-password', {
    method: 'POST',
    body: JSON.stringify({ email }),
  }, 15000)
}

export async function signIn(email: string, password: string): Promise<void> {
  if (!initialized) {
    await initializeAuth()
  }

  const response = await apiRequest<AuthSessionResponse>('/api/v1/auth/login', {
    method: 'POST',
    body: JSON.stringify({ email, password }),
  }, 15000)

  applySession(response)
}

export async function signOut(): Promise<void> {
  try {
    await apiRequest<void>('/api/v1/auth/logout', { method: 'POST' }, 8000)
  } catch {
    clearSession()
    return
  }

  clearSession()
}

export function consumeSignInNext(): string {
  const nextPath = sessionStorage.getItem('pulse:sign-in-next')
  sessionStorage.removeItem('pulse:sign-in-next')
  return nextPath && nextPath.startsWith('/') && !nextPath.startsWith('//') ? nextPath : '/app'
}

export { ApiError as AuthError } from '../api/client'
