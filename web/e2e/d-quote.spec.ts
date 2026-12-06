import { expect, test } from '@playwright/test'
import type { APIRequestContext } from '@playwright/test'
import { apiGet, apiPut, login, postWithRetry, requireEnv } from './support/api'
import type { ApiResult, LoginTokens } from './support/api'
import { installTokens } from './support/auth'

const sitePath = '/api/v1/hospitals/me/site'
const publicSitesPath = '/api/v1/sites/public?page=1&pageSize=20'
const ordersPath = '/api/v1/orders?page=1&pageSize=1'
const disposablePassword = 'Valid!Password1'
const feePerKmNgn = 250

type Priority = 'routine' | 'urgent' | 'stat'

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

interface PriorityQuote {
  priority: Priority
  multiplier: number
  price: number
  deadlineMinutes: number
}

interface QuoteResponse {
  distanceKm: number
  baseFeeNgn: number
  distanceFeeNgn: number
  options: PriorityQuote[]
}

interface OrderPage {
  totalCount: number
}

let hospitalToken: string
let hospitalTokens: LoginTokens
let noSiteToken: string
let noSiteTokens: LoginTokens
let riderToken: string
let hospitalSite: SiteSummary
let publicSites: SiteSummary[]
let secondHospitalToken: string
let secondHospitalSite: SiteSummary

function expectError(result: ApiResult, status: number, code: string): void {
  expect(result.status).toBe(status)
  expect(result.body).toEqual(expect.objectContaining({ code }))
}

function quotePath(pickupSiteId?: string, dropoffSiteId?: string): string {
  const query = new URLSearchParams()

  if (pickupSiteId) {
    query.set('pickupSiteId', pickupSiteId)
  }

  if (dropoffSiteId) {
    query.set('dropoffSiteId', dropoffSiteId)
  }

  const suffix = query.toString()
  return `/api/v1/orders/quote${suffix ? `?${suffix}` : ''}`
}

function roundMoney(value: number): number {
  return Math.round(value * 100) / 100
}

function quoteOption(quote: QuoteResponse, priority: Priority): PriorityQuote {
  const option = quote.options.find((item) => item.priority === priority)

  if (!option) {
    throw new Error(`Missing ${priority} quote option.`)
  }

  return option
}

async function getHospitalQuote(request: APIRequestContext): Promise<QuoteResponse> {
  const result = await apiGet(request, quotePath(publicSites[0].id, hospitalSite.id), hospitalToken)
  expect(result.status).toBe(200)
  return result.body as QuoteResponse
}

async function orderCount(request: APIRequestContext): Promise<number> {
  const result = await apiGet(request, ordersPath, hospitalToken)
  expect(result.status).toBe(200)
  return (result.body as OrderPage).totalCount
}

test.describe.configure({ timeout: 120_000 })
test.skip(({ browserName }) => browserName !== 'chromium', 'D uses one shared disposable hospital for quote ownership')

test.beforeAll(async ({ request, browserName }) => {
  if (browserName !== 'chromium') {
    return
  }

  hospitalTokens = await login(
    request,
    requireEnv('PULSE_E2E_HOSPITAL_EMAIL'),
    requireEnv('PULSE_E2E_HOSPITAL_PASSWORD'),
  )
  hospitalToken = hospitalTokens.accessToken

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

  const hospitalSiteResult = await apiGet(request, sitePath, hospitalToken)
  expect(hospitalSiteResult.status).toBe(200)
  hospitalSite = hospitalSiteResult.body as SiteSummary

  const publicSitesResult = await apiGet(request, publicSitesPath, hospitalToken)
  expect(publicSitesResult.status).toBe(200)
  const publicPage = publicSitesResult.body as SitePage
  expect(publicPage.items.length).toBeGreaterThanOrEqual(2)
  publicSites = publicPage.items

  const email = `e2e.d.quote.${Date.now()}@pulse.local`
  const signup = await postWithRetry(request, '/api/v1/auth/signup', {
    hospitalName: 'E2E D Quote Hospital',
    email,
    password: disposablePassword,
  })
  expect(signup.status).toBe(201)

  const secondHospital = await login(request, email, disposablePassword)
  secondHospitalToken = secondHospital.accessToken

  const savedSite = await apiPut(request, sitePath, {
    name: 'E2E D Second Site',
    address: '1 D Quote Street',
    latitude: publicSites[0].latitude,
    longitude: publicSites[0].longitude,
  }, secondHospitalToken)
  expect(savedSite.status).toBe(201)
  secondHospitalSite = savedSite.body as SiteSummary
})

test('D01 quote requires authentication', async ({ request }) => {
  const result = await apiGet(request, quotePath(publicSites[0].id, hospitalSite.id))
  expectError(result, 401, 'UNAUTHORIZED')
})

test('D02 rider cannot request a quote', async ({ request }) => {
  const result = await apiGet(request, quotePath(publicSites[0].id, hospitalSite.id), riderToken)
  expectError(result, 403, 'FORBIDDEN')
})

