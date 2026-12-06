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
import type { ApiResult } from './support/api'

const sitePath = '/api/v1/hospitals/me/site'
const publicSitesPath = '/api/v1/sites/public?page=1&pageSize=20'
const ordersPath = '/api/v1/orders'
const orderListPath = '/api/v1/orders?page=1&pageSize=1'
const disposablePassword = 'Valid!Password1'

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
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

interface OrderPage {
  totalCount: number
}

interface CreatedOrder {
  id: string
  priority: string
  sampleType: string
  pickupSiteId: string
  dropoffSiteId: string
}

interface EventPage {
  items: unknown[]
  nextCursor: string | null
}

type CreateBody = Record<string, unknown>

let hospitalToken: string
let noSiteToken: string
let riderToken: string
let adminToken: string
let hospitalSite: SiteSummary
let publicSites: SiteSummary[]
let secondHospitalToken: string
let secondHospitalSite: SiteSummary

function uniqueKey(prefix = 'e'): string {
  return `${prefix}-${crypto.randomUUID()}`
}

function maxLengthKey(): string {
  return `${crypto.randomUUID().replace(/-/g, '')}${'k'.repeat(96)}`
}

function validBody(pickupSiteId = publicSites[0].id, dropoffSiteId = hospitalSite.id): CreateBody {
  return {
    pickupSiteId,
    dropoffSiteId,
    priority: 'routine',
    sampleType: 'blood',
  }
}

function expectError(result: ApiResult, status: number, code: string): void {
  expect(result.status).toBe(status)
  expect(result.body).toEqual(expect.objectContaining({ code }))
}

function expectValidation(result: ApiResult): void {
  expectError(result, 400, 'VALIDATION_FAILED')
}

function createdOrder(result: ApiResult): CreatedOrder {
  expect(result.status).toBe(201)
  return result.body as CreatedOrder
}

function replayedOrder(result: ApiResult): CreatedOrder {
  expect(result.status).toBe(200)
  return result.body as CreatedOrder
}

async function createOrder(
  request: APIRequestContext,
  token: string,
  body: unknown,
  key: string | null = uniqueKey(),
): Promise<ApiResult> {
  const headers: Record<string, string> = {}

  if (key !== null) {
    headers['Idempotency-Key'] = key
  }

  return postWithRetry(request, ordersPath, body, token, headers)
}

async function postRaw(
  request: APIRequestContext,
  token: string,
  body: string,
  contentType: string,
): Promise<ApiResult> {
  return postWithRetry(request, ordersPath, body, token, {
    'Content-Type': contentType,
    'Idempotency-Key': uniqueKey('e-raw'),
  })
}

async function orderCount(request: APIRequestContext, token: string): Promise<number> {
  const result = await apiGet(request, orderListPath, token)
  expect(result.status).toBe(200)
  return (result.body as OrderPage).totalCount
}

async function getOrder(
  request: APIRequestContext,
  token: string,
  id: string,
): Promise<CreatedOrder> {
  const result = await apiGet(request, `${ordersPath}/${id}`, token)
  expect(result.status).toBe(200)
  return result.body as CreatedOrder
}

test.describe.configure({ timeout: 180_000 })
test.skip(({ browserName }) => browserName !== 'chromium', 'E uses one shared disposable hospital across E21-E25')

test.beforeAll(async ({ request, browserName }) => {
  test.setTimeout(120_000)

  if (browserName !== 'chromium') {
    return
  }

  const hospital = await login(
    request,
    requireEnv('PULSE_E2E_HOSPITAL_EMAIL'),
    requireEnv('PULSE_E2E_HOSPITAL_PASSWORD'),
  )
  hospitalToken = hospital.accessToken

  const noSite = await login(
    request,
    requireEnv('PULSE_E2E_HOSPITAL_NO_SITE_EMAIL'),
    requireEnv('PULSE_E2E_HOSPITAL_NO_SITE_PASSWORD'),
  )
  noSiteToken = noSite.accessToken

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

  const email = `e2e.e.create.${Date.now()}@pulse.local`
  const signup = await postWithRetry(request, '/api/v1/auth/signup', {
    hospitalName: 'E2E E Create Hospital',
    email,
    password: disposablePassword,
  })
  expect(signup.status).toBe(201)

  const secondHospital = await login(request, email, disposablePassword)
  secondHospitalToken = secondHospital.accessToken

  const savedSite = await apiPut(request, sitePath, {
    name: 'E2E E Second Site',
    address: '1 E Create Street',
    latitude: publicSites[0].latitude,
    longitude: publicSites[0].longitude,
  }, secondHospitalToken)
  expect(savedSite.status).toBe(201)
  secondHospitalSite = savedSite.body as SiteSummary
})

