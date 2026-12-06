import type { APIRequestContext, APIResponse } from '@playwright/test'

export type RoleName = 'hospital' | 'rider' | 'admin'

export interface LoginTokens {
  accessToken: string
  refreshToken: string
  idToken: string
  expiresIn: number
}

export interface ApiResult {
  status: number
  body: unknown
  headers: Record<string, string>
}

const tokenCache = new Map<RoleName, string>()
const rateLimitWaitMs = 61_000

function apiBaseUrl(): string {
  return (process.env.PULSE_E2E_API_BASE_URL ?? 'http://localhost:5235').replace(/\/+$/, '')
}

export function requireEnv(name: string): string {
  const value = process.env[name]
  if (!value) {
    throw new Error(`Missing required environment value: ${name}`)
  }

  return value
}

async function parseBody(response: APIResponse): Promise<unknown> {
  const text = await response.text()
  if (!text) {
    return null
  }

  try {
    return JSON.parse(text) as unknown
  } catch {
    return text
  }
}

async function wait(ms: number): Promise<void> {
  await new Promise((resolve) => setTimeout(resolve, ms))
}

export async function login(request: APIRequestContext, email: string, password: string): Promise<LoginTokens> {
  const result = await postWithRetry(request, '/api/v1/auth/login', { email, password })
  if (result.status !== 200) {
    throw new Error(`Login failed with status ${result.status}: ${JSON.stringify(result.body)}`)
  }

  const tokens = result.body as Partial<LoginTokens>
  if (
    typeof tokens.accessToken !== 'string'
    || typeof tokens.refreshToken !== 'string'
    || typeof tokens.idToken !== 'string'
    || typeof tokens.expiresIn !== 'number'
  ) {
    throw new Error('Login response had an unexpected shape.')
  }

  return tokens as LoginTokens
}

export async function apiGet(
  request: APIRequestContext,
  path: string,
  accessToken?: string,
): Promise<ApiResult> {
  const headers: Record<string, string> = { Accept: 'application/json' }

  if (accessToken) {
    headers.Authorization = `Bearer ${accessToken}`
  }

  const response = await request.get(`${apiBaseUrl()}${path}`, { headers })
  return { status: response.status(), body: await parseBody(response), headers: response.headers() }
}

export async function apiPost(
  request: APIRequestContext,
  path: string,
  data: unknown,
  accessToken?: string,
  extraHeaders?: Record<string, string>,
): Promise<ApiResult> {
  const headers: Record<string, string> = { Accept: 'application/json', ...extraHeaders }

  if (accessToken) {
    headers.Authorization = `Bearer ${accessToken}`
  }

  const response = await request.post(`${apiBaseUrl()}${path}`, { data, headers })
  return { status: response.status(), body: await parseBody(response), headers: response.headers() }
}

export async function postWithRetry(
  request: APIRequestContext,
  path: string,
  data: unknown,
  accessToken?: string,
  extraHeaders?: Record<string, string>,
): Promise<ApiResult> {
  const result = await apiPost(request, path, data, accessToken, extraHeaders)

  if (result.status !== 429) {
    return result
  }

  await wait(rateLimitWaitMs)
  return apiPost(request, path, data, accessToken, extraHeaders)
}

export async function apiPut(
  request: APIRequestContext,
  path: string,
  data: unknown,
  accessToken?: string,
): Promise<ApiResult> {
  const headers: Record<string, string> = { Accept: 'application/json' }

  if (accessToken) {
    headers.Authorization = `Bearer ${accessToken}`
  }

  const response = await request.put(`${apiBaseUrl()}${path}`, { data, headers })
  return { status: response.status(), body: await parseBody(response), headers: response.headers() }
}

export async function accessTokenForRole(request: APIRequestContext, role: RoleName): Promise<string> {
  const cached = tokenCache.get(role)
  if (cached) {
    return cached
  }

  const email = requireEnv(`PULSE_E2E_${role.toUpperCase()}_EMAIL`)
  const password = requireEnv(`PULSE_E2E_${role.toUpperCase()}_PASSWORD`)
  const tokens = await login(request, email, password)
  tokenCache.set(role, tokens.accessToken)
  return tokens.accessToken
}
