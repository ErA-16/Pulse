import type { ApiErrorBody, SignupRequest, SignupResponse } from '../types/api'
import { apiBaseUrl } from './base'
import { clearCsrfToken, getCsrfToken } from './csrf'

export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly details: unknown

  constructor(status: number, body: ApiErrorBody) {
    super(body.message || 'That did not work. Please try again.')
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

let unauthorizedHandler: (() => void) | null = null

export function setUnauthorizedHandler(handler: (() => void) | null): void {
  unauthorizedHandler = handler
}

function isUnsafeMethod(init: RequestInit): boolean {
  const method = (init.method ?? 'GET').toUpperCase()
  return method !== 'GET' && method !== 'HEAD' && method !== 'OPTIONS' && method !== 'TRACE'
}

export function hasRepeatedPasswordCharacters(password: string): boolean {
  return /(.)\1{2,}/.test(password)
}

export function hasSequentialPasswordCharacters(password: string): boolean {
  for (let index = 0; index <= password.length - 3; index += 1) {
    const first = password.charCodeAt(index)
    const second = password.charCodeAt(index + 1)
    const third = password.charCodeAt(index + 2)
    const step = second - first

    if ((step === 1 || step === -1) && third - second === step) {
      return true
    }
  }

  return false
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

  if (input.password.length < 15 || input.password.length > 72) {
    errors.password = 'Use a password between 15 and 72 characters.'
  } else if (hasRepeatedPasswordCharacters(input.password)) {
    errors.password = 'Avoid 3 or more repeated characters.'
  } else if (hasSequentialPasswordCharacters(input.password)) {
    errors.password = 'Avoid 3 or more sequential characters.'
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
    return 'We could not connect. Check your internet connection and try again.'
  }

  if (error instanceof Error && error.message === 'REQUEST_TIMEOUT') {
    return 'Pulse is taking too long to respond. Please try again.'
  }

  if (error instanceof Error && error.message === 'CSRF_UNAVAILABLE') {
    return 'We could not verify this page. Refresh the page and try again.'
  }

  return 'We could not complete that. Please try again.'
}

async function performRequest<T>(
  path: string,
  init: RequestInit,
  timeoutMs: number,
  allowCsrfRetry: boolean,
  forceCsrfToken: boolean,
): Promise<T> {
  const headers = new Headers(init.headers)
  headers.set('Accept', 'application/json')

  if (init.body !== undefined && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }

  if (isUnsafeMethod(init)) {
    headers.set('X-CSRF-Token', await getCsrfToken(forceCsrfToken))
  }

  const url = `${apiBaseUrl}${path.startsWith('/') ? path : `/${path}`}`
  let response: Response

  try {
    response = await fetch(url, {
      ...init,
      headers,
      credentials: 'include',
      signal: init.signal ?? AbortSignal.timeout(timeoutMs),
    })
  } catch (error) {
    const name = error instanceof Error ? error.name : ''
    throw new Error(name === 'TimeoutError' || name === 'AbortError' ? 'REQUEST_TIMEOUT' : 'NETWORK_UNAVAILABLE', { cause: error })
  }

  if (!response.ok) {
    let body: ApiErrorBody = {
      code: 'REQUEST_FAILED',
      message: 'That did not work. Please try again.',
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
        message: 'We could not complete that. Please try again.',
      }
    }

    if (response.status === 403 && body.code === 'CSRF_FAILED' && allowCsrfRetry && isUnsafeMethod(init)) {
      clearCsrfToken()
      return performRequest<T>(path, init, timeoutMs, false, true)
    }

    if (response.status === 401) {
      unauthorizedHandler?.()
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

export async function apiRequest<T>(path: string, init: RequestInit = {}, timeoutMs = 15000): Promise<T> {
  return performRequest<T>(path, init, timeoutMs, true, false)
}

export async function signup(request: SignupRequest): Promise<SignupResponse> {
  return apiRequest<SignupResponse>('/api/v1/auth/signup', {
    method: 'POST',
    body: JSON.stringify(request),
  }, 45000)
}
