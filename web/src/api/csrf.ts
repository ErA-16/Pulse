import { apiBaseUrl } from './base'

let cachedToken: string | null = null
let pendingToken: Promise<string> | null = null

export async function getCsrfToken(force = false): Promise<string> {
  if (!force && cachedToken) {
    return cachedToken
  }

  if (pendingToken) {
    return pendingToken
  }

  pendingToken = (async () => {
    const response = await fetch(`${apiBaseUrl}/api/v1/auth/csrf`, {
      method: 'GET',
      credentials: 'include',
      cache: 'no-store',
      headers: { Accept: 'application/json' },
    })

    if (!response.ok) {
      throw new Error('CSRF_UNAVAILABLE')
    }

    const body = await response.json() as { csrfToken?: unknown }

    if (typeof body.csrfToken !== 'string' || body.csrfToken.length === 0) {
      throw new Error('CSRF_UNAVAILABLE')
    }

    cachedToken = body.csrfToken
    return cachedToken
  })()

  try {
    return await pendingToken
  } finally {
    pendingToken = null
  }
}

export function clearCsrfToken(): void {
  cachedToken = null
}