test('E01 create order requires authentication', async ({ request }) => {
  const result = await createOrder(request, '', validBody(), uniqueKey('e01'))
  expectError(result, 401, 'UNAUTHORIZED')
})

test('E02 rider cannot create an order', async ({ request }) => {
  const result = await createOrder(request, riderToken, validBody(), uniqueKey('e02'))
  expectError(result, 403, 'FORBIDDEN')
})

test('E03 create order without idempotency key is refused', async ({ request }) => {
  const result = await createOrder(request, hospitalToken, validBody(), null)
  expectError(result, 400, 'MISSING_IDEMPOTENCY_KEY')
})

test('E04 whitespace idempotency key is refused', async ({ request }) => {
  const result = await createOrder(request, hospitalToken, validBody(), '   ')
  expectError(result, 400, 'MISSING_IDEMPOTENCY_KEY')
})

test('E05 idempotency key over 128 characters is refused', async ({ request }) => {
  const result = await createOrder(request, hospitalToken, validBody(), 'k'.repeat(129))
  expectError(result, 400, 'IDEMPOTENCY_KEY_TOO_LONG')
})

test('E06 idempotency key at 128 characters is accepted', async ({ request }) => {
  const key = maxLengthKey()
  const first = await createOrder(request, hospitalToken, validBody(), key)
  const order = createdOrder(first)
  const replay = await createOrder(request, hospitalToken, validBody(), key)

  expect(replayedOrder(replay).id).toBe(order.id)
})

test('E07 create without pickup id is rejected', async ({ request }) => {
  const body = validBody()
  delete body.pickupSiteId
  const result = await createOrder(request, hospitalToken, body)
  expectValidation(result)
})

test('E08 create without dropoff id is rejected', async ({ request }) => {
  const body = validBody()
  delete body.dropoffSiteId
  const result = await createOrder(request, hospitalToken, body)
  expectValidation(result)
})

test('E09 create without priority is rejected', async ({ request }) => {
  const body = validBody()
  delete body.priority
  const result = await createOrder(request, hospitalToken, body)
  expectValidation(result)
})

test('E10 create without sample type is rejected', async ({ request }) => {
  const body = validBody()
  delete body.sampleType
  const result = await createOrder(request, hospitalToken, body)
  expectValidation(result)
})

test('E11 unknown priority string is rejected', async ({ request }) => {
  const result = await createOrder(request, hospitalToken, {
    ...validBody(),
    priority: 'emergency',
  })
  expectValidation(result)
})

test('E12 numeric priority is rejected', async ({ request }) => {
  const result = await createOrder(request, hospitalToken, {
    ...validBody(),
    priority: 2,
  })
  expectValidation(result)
})

test('E13 empty create body is rejected', async ({ request }) => {
  const result = await createOrder(request, hospitalToken, {})
  expectValidation(result)
})

test('E14 malformed JSON create body is rejected', async ({ request }) => {
  const before = await orderCount(request, hospitalToken)
  const result = await postRaw(request, hospitalToken, '{ bad json', 'application/json')
  const after = await orderCount(request, hospitalToken)

  expect(result.status).toBe(400)
  expect(after).toBe(before)
})

test('E15 wrong create content type is rejected', async ({ request }) => {
  const before = await orderCount(request, hospitalToken)
  const result = await postRaw(
    request,
    hospitalToken,
    JSON.stringify(validBody()),
    'text/plain',
  )
  const after = await orderCount(request, hospitalToken)

  expect([400, 415]).toContain(result.status)
  expect(after).toBe(before)
})

test('E16 oversized create body is rejected', async ({ request }) => {
  const before = await orderCount(request, hospitalToken)
  const oversized = `{ "filler": "${'a'.repeat(1_100_000)}" }`
  const result = await postRaw(request, hospitalToken, oversized, 'application/json')
  const after = await orderCount(request, hospitalToken)

  expect([400, 413]).toContain(result.status)
  expect(after).toBe(before)
})

test('E17 unknown pickup site is refused', async ({ request }) => {
  const result = await createOrder(
    request,
    hospitalToken,
    validBody(crypto.randomUUID(), hospitalSite.id),
  )
  expectError(result, 422, 'PICKUP_SITE_NOT_FOUND')
})