test('D03 quote without pickup id is rejected', async ({ request }) => {
  const result = await apiGet(request, quotePath(undefined, hospitalSite.id), hospitalToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('D04 quote without dropoff id is rejected', async ({ request }) => {
  const result = await apiGet(request, quotePath(publicSites[0].id), hospitalToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('D05 quote with a malformed site id is rejected', async ({ request }) => {
  const result = await apiGet(request, quotePath('abc', hospitalSite.id), hospitalToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('D06 quote with the same pickup and dropoff is refused', async ({ request }) => {
  const result = await apiGet(request, quotePath(hospitalSite.id, hospitalSite.id), hospitalToken)
  expectError(result, 422, 'DELIVERY_SITES_IDENTICAL')
})

test('D07 quote with an unknown pickup site is refused', async ({ request }) => {
  const result = await apiGet(request, quotePath(crypto.randomUUID(), hospitalSite.id), hospitalToken)
  expectError(result, 422, 'PICKUP_SITE_NOT_FOUND')
})

test('D08 quote with an unknown dropoff site is refused', async ({ request }) => {
  const result = await apiGet(request, quotePath(publicSites[0].id, crypto.randomUUID()), hospitalToken)
  expectError(result, 422, 'DROPOFF_SITE_NOT_FOUND')
})

test('D09 hospital without a site cannot quote', async ({ request }) => {
  const result = await apiGet(request, quotePath(publicSites[0].id, publicSites[1].id), noSiteToken)
  expectError(result, 422, 'HOSPITAL_SITE_REQUIRED')
})

test('D10 quote with neither side owned by the hospital is refused', async ({ request }) => {
  const result = await apiGet(request, quotePath(publicSites[0].id, publicSites[1].id), hospitalToken)
  expectError(result, 422, 'HOSPITAL_SITE_REQUIRED')
})

test('D11 quote using another hospital site is refused', async ({ request }) => {
  const result = await apiGet(request, quotePath(hospitalSite.id, secondHospitalSite.id), hospitalToken)
  expectError(result, 422, 'SITE_NOT_ALLOWED')
})

test('D12 quote returns all three priorities', async ({ request }) => {
  const quote = await getHospitalQuote(request)

  expect(quote.options.map((option) => option.priority)).toEqual(['routine', 'urgent', 'stat'])
  expect(quote.options.map((option) => option.multiplier)).toEqual([1, 1.5, 2])
  expect(quote.options[0].price).toBeLessThan(quote.options[1].price)
  expect(quote.options[1].price).toBeLessThan(quote.options[2].price)
})

test('D13 routine price uses the routine multiplier', async ({ request }) => {
  const quote = await getHospitalQuote(request)
  const routine = quoteOption(quote, 'routine')
  const expected = roundMoney((quote.baseFeeNgn + feePerKmNgn * quote.distanceKm) * 1.0)

  expect(routine.price).toBe(expected)
})

test('D14 urgent price uses the urgent multiplier', async ({ request }) => {
  const quote = await getHospitalQuote(request)
  const urgent = quoteOption(quote, 'urgent')
  const expected = roundMoney((quote.baseFeeNgn + feePerKmNgn * quote.distanceKm) * 1.5)

  expect(urgent.price).toBe(expected)
})

test('D15 stat price uses the stat multiplier', async ({ request }) => {
  const quote = await getHospitalQuote(request)
  const stat = quoteOption(quote, 'stat')
  const expected = roundMoney((quote.baseFeeNgn + feePerKmNgn * quote.distanceKm) * 2.0)

  expect(stat.price).toBe(expected)
})

test('D16 quote deadlines match priority', async ({ request }) => {
  const quote = await getHospitalQuote(request)

  expect(quoteOption(quote, 'routine').deadlineMinutes).toBe(1440)
  expect(quoteOption(quote, 'urgent').deadlineMinutes).toBe(240)
  expect(quoteOption(quote, 'stat').deadlineMinutes).toBe(90)
})

test('D17 two different sites at the same point charge base fee only', async ({ request }) => {
  const result = await apiGet(
    request,
    quotePath(publicSites[0].id, secondHospitalSite.id),
    secondHospitalToken,
  )
  expect(result.status).toBe(200)

  const quote = result.body as QuoteResponse
  expect(quote.distanceKm).toBe(0)
  expect(quote.distanceFeeNgn).toBe(0)
  expect(quoteOption(quote, 'routine').price).toBe(roundMoney(quote.baseFeeNgn * 1.0))
  expect(quoteOption(quote, 'urgent').price).toBe(roundMoney(quote.baseFeeNgn * 1.5))
  expect(quoteOption(quote, 'stat').price).toBe(roundMoney(quote.baseFeeNgn * 2.0))
})

test('D18 quote does not create an order', async ({ request }) => {
  const before = await orderCount(request)
  const quote = await getHospitalQuote(request)
  expect(quote.options).toHaveLength(3)
  const after = await orderCount(request)

  expect(after).toBe(before)
})

test('D19 quote failure shows retry in the browser', async ({ page }) => {
  let quoteCalls = 0

  await installTokens(page, hospitalTokens)
  await page.route('**/api/v1/orders/quote**', async (route) => {
    quoteCalls += 1
    await route.fulfill({
      status: 503,
      contentType: 'application/json',
      body: JSON.stringify({
        code: 'QUOTE_UNAVAILABLE',
        message: 'Quote unavailable.',
      }),
    })
  })

  await page.goto('/app/orders/new')
  await expect(page.locator('#publicSite option').nth(1)).toBeAttached()
  await page.locator('#publicSite').selectOption(publicSites[0].id)

  await expect(page.getByText('Could not check prices')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Try again' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Create order' })).toBeDisabled()
  expect(quoteCalls).toBeGreaterThan(0)
})

test('D20 new order page without a site shows the add-site action', async ({ page }) => {
  await installTokens(page, noSiteTokens)
  await page.goto('/app/orders/new')

  await expect(page.getByText('No saved site')).toBeVisible()
  await expect(page.getByRole('link', { name: 'Add site' })).toBeVisible()
  await expect(page.locator('form')).toHaveCount(0)
})
