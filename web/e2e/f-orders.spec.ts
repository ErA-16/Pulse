import { expect, test } from '@playwright/test'
import type { APIRequestContext } from '@playwright/test'
import {
  accessTokenForRole,
  apiGet,
  apiPut,
  login,
  postWithRetry,
  requireEnv,
} from './support/api'
import type { ApiResult, LoginTokens } from './support/api'
import { installSession } from './support/auth'

const ordersPath = '/api/v1/orders'
const sitePath = '/api/v1/hospitals/me/site'
const publicSitesPath = '/api/v1/sites/public?page=1&pageSize=20'
const disposablePassword = 'Valid!Password1'
const browserHospitalId = '00000000-0000-0000-0000-000000000001'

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
  priority: string
  sampleType: string
  pickupSite: SiteSummary
  dropoffSite: SiteSummary
  price: number
  deadlineAt: string
  acceptedAt: string | null
  pickedUpAt: string | null
  inTransitAt: string | null
  completedAt: string | null
  assignedRiderId: string | null
  version: number
  createdAt: string
  updatedAt: string
  riderDisplayName?: string | null
  latestTemperatureC?: number | null
  isFlagged?: boolean
  sampleDecision?: string
}

interface OrderPage {
  items: OrderResponse[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

interface OrderTrackingResponse {
  orderId: string
  riderId: string | null
  location: unknown
}

interface CancelOrderResponse {
  id: string
  status: string
  fee: number
  ruleVersion: number | null
  version: number
  updatedAt: string
}

interface OrderEventPage {
  items: Array<{
    toStatus: string
    fee: number | null
    ruleVersion: number | null
  }>
  nextCursor: string | null
}

let hospitalTokens: LoginTokens
let hospitalToken: string
let riderToken: string
let hospitalSite: SiteSummary
let publicSites: SiteSummary[]
let secondHospitalToken: string
let secondHospitalSite: SiteSummary
let secondHospitalOrderId: string
let pendingOrderId: string
let replayOrderId: string

function uniqueKey(prefix = 'f'): string {
  return `${prefix}-${crypto.randomUUID()}`
}

function listPath(params: Record<string, string | number>): string {
  const query = new URLSearchParams()

  for (const [key, value] of Object.entries(params)) {
    query.set(key, String(value))
  }

  return `${ordersPath}?${query.toString()}`
}

function expectError(result: ApiResult, status: number, code: string): void {
  expect(result.status).toBe(status)
  expect(result.body).toEqual(expect.objectContaining({ code }))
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

async function cancelOrder(
  request: APIRequestContext,
  token: string,
  id: string,
): Promise<ApiResult> {
  return postWithRetry(request, `${ordersPath}/${id}/cancel`, undefined, token)
}

function mockOrder(id: string): OrderResponse {
  const now = new Date().toISOString()

  return {
    id,
    status: 'pending',
    priority: 'routine',
    sampleType: 'blood',
    pickupSite: {
      id: '11111111-1111-1111-1111-111111111111',
      name: 'Public Lab',
      type: 'lab',
      address: '1 Public Road',
      latitude: 6.5,
      longitude: 3.4,
    },
    dropoffSite: {
      id: '22222222-2222-2222-2222-222222222222',
      name: 'Hospital Site',
      type: 'hospital',
      address: '2 Hospital Road',
      latitude: 6.5,
      longitude: 3.4,
    },
    price: 2000,
    deadlineAt: new Date(Date.now() + 3_600_000).toISOString(),
    acceptedAt: null,
    pickedUpAt: null,
    inTransitAt: null,
    completedAt: null,
    assignedRiderId: null,
    version: 1,
    createdAt: now,
    updatedAt: now,
    riderDisplayName: null,
    latestTemperatureC: null,
    isFlagged: false,
    sampleDecision: 'pending',
  }
}

test.describe.configure({ timeout: 240_000 })
test.skip(({ browserName }) => browserName !== 'chromium', 'F uses one shared disposable hospital across cases')

test.beforeAll(async ({ request, browserName }) => {
  test.setTimeout(180_000)

  if (browserName !== 'chromium') {
    return
  }

  hospitalTokens = await login(
    request,
    requireEnv('PULSE_E2E_HOSPITAL_EMAIL'),
    requireEnv('PULSE_E2E_HOSPITAL_PASSWORD'),
  )
  hospitalToken = hospitalTokens.accessToken

  const rider = await login(
    request,
    requireEnv('PULSE_E2E_RIDER_EMAIL'),
    requireEnv('PULSE_E2E_RIDER_PASSWORD'),
  )
  riderToken = rider.accessToken

  const hospitalSiteResult = await apiGet(request, sitePath, hospitalToken)
  expect(hospitalSiteResult.status).toBe(200)
  hospitalSite = hospitalSiteResult.body as SiteSummary

  const publicSitesResult = await apiGet(request, publicSitesPath, hospitalToken)
  expect(publicSitesResult.status).toBe(200)
  const publicPage = publicSitesResult.body as SitePage
  expect(publicPage.items.length).toBeGreaterThanOrEqual(2)
  publicSites = publicPage.items

  const email = `e2e.f.orders.${Date.now()}@pulse.local`
  const signup = await postWithRetry(request, '/api/v1/auth/signup', {
    hospitalName: 'E2E F Orders Hospital',
    email,
    password: disposablePassword,
  })
  expect(signup.status).toBe(201)

  const secondHospital = await login(request, email, disposablePassword)
  secondHospitalToken = secondHospital.accessToken

  const savedSite = await apiPut(request, sitePath, {
    name: 'E2E F Second Site',
    address: '1 F Orders Street',
    latitude: publicSites[0].latitude,
    longitude: publicSites[0].longitude,
  }, secondHospitalToken)
  expect(savedSite.status).toBe(201)
  secondHospitalSite = savedSite.body as SiteSummary

  const secondOrder = await createOrder(
    request,
    secondHospitalToken,
    publicSites[0].id,
    secondHospitalSite.id,
  )
  secondHospitalOrderId = secondOrder.id

  const pendingOrder = await createOrder(
    request,
    hospitalToken,
    publicSites[0].id,
    hospitalSite.id,
  )
  pendingOrderId = pendingOrder.id

  const replayOrder = await createOrder(
    request,
    hospitalToken,
    publicSites[0].id,
    hospitalSite.id,
  )
  replayOrderId = replayOrder.id
})

test.afterAll(async ({ request }) => {
  if (hospitalToken && pendingOrderId) {
    const result = await cancelOrder(request, hospitalToken, pendingOrderId)
    expect([200, 404, 409]).toContain(result.status)
  }

  if (secondHospitalToken && secondHospitalOrderId) {
    const result = await cancelOrder(request, secondHospitalToken, secondHospitalOrderId)
    expect([200, 404, 409]).toContain(result.status)
  }
})

test('F01 order list requires authentication', async ({ request }) => {
  const result = await apiGet(request, ordersPath)
  expectError(result, 401, 'UNAUTHORIZED')
})

test('F02 rider cannot list hospital orders', async ({ request }) => {
  const result = await apiGet(request, ordersPath, riderToken)
  expectError(result, 403, 'FORBIDDEN')
})

test('F03 order list page below 1 is rejected', async ({ request }) => {
  const result = await apiGet(request, listPath({ page: 0 }), hospitalToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('F04 order list page size above 100 is rejected', async ({ request }) => {
  const result = await apiGet(request, listPath({ pageSize: 101 }), hospitalToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('F05 unknown order status filter is rejected', async ({ request }) => {
  const result = await apiGet(request, listPath({ status: 'lost' }), hospitalToken)
  expectError(result, 400, 'INVALID_STATUS')
})

test('F06 order list with from after to is rejected', async ({ request }) => {
  const result = await apiGet(request, listPath({
    from: '2026-01-02T00:00:00Z',
    to: '2026-01-01T00:00:00Z',
  }), hospitalToken)
  expectError(result, 400, 'INVALID_DATE_RANGE')
})

test('F07 order list page beyond the last page is empty', async ({ request }) => {
  const base = await apiGet(request, listPath({ page: 1, pageSize: 20 }), hospitalToken)
  expect(base.status).toBe(200)
  const totalCount = (base.body as OrderPage).totalCount

  const result = await apiGet(request, listPath({ page: 999999, pageSize: 100 }), hospitalToken)
  expect(result.status).toBe(200)

  const page = result.body as OrderPage
  expect(page.items).toHaveLength(0)
  expect(page.totalCount).toBe(totalCount)
})

test('F08 hospital cannot read another hospital order', async ({ request }) => {
  const result = await apiGet(request, `${ordersPath}/${secondHospitalOrderId}`, hospitalToken)
  expectError(result, 404, 'ORDER_NOT_FOUND')
})

test('F09 unknown order id returns not found', async ({ request }) => {
  const result = await apiGet(request, `${ordersPath}/${crypto.randomUUID()}`, hospitalToken)
  expectError(result, 404, 'ORDER_NOT_FOUND')
})

test('F10 hospital cannot read another hospital tracking', async ({ request }) => {
  const result = await apiGet(
    request,
    `${ordersPath}/${secondHospitalOrderId}/tracking`,
    hospitalToken,
  )
  expectError(result, 404, 'ORDER_NOT_FOUND')
})

test('F11 tracking of an unassigned order returns no rider location', async ({ request }) => {
  const result = await apiGet(request, `${ordersPath}/${pendingOrderId}/tracking`, hospitalToken)
  expect(result.status).toBe(200)

  const tracking = result.body as OrderTrackingResponse
  expect(tracking.orderId).toBe(pendingOrderId)
  expect(tracking.location).toBeNull()
  expect(JSON.stringify(result.body).toLowerCase()).not.toContain('stack')
})

test('F12 hospital cannot cancel another hospital order', async ({ request }) => {
  const before = await apiGet(
    request,
    `${ordersPath}/${secondHospitalOrderId}`,
    secondHospitalToken,
  )
  expect(before.status).toBe(200)
  const beforeStatus = (before.body as OrderResponse).status

  const result = await cancelOrder(request, hospitalToken, secondHospitalOrderId)
  expectError(result, 404, 'ORDER_NOT_FOUND')

  const after = await apiGet(
    request,
    `${ordersPath}/${secondHospitalOrderId}`,
    secondHospitalToken,
  )
  expect(after.status).toBe(200)
  expect((after.body as OrderResponse).status).toBe(beforeStatus)
})

test('F15 cancelling an already cancelled order replays the stored response', async ({ request }) => {
  const first = await cancelOrder(request, hospitalToken, replayOrderId)
  expect(first.status).toBe(200)
  const firstBody = first.body as CancelOrderResponse
  expect(firstBody.status).toBe('cancelled')
  expect(firstBody.fee).toBe(0)
  expect(firstBody.ruleVersion).toBeNull()

  const replay = await cancelOrder(request, hospitalToken, replayOrderId)
  expect(replay.status).toBe(200)
  const replayBody = replay.body as CancelOrderResponse
  expect(replayBody.id).toBe(firstBody.id)
  expect(replayBody.status).toBe(firstBody.status)
  expect(replayBody.fee).toBe(firstBody.fee)
  expect(replayBody.ruleVersion).toBe(firstBody.ruleVersion)

  const adminToken = await accessTokenForRole(request, 'admin')
  const events = await apiGet(
    request,
    `/api/v1/admin/orders/${replayOrderId}/events?limit=100`,
    adminToken,
  )
  expect(events.status).toBe(200)
  const cancellationEvents = (events.body as OrderEventPage).items.filter(
    (item) => item.toStatus === 'cancelled' && item.fee !== null,
  )
  expect(cancellationEvents).toHaveLength(1)
})

test('F17 browser rejects a reversed date filter before calling the API', async ({ page }) => {
  let filteredCalls = 0
  const orderListPattern = /\/api\/v1\/orders(?:\?.*)?$/

  await installSession(page, { role: 'hospital', hospitalId: browserHospitalId })
  await page.route(orderListPattern, async (route) => {
    const url = new URL(route.request().url())
    if (url.searchParams.has('from') || url.searchParams.has('to')) {
      filteredCalls += 1
    }

    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        items: [],
        page: 1,
        pageSize: 20,
        totalCount: 0,
        totalPages: 0,
      }),
    })
  })

  await page.goto('/app/orders')
  await expect(page.getByText('No orders found')).toBeVisible()

  await page.locator('#fromFilter').fill('2026-02-02T10:00')
  await page.locator('#toFilter').fill('2026-02-01T10:00')
  await page.getByRole('button', { name: 'Apply filters' }).click()

  await expect(page.getByText('The start date must not be later than the end date.')).toBeVisible()
  expect(filteredCalls).toBe(0)
})

test('F18 browser shows a retry panel when order list fails', async ({ page }) => {
  const orderListPattern = /\/api\/v1\/orders(?:\?.*)?$/

  await installSession(page, { role: 'hospital', hospitalId: browserHospitalId })
  await page.route(orderListPattern, async (route) => {
    await route.fulfill({
      status: 500,
      contentType: 'application/json',
      body: JSON.stringify({
        code: 'REQUEST_FAILED',
        message: 'We could not complete that. Please try again.',
      }),
    })
  })

  await page.goto('/app/orders')

  await expect(page.getByText('Could not load orders')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Try again' })).toBeVisible()
})

test('F19 browser shows a safe error for a missing order', async ({ page }) => {
  const id = crypto.randomUUID()
  const detailPattern = new RegExp(`/api/v1/orders/${id}(?:/tracking)?$`)

  await installSession(page, { role: 'hospital', hospitalId: browserHospitalId })
  await page.route(detailPattern, async (route) => {
    await route.fulfill({
      status: 404,
      contentType: 'application/json',
      body: JSON.stringify({
        code: 'ORDER_NOT_FOUND',
        message: 'The order was not found.',
      }),
    })
  })

  await page.goto(`/app/orders/${id}`)

  await expect(page.getByText('Could not load this order')).toBeVisible()
  await expect(page.getByText('The order was not found.')).toBeVisible()

  const bodyText = await page.locator('body').innerText()
  expect(bodyText.toLowerCase()).not.toContain('stack trace')
})

test('F20 dismissing the cancel confirmation sends no request', async ({ page }) => {
  const id = crypto.randomUUID()
  const detailPattern = new RegExp(`/api/v1/orders/${id}(?:/tracking)?$`)
  const order = mockOrder(id)
  const dialogMessages: string[] = []
  let cancelCalls = 0

  page.on('dialog', async (dialog) => {
    dialogMessages.push(dialog.message())
    await dialog.dismiss()
  })

  await installSession(page, { role: 'hospital', hospitalId: browserHospitalId })
  await page.route(detailPattern, async (route) => {
    if (route.request().method() !== 'GET') {
      cancelCalls += 1
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          id,
          status: 'cancelled',
          fee: 0,
          ruleVersion: null,
          version: 2,
          updatedAt: new Date().toISOString(),
        }),
      })
      return
    }

    if (route.request().url().endsWith('/tracking')) {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ orderId: id, riderId: null, location: null }),
      })
      return
    }

    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(order),
    })
  })
  await page.route(/\/api\/v1\/routes(?:\?.*)?$/, async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ geometry: [], distanceMeters: 0, durationSeconds: 0, attribution: 'test' }),
    })
  })

  await page.goto(`/app/orders/${id}`)
  await expect(page.getByRole('button', { name: 'Cancel order' })).toBeVisible()

  await page.getByRole('button', { name: 'Cancel order' }).click()

  await expect.poll(() => dialogMessages).toEqual(['Cancel this order?'])
  expect(cancelCalls).toBe(0)
  await expect(page.getByRole('button', { name: 'Cancel order' })).toBeVisible()
})
