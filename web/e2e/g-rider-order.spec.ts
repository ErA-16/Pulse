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

const ordersPath = '/api/v1/orders'
const sitePath = '/api/v1/hospitals/me/site'
const publicSitesPath = '/api/v1/sites/public?page=1&pageSize=20'
const offersCurrentPath = '/api/v1/offers/current'
const disposablePassword = 'Valid!Password1'
const mainOrderCandidateCount = 12

interface SiteSummary {
  id: string
  name: string
  type: string
  address: string
  latitude: number
  longitude: number
}

interface SitePage {
  items: SiteSummary[]
}

interface CreatedOrder {
  id: string
  status: string
}

interface OrderResponse {
  id: string
  status: string
  sampleDecision?: string
  sampleDecisionReason?: string | null
}

interface OfferResponse {
  id: string
  orderId: string
}

interface OrderEventPage {
  items: Array<{
    toStatus: string
  }>
  nextCursor: string | null
}

interface OrderPage {
  items: Array<{
    id: string
    status: string
  }>
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

interface RiderSignupResponse {
  id: string
}

interface AdminRiderResponse {
  approvalStatus: string
  isAvailable: boolean
}

interface CreatedRider {
  token: string
}

let hospitalToken: string
let adminToken: string
let riderToken: string
let hospitalSite: SiteSummary
let publicSites: SiteSummary[]
let mainOrderId: string
let unassignedOrderId: string

function uniqueKey(prefix = 'g'): string {
  return `${prefix}-${crypto.randomUUID()}`
}

function expectError(result: ApiResult, status: number, code: string): void {
  expect(result.status).toBe(status)
  expect(result.body).toEqual(expect.objectContaining({ code }))
}

async function wait(ms: number): Promise<void> {
  await new Promise((resolve) => setTimeout(resolve, ms))
}

async function createOrder(
  request: APIRequestContext,
  token: string,
  pickupSiteId: string,
  dropoffSiteId: string,
): Promise<CreatedOrder> {
  const result = await postWithRetry(request, ordersPath, {
    pickupSiteId,
    dropoffSiteId,
    priority: 'routine',
    sampleType: 'blood',
  }, token, { 'Idempotency-Key': uniqueKey() })

  expect(result.status).toBe(201)
  return result.body as CreatedOrder
}

async function getOrder(request: APIRequestContext, id: string): Promise<OrderResponse> {
  const result = await apiGet(request, `${ordersPath}/${id}`, hospitalToken)
  expect(result.status).toBe(200)
  return result.body as OrderResponse
}

async function updateStatus(
  request: APIRequestContext,
  token: string,
  id: string,
  body: unknown,
): Promise<ApiResult> {
  return postWithRetry(request, `${ordersPath}/${id}/status`, body, token)
}

async function reportTemperature(
  request: APIRequestContext,
  token: string,
  id: string,
  body: unknown,
): Promise<ApiResult> {
  return postWithRetry(request, `${ordersPath}/${id}/temperature`, body, token)
}

async function decideSample(
  request: APIRequestContext,
  token: string,
  id: string,
  body: unknown,
): Promise<ApiResult> {
  return postWithRetry(request, `${ordersPath}/${id}/sample-decision`, body, token)
}

async function cancelOrder(
  request: APIRequestContext,
  token: string,
  id: string,
): Promise<ApiResult> {
  return postWithRetry(request, `${ordersPath}/${id}/cancel`, undefined, token)
}

async function cancelOrders(
  request: APIRequestContext,
  token: string,
  ids: string[],
): Promise<void> {
  for (const id of ids) {
    const result = await cancelOrder(request, token, id)
    expect([200, 404, 409]).toContain(result.status)
  }
}

async function clearOpenOrders(request: APIRequestContext, token: string): Promise<void> {
  const ids: string[] = []

  for (const status of ['pending', 'offered']) {
    for (let page = 1; ; page++) {
      const result = await apiGet(
        request,
        `${ordersPath}?status=${status}&page=${page}&pageSize=100`,
        token,
      )
      expect(result.status).toBe(200)

      const body = result.body as OrderPage
      ids.push(...body.items.map((item) => item.id))

      if (body.items.length === 0 || page >= body.totalPages) {
        break
      }
    }
  }

  await cancelOrders(request, token, Array.from(new Set(ids)))
}

async function createDisposableRider(
  request: APIRequestContext,
  adminAccessToken: string,
): Promise<CreatedRider> {
  const stamp = Date.now()
  const email = `e2e.g.rider.${stamp}@pulse.local`
  const phoneNumber = `+2348${String(stamp).slice(-6)}${String(Math.floor(Math.random() * 1000)).padStart(3, '0')}`

  const signup = await postWithRetry(request, '/api/v1/auth/rider-signup', {
    displayName: 'E2E G Rider',
    email,
    password: disposablePassword,
    phoneNumber,
  })
  expect(signup.status).toBe(201)
  const rider = signup.body as RiderSignupResponse
  expect(rider.id).toBeTruthy()

  const approval = await postWithRetry(
    request,
    `/api/v1/admin/riders/${rider.id}/approve`,
    undefined,
    adminAccessToken,
  )
  expect(approval.status).toBe(200)
  const approvedRider = approval.body as AdminRiderResponse
  expect(approvedRider.approvalStatus).toBe('approved')
  expect(approvedRider.isAvailable).toBe(true)

  const tokens = await login(request, email, disposablePassword)
  return { token: tokens.accessToken }
}

async function acceptOfferFromOrders(
  request: APIRequestContext,
  token: string,
  orderIds: string[],
): Promise<string> {
  const deadline = Date.now() + 90_000
  const expectedOrderIds = new Set(orderIds)

  while (Date.now() < deadline) {
    const current = await apiGet(request, offersCurrentPath, token)

    if (current.status === 204) {
      await wait(2_000)
      continue
    }

    if (current.status === 429) {
      await wait(61_000)
      continue
    }

    expect(current.status).toBe(200)
    const offer = current.body as OfferResponse

    if (expectedOrderIds.has(offer.orderId)) {
      const accepted = await postWithRetry(
        request,
        `/api/v1/offers/${offer.id}/accept`,
        undefined,
        token,
      )

      if (accepted.status === 200) {
        return offer.orderId
      }

      if (accepted.status !== 409) {
        expect(accepted.status).toBe(200)
      }

      await wait(2_000)
      continue
    }

    const declined = await postWithRetry(
      request,
      `/api/v1/offers/${offer.id}/decline`,
      undefined,
      token,
    )
    expect([200, 409]).toContain(declined.status)
    await wait(2_000)
  }

  throw new Error('No offer for any expected order within 90 seconds.')
}

test.describe.configure({ timeout: 360_000 })
test.skip(({ browserName }) => browserName !== 'chromium', 'G uses one shared disposable rider across cases')

test.beforeAll(async ({ request }) => {
  test.setTimeout(240_000)

  hospitalToken = await accessTokenForRole(request, 'hospital')
  adminToken = await accessTokenForRole(request, 'admin')
  await clearOpenOrders(request, hospitalToken)
  const rider = await createDisposableRider(request, adminToken)
  riderToken = rider.token

  const hospitalSiteResult = await apiGet(request, sitePath, hospitalToken)
  expect(hospitalSiteResult.status).toBe(200)
  hospitalSite = hospitalSiteResult.body as SiteSummary

  const publicSitesResult = await apiGet(request, publicSitesPath, hospitalToken)
  expect(publicSitesResult.status).toBe(200)
  const publicPage = publicSitesResult.body as SitePage
  expect(publicPage.items.length).toBeGreaterThanOrEqual(1)
  publicSites = publicPage.items

  const mainOrderCandidates: string[] = []

  for (let index = 0; index < mainOrderCandidateCount; index++) {
    const order = await createOrder(
      request,
      hospitalToken,
      publicSites[0].id,
      hospitalSite.id,
    )
    mainOrderCandidates.push(order.id)
  }

  mainOrderId = await acceptOfferFromOrders(
    request,
    riderToken,
    mainOrderCandidates,
  )
  await cancelOrders(request, hospitalToken, mainOrderCandidates.filter((id) => id !== mainOrderId))

  const unassignedOrder = await createOrder(
    request,
    hospitalToken,
    publicSites[0].id,
    hospitalSite.id,
  )
  unassignedOrderId = unassignedOrder.id
})

test.afterAll(async ({ request }) => {
  if (riderToken) {
    const result = await apiPut(
      request,
      '/api/v1/riders/me/availability',
      { isAvailable: false },
      riderToken,
    )
    expect(result.status).toBe(204)
  }

  if (hospitalToken) {
    await cancelOrders(
      request,
      hospitalToken,
      [mainOrderId, unassignedOrderId].filter(Boolean),
    )
  }
})

test('G01 status update requires authentication', async ({ request }) => {
  const result = await apiPost(request, `${ordersPath}/${mainOrderId}/status`, {
    status: 'picked_up',
  })
  expectError(result, 401, 'UNAUTHORIZED')
})

test('G02 hospital cannot update rider status', async ({ request }) => {
  const result = await updateStatus(request, hospitalToken, mainOrderId, {
    status: 'picked_up',
  })
  expectError(result, 403, 'FORBIDDEN')
})

test('G03 status update without status is rejected', async ({ request }) => {
  const result = await updateStatus(request, riderToken, mainOrderId, {})
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('G04 unsupported rider status is rejected', async ({ request }) => {
  const result = await updateStatus(request, riderToken, mainOrderId, {
    status: 'pending',
  })
  expectError(result, 400, 'ORDER_STATUS_NOT_SUPPORTED')
})

test('G05 invalid status jump is refused', async ({ request }) => {
  const result = await updateStatus(request, riderToken, mainOrderId, {
    status: 'delivered',
  })
  expectError(result, 409, 'ORDER_STATUS_INVALID')

  const order = await getOrder(request, mainOrderId)
  expect(order.status).toBe('accepted')
})

test('G21 temperature before pickup is refused', async ({ request }) => {
  const result = await reportTemperature(request, riderToken, mainOrderId, {
    temperatureC: 4,
    readingId: uniqueKey('g-temp'),
  })
  expectError(result, 409, 'TEMPERATURE_NOT_ALLOWED')
})

test('G06 rider cannot update an unassigned order', async ({ request }) => {
  const result = await updateStatus(request, riderToken, unassignedOrderId, {
    status: 'picked_up',
  })
  expectError(result, 404, 'ORDER_NOT_FOUND')
})

test('G08 repeated same status is idempotent', async ({ request }) => {
  const first = await updateStatus(request, riderToken, mainOrderId, {
    status: 'picked_up',
  })
  expect(first.status).toBe(200)

  const second = await updateStatus(request, riderToken, mainOrderId, {
    status: 'picked_up',
  })
  expect(second.status).toBe(200)

  const events = await apiGet(
    request,
    `/api/v1/admin/orders/${mainOrderId}/events?limit=100`,
    adminToken,
  )
  expect(events.status).toBe(200)
  const pickedUpEvents = (events.body as OrderEventPage).items.filter(
    (item) => item.toStatus === 'picked_up',
  )
  expect(pickedUpEvents).toHaveLength(1)
})

test('G09 delivery failed without a reason is rejected', async ({ request }) => {
  const inTransit = await updateStatus(request, riderToken, mainOrderId, {
    status: 'in_transit',
  })
  expect(inTransit.status).toBe(200)

  const result = await updateStatus(request, riderToken, mainOrderId, {
    status: 'delivery_failed',
  })
  expectError(result, 400, 'DELIVERY_FAILED_REASON_REQUIRED')
})

test('G10 delivery-failed reason over 256 characters is rejected', async ({ request }) => {
  const result = await updateStatus(request, riderToken, mainOrderId, {
    status: 'delivery_failed',
    reason: 'x'.repeat(257),
  })
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('G12 temperature report requires authentication', async ({ request }) => {
  const result = await apiPost(request, `${ordersPath}/${mainOrderId}/temperature`, {
    temperatureC: 4,
    readingId: uniqueKey('g-temp'),
  })
  expectError(result, 401, 'UNAUTHORIZED')
})

test('G13 hospital cannot report temperature', async ({ request }) => {
  const result = await reportTemperature(request, hospitalToken, mainOrderId, {
    temperatureC: 4,
    readingId: uniqueKey('g-temp'),
  })
  expectError(result, 403, 'FORBIDDEN')
})

test('G14 temperature below -50 is rejected', async ({ request }) => {
  const result = await reportTemperature(request, riderToken, mainOrderId, {
    temperatureC: -50.1,
    readingId: uniqueKey('g-temp'),
  })
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('G15 temperature above 50 is rejected', async ({ request }) => {
  const result = await reportTemperature(request, riderToken, mainOrderId, {
    temperatureC: 50.1,
    readingId: uniqueKey('g-temp'),
  })
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('G16 temperature without reading id is rejected', async ({ request }) => {
  const result = await reportTemperature(request, riderToken, mainOrderId, {
    temperatureC: 4,
  })
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('G17 reading id over 128 characters is rejected', async ({ request }) => {
  const result = await reportTemperature(request, riderToken, mainOrderId, {
    temperatureC: 4,
    readingId: 'r'.repeat(129),
  })
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('G19 reading id reused with a different temperature is refused', async ({ request }) => {
  const readingId = uniqueKey('g-reading')
  const first = await reportTemperature(request, riderToken, mainOrderId, {
    temperatureC: 4.5,
    readingId,
  })
  expect(first.status).toBe(200)

  const replay = await reportTemperature(request, riderToken, mainOrderId, {
    temperatureC: 5,
    readingId,
  })
  expectError(replay, 409, 'READING_ID_REUSED')
})

test('G20 temperature on an unassigned order is refused', async ({ request }) => {
  const result = await reportTemperature(request, riderToken, unassignedOrderId, {
    temperatureC: 4,
    readingId: uniqueKey('g-temp'),
  })
  expectError(result, 404, 'ORDER_NOT_FOUND')

  const cancelled = await cancelOrder(request, hospitalToken, unassignedOrderId)
  expect(cancelled.status).toBe(200)
})

test('G24 deciding an unflagged sample is refused', async ({ request }) => {
  const result = await decideSample(request, hospitalToken, mainOrderId, {
    decision: 'accepted',
  })
  expectError(result, 409, 'SAMPLE_NOT_FLAGGED')
})

test('G23 rejecting a sample without a reason is refused', async ({ request }) => {
  const flagged = await reportTemperature(request, riderToken, mainOrderId, {
    temperatureC: 9,
    readingId: uniqueKey('g-flag'),
  })
  expect(flagged.status).toBe(200)

  const result = await decideSample(request, hospitalToken, mainOrderId, {
    decision: 'rejected',
  })
  expectError(result, 400, 'REJECT_REASON_REQUIRED')
})

test('G25 a different second sample decision is refused', async ({ request }) => {
  const first = await decideSample(request, hospitalToken, mainOrderId, {
    decision: 'accepted',
  })
  expect(first.status).toBe(200)

  const second = await decideSample(request, hospitalToken, mainOrderId, {
    decision: 'rejected',
    reason: 'The sample temperature was outside the accepted range.',
  })
  expectError(second, 409, 'SAMPLE_DECISION_ALREADY_MADE')

  const order = await getOrder(request, mainOrderId)
  expect(order.sampleDecision).toBe('accepted')
  expect(order.sampleDecisionReason).toBeNull()
})

test('G11 cancelled order cannot be moved by rider', async ({ request }) => {
  const requested = await cancelOrder(request, hospitalToken, mainOrderId)
  expect(requested.status).toBe(200)

  const requestedOrder = await getOrder(request, mainOrderId)
  expect(requestedOrder.status).toBe('cancel_requested')

  const cancelled = await updateStatus(request, riderToken, mainOrderId, {
    status: 'cancelled',
  })
  expect(cancelled.status).toBe(200)

  const cancelledOrder = await getOrder(request, mainOrderId)
  expect(cancelledOrder.status).toBe('cancelled')

  const result = await updateStatus(request, riderToken, mainOrderId, {
    status: 'in_transit',
  })
  expectError(result, 409, 'ORDER_STATUS_INVALID')
})
