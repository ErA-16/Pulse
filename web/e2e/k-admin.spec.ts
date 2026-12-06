import { expect, test } from '@playwright/test'
import type { APIRequestContext } from '@playwright/test'
import {
  accessTokenForRole,
  apiGet,
  apiPut,
  login,
  postWithRetry,
} from './support/api'
import type { ApiResult } from './support/api'

const adminPath = '/api/v1/admin'
const availabilityPath = '/api/v1/riders/me/availability'
const disposablePassword = 'Valid!Password1'

interface RiderSignupResponse {
  id: string
}

interface AdminRiderResponse {
  id: string
  approvalStatus: string
}

interface CancellationRulePage {
  items: Array<{
    version: number
    effectiveFrom: string
  }>
}

let adminToken = ''
let hospitalToken = ''
let pendingRiderId = ''
let approvedRiderId = ''
let approvedRiderToken = ''

function expectError(result: ApiResult, status: number, code: string): void {
  expect(result.status).toBe(status)
  expect(result.body).toEqual(expect.objectContaining({ code }))
}

async function createRider(
  request: APIRequestContext,
  prefix: string,
): Promise<{ id: string; email: string }> {
  const stamp = Date.now()
  const email = `e2e.k.${prefix}.${stamp}@pulse.local`
  const phoneNumber = `+2348${String(stamp).slice(-6)}${String(Math.floor(Math.random() * 1000)).padStart(3, '0')}`
  const signup = await postWithRetry(request, '/api/v1/auth/rider-signup', {
    displayName: `E2E K ${prefix} Rider`,
    email,
    password: disposablePassword,
    phoneNumber,
  })
  expect(signup.status).toBe(201)

  const rider = signup.body as RiderSignupResponse
  expect(rider.id).toBeTruthy()

  return { id: rider.id, email }
}

test.describe.configure({ timeout: 120_000 })
test.skip(({ browserName }) => browserName !== 'chromium', 'K uses shared disposable riders across cases')

test.beforeAll(async ({ request }) => {
  test.setTimeout(120_000)

  adminToken = await accessTokenForRole(request, 'admin')
  hospitalToken = await accessTokenForRole(request, 'hospital')

  const pendingRider = await createRider(request, 'pending')
  pendingRiderId = pendingRider.id

  const approvedRider = await createRider(request, 'approved')
  approvedRiderId = approvedRider.id

  const approval = await postWithRetry(
    request,
    `${adminPath}/riders/${approvedRiderId}/approve`,
    undefined,
    adminToken,
  )
  expect(approval.status).toBe(200)
  expect((approval.body as AdminRiderResponse).approvalStatus).toBe('approved')

  approvedRiderToken = (await login(request, approvedRider.email, disposablePassword)).accessToken
})

test.afterAll(async ({ request }) => {
  if (approvedRiderToken) {
    const result = await apiPut(
      request,
      availabilityPath,
      { isAvailable: false },
      approvedRiderToken,
    )
    expect(result.status).toBe(204)
  }

  if (adminToken && pendingRiderId) {
    const result = await postWithRetry(
      request,
      `${adminPath}/riders/${pendingRiderId}/reject`,
      { reason: 'E2E K cleanup' },
      adminToken,
    )
    expect([200, 409]).toContain(result.status)
  }
})

test('K01 admin rider list requires authentication', async ({ request }) => {
  const result = await apiGet(request, `${adminPath}/riders`)
  expectError(result, 401, 'UNAUTHORIZED')
})

test('K02 hospital cannot use admin rider list', async ({ request }) => {
  const result = await apiGet(request, `${adminPath}/riders`, hospitalToken)
  expectError(result, 403, 'FORBIDDEN')
})

test('K03 unknown rider status filter is rejected', async ({ request }) => {
  const result = await apiGet(request, `${adminPath}/riders?status=lost`, adminToken)
  expectError(result, 400, 'INVALID_RIDER_STATUS')
})

test('K04 invalid rider cursor is rejected', async ({ request }) => {
  const result = await apiGet(request, `${adminPath}/riders?cursor=not-base64-cursor`, adminToken)
  expectError(result, 400, 'INVALID_CURSOR')
})

test('K05 unknown rider id is not found', async ({ request }) => {
  const result = await apiGet(request, `${adminPath}/riders/${crypto.randomUUID()}`, adminToken)
  expectError(result, 404, 'RIDER_NOT_FOUND')
})

test('K06 approving an unknown rider is not found', async ({ request }) => {
  const result = await postWithRetry(
    request,
    `${adminPath}/riders/${crypto.randomUUID()}/approve`,
    undefined,
    adminToken,
  )
  expectError(result, 404, 'RIDER_NOT_FOUND')
})

test('K07 rejecting without a reason is refused', async ({ request }) => {
  const result = await postWithRetry(
    request,
    `${adminPath}/riders/${pendingRiderId}/reject`,
    { reason: '' },
    adminToken,
  )
  expect(result.status).toBe(400)
  expect(['VALIDATION_FAILED', 'REJECTION_REASON_REQUIRED']).toContain(
    (result.body as { code?: string }).code,
  )
})

test('K08 rejecting an approved rider is refused', async ({ request }) => {
  const result = await postWithRetry(
    request,
    `${adminPath}/riders/${approvedRiderId}/reject`,
    { reason: 'Late' },
    adminToken,
  )
  expectError(result, 409, 'RIDER_APPROVAL_STATE_INVALID')

  const rider = await apiGet(request, `${adminPath}/riders/${approvedRiderId}`, adminToken)
  expect(rider.status).toBe(200)
  expect((rider.body as AdminRiderResponse).approvalStatus).toBe('approved')
})

test('K09 cancellation rule percent above 100 is rejected', async ({ request }) => {
  const effectiveFrom = new Date(Date.now() + 365 * 24 * 60 * 60 * 1000 + Math.floor(Math.random() * 1000000)).toISOString()
  const result = await postWithRetry(
    request,
    `${adminPath}/cancellation-rules`,
    {
      effectiveFrom,
      cancellationFeePercentBeforePickup: 100.01,
      cancellationMinimumFeeNgn: 100,
      cancellationFeePercentAfterPickup: 20,
    },
    adminToken,
  )
  expectError(result, 400, 'VALIDATION_FAILED')

  const rules = await apiGet(request, `${adminPath}/cancellation-rules?limit=100`, adminToken)
  expect(rules.status).toBe(200)
  const page = rules.body as CancellationRulePage
  expect(page.items.some((rule) => Date.parse(rule.effectiveFrom) === Date.parse(effectiveFrom))).toBe(false)
})

test('K10 audit actor-type filter rejects an unknown value', async ({ request }) => {
  const result = await apiGet(request, `${adminPath}/audit?actorType=visitor`, adminToken)
  expectError(result, 400, 'INVALID_ACTOR_TYPE')
})
