import { expect, test } from '@playwright/test'
import type { APIRequestContext } from '@playwright/test'
import { apiGet, apiPut, login, postWithRetry, requireEnv } from './support/api'
import type { ApiResult, LoginTokens } from './support/api'
import { installTokens } from './support/auth'

const sitePath = '/api/v1/hospitals/me/site'
const disposablePassword = 'Valid!Password1'
const initialSite = {
  name: 'E2E C Hospital',
  address: '1 E2E Street',
  latitude: 6.5,
  longitude: 3.4,
}

interface HospitalSite {
  id: string
  name: string
  type: string
  address: string
  latitude: number
  longitude: number
  nextLocationChangeAt: string | null
}

interface DisposableHospital {
  token: string
  tokens: LoginTokens
}

let disposable: DisposableHospital
let riderToken: string
let hospitalToken: string
let noSiteToken: string
let noSiteTokens: LoginTokens

function expectError(result: ApiResult, status: number, code: string): void {
  expect(result.status).toBe(status)
  expect(result.body).toEqual(expect.objectContaining({ code }))
}

async function ensureSite(request: APIRequestContext): Promise<HospitalSite> {
  const current = await apiGet(request, sitePath, disposable.token)

  if (current.status === 404) {
    const created = await apiPut(request, sitePath, initialSite, disposable.token)
    expect(created.status).toBe(201)
    return created.body as HospitalSite
  }

  expect(current.status).toBe(200)
  return current.body as HospitalSite
}

test.describe.configure({ timeout: 120_000 })
test.skip(({ browserName }) => browserName !== 'chromium', 'C uses one shared disposable hospital for site writes')

test.beforeAll(async ({ request, browserName }) => {
  if (browserName !== 'chromium') {
    return
  }

  const email = `e2e.c.site.${Date.now()}@pulse.local`
  const signup = await postWithRetry(request, '/api/v1/auth/signup', {
    hospitalName: 'E2E C Site Hospital',
    email,
    password: disposablePassword,
  })
  expect(signup.status).toBe(201)

  const tokens = await login(request, email, disposablePassword)
  disposable = { token: tokens.accessToken, tokens }

  noSiteTokens = await login(
    request,
    requireEnv('PULSE_E2E_HOSPITAL_NO_SITE_EMAIL'),
    requireEnv('PULSE_E2E_HOSPITAL_NO_SITE_PASSWORD'),
  )
  noSiteToken = noSiteTokens.accessToken

  const rider = await login(
    request,
    requireEnv('PULSE_E2E_RIDER_EMAIL'),
    requireEnv('PULSE_E2E_RIDER_PASSWORD'),
  )
  riderToken = rider.accessToken

  const hospital = await login(
    request,
    requireEnv('PULSE_E2E_HOSPITAL_EMAIL'),
    requireEnv('PULSE_E2E_HOSPITAL_PASSWORD'),
  )
  hospitalToken = hospital.accessToken
})

test('C01 site read requires authentication', async ({ request }) => {
  const result = await apiGet(request, sitePath)
  expectError(result, 401, 'UNAUTHORIZED')
})

test('C02 rider cannot read hospital site', async ({ request }) => {
  const result = await apiGet(request, sitePath, riderToken)
  expectError(result, 403, 'FORBIDDEN')
})

