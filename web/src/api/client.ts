import { getAccessToken } from '../auth/keycloak'
import type { ApiErrorBody, SignupRequest, SignupResponse } from '../types/api'
import { apiBaseUrl } from './base'

export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly details: unknown

  constructor(status: number, body: ApiErrorBody) {
    super(body.message || 'The request could not be completed.')
    this.name = 'ApiError'
    this.status = status
    this.code = body.code || 'REQUEST_FAILED'
    this.details = body.details
  }
}

export interface SignupErrors {
  hospitalName?: string
  email?: string
  password?: string
}

export function validateSignupInput(input: SignupRequest): SignupErrors {
  const errors: SignupErrors = {}
  const hospitalName = input.hospitalName.trim()
  const email = input.email.trim()

  if (hospitalName.length < 2 || hospitalName.length > 200) {
    errors.hospitalName = 'Enter a hospital name between 2 and 200 characters.'
  }

  if (email.length > 256 || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
    errors.email = 'Enter a valid email address.'
  }

  if (input.password.length < 8 || input.password.length > 128) {
    errors.password = 'Use a password between 8 and 128 characters.'
  } else {
    const missing: string[] = []

    if (!/[A-Z]/.test(input.password)) {
      missing.push('an uppercase letter')
    }

    if (!/[^A-Za-z0-9]/.test(input.password)) {
      missing.push('a symbol')
    }

    if (missing.length > 0) {
      errors.password = `Add ${missing.join(' and ')}.`
    }
  }

  return errors
}

export function toQuery(values: Record<string, string | number | boolean | null | undefined>): string {
  const query = new URLSearchParams()

  for (const [key, value] of Object.entries(values)) {
    if (value === null || value === undefined || value === '') {
      continue
    }

    query.set(key, String(value))
  }

  const result = query.toString()
  return result ? `?${result}` : ''
}

export function errorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    return error.message
  }

  if (error instanceof Error && error.message === 'NETWORK_UNAVAILABLE') {
    return 'We could not reach the Pulse server. Check that the API is running and try again.'
  }

  if (error instanceof Error && error.message === 'REQUEST_TIMEOUT') {
    return 'The Pulse server took too long to respond. Try again.'
  }

  if (error instanceof Error && error.message === 'SIGN_IN_EXPIRED') {
    return 'Your session ended. Sign in again.'
  }

  return 'Something went wrong. Please try again.'
}

export async function apiRequest<T>(path: string, init: RequestInit = {}, timeoutMs = 15000): Promise<T> {
  const headers = new Headers(init.headers)
  headers.set('Accept', 'application/json')

  if (init.body !== undefined && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }

  const token = await getAccessToken()

  if (token) {
    headers.set('Authorization', `Bearer ${token}`)
  }

  const url = `${apiBaseUrl}${path.startsWith('/') ? path : `/${path}`}`
  let response: Response

  try {
    response = await fetch(url, {
      ...init,
      headers,
      signal: init.signal ?? AbortSignal.timeout(timeoutMs),
    })
  } catch (error) {
    const name = error instanceof Error ? error.name : ''
    throw new Error(name === 'TimeoutError' || name === 'AbortError' ? 'REQUEST_TIMEOUT' : 'NETWORK_UNAVAILABLE', { cause: error })
  }

  if (!response.ok) {
    let body: ApiErrorBody = {
      code: 'REQUEST_FAILED',
      message: 'The request could not be completed.',
    }

    try {
      const parsed = await response.json() as Partial<ApiErrorBody>
      if (typeof parsed.code === 'string' && typeof parsed.message === 'string') {
        body = {
          code: parsed.code,
          message: parsed.message,
          details: parsed.details,
        }
      }
    } catch {
      body = {
        code: 'REQUEST_FAILED',
        message: response.status >= 500
          ? 'The server could not complete the request.'
          : 'The request could not be completed.',
      }
    }

    throw new ApiError(response.status, body)
  }

  if (response.status === 204) {
    return undefined as T
  }

  const text = await response.text()
  if (!text) {
    return undefined as T
  }

  return JSON.parse(text) as T
}

export async function signup(request: SignupRequest): Promise<SignupResponse> {
  return apiRequest<SignupResponse>('/api/v1/auth/signup', {
    method: 'POST',
    body: JSON.stringify(request),
  }, 45000)
}
