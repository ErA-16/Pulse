import { expect, test } from '@playwright/test'
import type { APIRequestContext } from '@playwright/test'
import {
  accessTokenForRole,
  apiGet,
  apiPost,
  apiPut,
  login,
  postWithRetry,
} from './support/api'
import type { ApiResult } from './support/api'

const riderProfilePath = '/api/v1/riders/me'
const riderHistoryPath = '/api/v1/riders/me/history'
const availabilityPath = '/api/v1/riders/me/availability'
const locationPath = '/api/v1/riders/me/location'
const offersPath = '/api/v1/offers'
const disposablePassword = 'Valid!Password1'

interface RiderSignupResponse {
  id: string
}

interface AdminRiderResponse {
  approvalStatus: string
}

let adminToken = ''
let hospitalToken = ''
let riderToken = ''

function expectError(result: ApiResult, status: number, code: string): void {
  expect(result.status).toBe(status)
  expect(result.body).toEqual(expect.objectContaining({ code }))
}

function historyQueryPath(params: Record<string, string>): string {
  const query = new URLSearchParams(params)
  return `${riderHistoryPath}?${query.toString()}`
}

async function createApprovedRider(request: APIRequestContext): Promise<void> {
  const stamp = Date.now()
  const email = `e2e.j.rider.${stamp}@pulse.local`
  const phoneNumber = `+2348${String(stamp).slice(-6)}${String(Math.floor(Math.random() * 1000)).padStart(3, '0')}`
  const signup = await postWithRetry(request, '/api/v1/auth/rider-signup', {
    displayName: 'E2E J Rider',
    email,
    password: disposablePassword,
    phoneNumber,
  })
  expect(signup.status).toBe(201)
  const rider = signup.body as RiderSignupResponse

  const approval = await postWithRetry(
    request,
    `/api/v1/admin/riders/${rider.id}/approve`,
    undefined,
    adminToken,
  )
  expect(approval.status).toBe(200)
  expect((approval.body as AdminRiderResponse).approvalStatus).toBe('approved')

  riderToken = (await login(request, email, disposablePassword)).accessToken
}

test.describe.configure({ timeout: 120_000 })
test.skip(({ browserName }) => browserName !== 'chromium', 'J uses one disposable rider across cases')

test.beforeAll(async ({ request }) => {
  test.setTimeout(120_000)

  adminToken = await accessTokenForRole(request, 'admin')
  hospitalToken = await accessTokenForRole(request, 'hospital')
  await createApprovedRider(request)
})

test.afterAll(async ({ request }) => {
  if (!riderToken) {
    return
  }

  const result = await apiPut(request, availabilityPath, { isAvailable: false }, riderToken)
  expect(result.status).toBe(204)
})

test('J01 rider profile requires authentication', async ({ request }) => {
  const result = await apiGet(request, riderProfilePath)
  expectError(result, 401, 'UNAUTHORIZED')
})

test('J02 hospital cannot read rider profile', async ({ request }) => {
  const result = await apiGet(request, riderProfilePath, hospitalToken)
  expectError(result, 403, 'FORBIDDEN')
})

test('J05 rider history rejects a non-finished status', async ({ request }) => {
  const result = await apiGet(request, historyQueryPath({ status: 'Accepted' }), riderToken)
  expectError(result, 400, 'INVALID_HISTORY_STATUS')
})

test('J06 rider history rejects from after to', async ({ request }) => {
  const result = await apiGet(request, historyQueryPath({
    from: '2026-01-02T00:00:00Z',
    to: '2026-01-01T00:00:00Z',
  }), riderToken)
  expectError(result, 400, 'INVALID_DATE_RANGE')
})

test('J07 rider history page size above 100 is rejected', async ({ request }) => {
  const result = await apiGet(request, historyQueryPath({ pageSize: '101' }), riderToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('J08 availability without its boolean is rejected', async ({ request }) => {
  const result = await apiPut(request, availabilityPath, {}, riderToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('J09 location with no active order is refused', async ({ request }) => {
  const result = await apiPut(request, locationPath, {
    latitude: 6.5,
    longitude: 3.4,
  }, riderToken)
  expectError(result, 409, 'NO_ACTIVE_ORDER')
})

test('J10 rider location latitude out of range is rejected', async ({ request }) => {
  const result = await apiPut(request, locationPath, {
    latitude: 91,
    longitude: 3.4,
  }, riderToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('J11 rider location longitude out of range is rejected', async ({ request }) => {
  const result = await apiPut(request, locationPath, {
    latitude: 6.5,
    longitude: -181,
  }, riderToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('J12 current offer returns no content when none is open', async ({ request }) => {
  const result = await apiGet(request, `${offersPath}/current`, riderToken)
  expect(result.status).toBe(204)
  expect(result.body).toBeNull()
})

test('J13 accepting an unknown offer is not found', async ({ request }) => {
  const result = await apiPost(
    request,
    `${offersPath}/${crypto.randomUUID()}/accept`,
    undefined,
    riderToken,
  )
  expectError(result, 404, 'OFFER_NOT_FOUND')
})