test('E18 unknown dropoff site is refused', async ({ request }) => {
  const result = await createOrder(
    request,
    hospitalToken,
    validBody(publicSites[0].id, crypto.randomUUID()),
  )
  expectError(result, 422, 'DROPOFF_SITE_NOT_FOUND')
})

test('E19 same pickup and dropoff is refused', async ({ request }) => {
  const result = await createOrder(
    request,
    hospitalToken,
    validBody(hospitalSite.id, hospitalSite.id),
  )
  expectError(result, 422, 'DELIVERY_SITES_IDENTICAL')
})

test('E20 hospital without a site cannot create', async ({ request }) => {
  const result = await createOrder(
    request,
    noSiteToken,
    validBody(publicSites[0].id, publicSites[1].id),
  )
  expectError(result, 422, 'HOSPITAL_SITE_REQUIRED')
})

test('E21 another hospital site cannot be used', async ({ request }) => {
  const result = await createOrder(
    request,
    hospitalToken,
    validBody(hospitalSite.id, secondHospitalSite.id),
  )
  expectError(result, 422, 'SITE_NOT_ALLOWED')
})

test('E22 replayed key with the same body returns the same order', async ({ request }) => {
  const body = validBody(publicSites[0].id, secondHospitalSite.id)
  const key = uniqueKey('e22')
  const before = await orderCount(request, secondHospitalToken)
  const first = await createOrder(request, secondHospitalToken, body, key)
  const order = createdOrder(first)
  const replay = await createOrder(request, secondHospitalToken, body, key)
  const after = await orderCount(request, secondHospitalToken)

  expect(replayedOrder(replay).id).toBe(order.id)
  expect(after).toBe(before + 1)
})

test('E23 reused key with a different body is refused', async ({ request }) => {
  const key = uniqueKey('e23')
  const before = await orderCount(request, secondHospitalToken)
  const first = await createOrder(
    request,
    secondHospitalToken,
    validBody(publicSites[0].id, secondHospitalSite.id),
    key,
  )
  const order = createdOrder(first)
  const conflict = await createOrder(request, secondHospitalToken, {
    ...validBody(publicSites[0].id, secondHospitalSite.id),
    priority: 'stat',
  }, key)
  const after = await orderCount(request, secondHospitalToken)

  expectError(conflict, 409, 'IDEMPOTENCY_KEY_REUSED')
  const original = await getOrder(request, secondHospitalToken, order.id)
  expect(original.priority).toBe('routine')
  expect(after).toBe(before + 1)
})

test('E24 two simultaneous requests with one key create one order', async ({ request }) => {
  const body = validBody(publicSites[0].id, secondHospitalSite.id)
  const key = uniqueKey('e24')
  const before = await orderCount(request, secondHospitalToken)

  const [first, second] = await Promise.all([
    createOrder(request, secondHospitalToken, body, key),
    createOrder(request, secondHospitalToken, body, key),
  ])

  expect([200, 201]).toContain(first.status)
  expect([200, 201]).toContain(second.status)
  const order = first.body as CreatedOrder
  expect((second.body as CreatedOrder).id).toBe(order.id)

  const after = await orderCount(request, secondHospitalToken)
  expect(after).toBe(before + 1)

  adminToken = await accessTokenForRole(request, 'admin')
  const events = await apiGet(
    request,
    `/api/v1/admin/orders/${order.id}/events?limit=100`,
    adminToken,
  )
  expect(events.status).toBe(200)
  expect((events.body as EventPage).items).toHaveLength(1)
})

test('E25 same key is isolated by hospital', async ({ request }) => {
  const key = uniqueKey('e25')
  const hospitalBefore = await orderCount(request, hospitalToken)
  const secondBefore = await orderCount(request, secondHospitalToken)

  const hospitalResult = await createOrder(
    request,
    hospitalToken,
    validBody(publicSites[0].id, hospitalSite.id),
    key,
  )
  const secondResult = await createOrder(
    request,
    secondHospitalToken,
    validBody(publicSites[0].id, secondHospitalSite.id),
    key,
  )

  const hospitalOrder = createdOrder(hospitalResult)
  const secondOrder = createdOrder(secondResult)
  const hospitalAfter = await orderCount(request, hospitalToken)
  const secondAfter = await orderCount(request, secondHospitalToken)

  expect(hospitalOrder.id).not.toBe(secondOrder.id)
  expect(hospitalAfter).toBe(hospitalBefore + 1)
  expect(secondAfter).toBe(secondBefore + 1)
})