test('C03 missing site returns not found and shows an empty form', async ({ page, request }) => {
  const result = await apiGet(request, sitePath, noSiteToken)
  expectError(result, 404, 'HOSPITAL_SITE_NOT_FOUND')

  await installTokens(page, noSiteTokens)
  await page.goto('/app/site')

  await expect(page.getByRole('heading', { name: 'Hospital site' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Add site' })).toBeVisible()
  await expect(page.locator('#siteName')).toHaveValue('')
  await expect(page.locator('#siteAddress')).toHaveValue('')
})

test('C04 site write requires authentication', async ({ request }) => {
  const result = await apiPut(request, sitePath, initialSite)
  expectError(result, 401, 'UNAUTHORIZED')
})

test('C05 rider cannot write hospital site', async ({ request }) => {
  const result = await apiPut(request, sitePath, initialSite, riderToken)
  expectError(result, 403, 'FORBIDDEN')
})

test('C06 site body missing fields', async ({ request }) => {
  const result = await apiPut(request, sitePath, {}, hospitalToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('C07 site name is whitespace only', async ({ request }) => {
  const result = await apiPut(request, sitePath, {
    ...initialSite,
    name: '   ',
  }, noSiteToken)

  expectError(result, 400, 'VALIDATION_FAILED')

  const after = await apiGet(request, sitePath, noSiteToken)
  expectError(after, 404, 'HOSPITAL_SITE_NOT_FOUND')
})

test('C08 site name exceeds 128 characters', async ({ request }) => {
  const result = await apiPut(request, sitePath, {
    ...initialSite,
    name: 'a'.repeat(129),
  }, noSiteToken)

  expectError(result, 400, 'VALIDATION_FAILED')
})

test('C09 site address is whitespace only', async ({ request }) => {
  const result = await apiPut(request, sitePath, {
    ...initialSite,
    address: '   ',
  }, noSiteToken)

  expectError(result, 400, 'VALIDATION_FAILED')

  const after = await apiGet(request, sitePath, noSiteToken)
  expectError(after, 404, 'HOSPITAL_SITE_NOT_FOUND')
})

test('C10 site address exceeds 256 characters', async ({ request }) => {
  const result = await apiPut(request, sitePath, {
    ...initialSite,
    address: 'a'.repeat(257),
  }, noSiteToken)

  expectError(result, 400, 'VALIDATION_FAILED')
})

test('C11 site latitude is out of range', async ({ request }) => {
  const result = await apiPut(request, sitePath, {
    ...initialSite,
    latitude: 90.0001,
  }, noSiteToken)

  expectError(result, 400, 'VALIDATION_FAILED')
})

test('C12 site longitude is out of range', async ({ request }) => {
  const result = await apiPut(request, sitePath, {
    ...initialSite,
    longitude: -180.0001,
  }, noSiteToken)

  expectError(result, 400, 'VALIDATION_FAILED')
})

test('C13 first site save creates the site', async ({ request }) => {
  const result = await apiPut(request, sitePath, initialSite, disposable.token)

  expect(result.status).toBe(201)
  const location = result.headers.location ?? result.headers.Location
  expect(location).toContain(sitePath)
  expect(result.body).toMatchObject(initialSite)

  const after = await apiGet(request, sitePath, disposable.token)
  expect(after.status).toBe(200)
  expect(after.body).toMatchObject(initialSite)
})

test('C14 coordinate change inside the cooldown is refused', async ({ request }) => {
  const site = await ensureSite(request)
  const result = await apiPut(request, sitePath, {
    name: site.name,
    address: site.address,
    latitude: site.latitude + 0.1,
    longitude: site.longitude + 0.1,
  }, disposable.token)

  expectError(result, 409, 'HOSPITAL_LOCATION_COOLDOWN')

  const after = await apiGet(request, sitePath, disposable.token)
  expect(after.body).toMatchObject({
    latitude: site.latitude,
    longitude: site.longitude,
  })
})

test('C15 name-only change inside the cooldown succeeds', async ({ request }) => {
  const site = await ensureSite(request)
  const result = await apiPut(request, sitePath, {
    name: `${site.name} Updated`,
    address: site.address,
    latitude: site.latitude,
    longitude: site.longitude,
  }, disposable.token)

  expect(result.status).toBe(200)
  const body = result.body as HospitalSite
  expect(body.name).toBe(`${site.name} Updated`)
  expect(body.latitude).toBe(site.latitude)
  expect(body.longitude).toBe(site.longitude)
  expect(body.nextLocationChangeAt).toBe(site.nextLocationChangeAt)
})
