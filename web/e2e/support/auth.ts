import type { Page } from '@playwright/test'

export const STORAGE_KEY = 'pulse:auth-tokens'

export type SessionRole = 'hospital' | 'rider' | 'admin' | 'unknown'

export interface SessionOptions {
  role: SessionRole
  hospitalId?: string | null
  expired?: boolean
  malformed?: boolean
}

interface StoredTokens {
  accessToken: string
  refreshToken: string
  idToken: string
}

const rolesBySession: Record<SessionRole, string[]> = {
  hospital: ['hospital'],
  rider: ['rider'],
  admin: ['admin'],
  unknown: ['guest'],
}

function encodePart(value: unknown): string {
  return Buffer.from(JSON.stringify(value), 'utf8').toString('base64url')
}

function makeToken(options: SessionOptions): string {
  const now = Math.floor(Date.now() / 1000)
  const roles = rolesBySession[options.role]
  const payload: Record<string, unknown> = {
    'https://pulse.app/pulse_user_id': `e2e-${options.role}`,
    'https://pulse.app/user_name': `e2e.${options.role}@pulse.local`,
    'https://pulse.app/roles': roles,
    iat: now - 30,
    exp: options.expired ? now - 10 : now + 3600,
  }

  if (options.role === 'hospital' && options.hospitalId) {
    payload['https://pulse.app/hospital_id'] = options.hospitalId
  }

  return `${encodePart({ alg: 'none', typ: 'JWT' })}.${encodePart(payload)}.`
}

export function tokensForSession(options: SessionOptions): StoredTokens {
  if (options.malformed) {
    return {
      accessToken: 'not-a-jwt',
      refreshToken: 'not-a-refresh-token',
      idToken: 'not-an-id-token',
    }
  }

  const token = makeToken(options)

  return {
    accessToken: token,
    refreshToken: token,
    idToken: token,
  }
}

async function installStoredTokens(page: Page, tokens: StoredTokens): Promise<void> {
  const value = JSON.stringify(tokens)

  await page.addInitScript(({ key, stored }) => {
    sessionStorage.setItem(key, stored)
  }, { key: STORAGE_KEY, stored: value })
}

export async function installTokens(page: Page, tokens: StoredTokens): Promise<void> {
  await installStoredTokens(page, tokens)
}

export async function installSession(page: Page, options: SessionOptions): Promise<void> {
  await installStoredTokens(page, tokensForSession(options))
}

export async function clearSession(page: Page): Promise<void> {
  await page.addInitScript((key) => {
    sessionStorage.removeItem(key)
  }, STORAGE_KEY)
}

export async function readStoredTokens(page: Page): Promise<StoredTokens | null> {
  return page.evaluate((key) => {
    const raw = sessionStorage.getItem(key)
    if (!raw) {
      return null
    }

    try {
      return JSON.parse(raw) as StoredTokens
    } catch {
      return null
    }
  }, STORAGE_KEY)
}
