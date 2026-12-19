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
import { installSession } from './support/auth'

const notificationsPath = '/api/v1/notifications'
const ordersPath = '/api/v1/orders'
const sitePath = '/api/v1/hospitals/me/site'
const publicSitesPath = '/api/v1/sites/public?page=1&pageSize=20'
const disposablePassword = 'Valid!Password1'
const browserHospitalId = '00000000-0000-0000-0000-000000000001'
const hospitalNotificationCount = 2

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
}

interface NotificationResponse {
  id: string
  title: string
  body: string
  orderId: string | null
  offerId: string | null
  isRead: boolean
  createdAt: string
  readAt: string | null
}

interface NotificationPage {
  items: NotificationResponse[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
  unreadCount: number
}

interface RiderSignupResponse {
  id: string
}

interface AdminRiderResponse {
  approvalStatus: string
}

let hospitalToken: string
let adminToken: string
let riderToken: string
let publicSites: SiteSummary[]
let hospitalSite: SiteSummary
let hospitalNotificationIds: string[] = []
let riderNotificationId = ''
const hospitalOrderIds: string[] = []

function uniqueKey(prefix = 'h'): string {
  return `${prefix}-${crypto.randomUUID()}`
}

function expectError(result: ApiResult, status: number, code: string): void {
  expect(result.status).toBe(status)
  expect(result.body).toEqual(expect.objectContaining({ code }))
}

async function wait(ms: number): Promise<void> {
  await new Promise((resolve) => setTimeout(resolve, ms))
}

function notificationsGetPath(params: Record<string, string | number>): string {
  const query = new URLSearchParams()

  for (const [key, value] of Object.entries(params)) {
    query.set(key, String(value))
  }

  return `${notificationsPath}?${query.toString()}`
}

async function listNotifications(
  request: APIRequestContext,
  token: string,
  params: Record<string, string | number> = {},
): Promise<NotificationPage> {
  const result = await apiGet(
    request,
    notificationsGetPath({ page: 1, pageSize: 100, ...params }),
    token,
  )
  expect(result.status).toBe(200)
  return result.body as NotificationPage
}

async function markRead(
  request: APIRequestContext,
  token: string,
  id: string,
): Promise<ApiResult> {
  return postWithRetry(request, `${notificationsPath}/${id}/read`, undefined, token)
}

async function markAllRead(
  request: APIRequestContext,
  token: string,
): Promise<ApiResult> {
  return postWithRetry(request, `${notificationsPath}/read-all`, undefined, token)
}

async function createDisposableHospital(request: APIRequestContext): Promise<string> {
  const email = `e2e.h.notifications.${Date.now()}@pulse.local`
  const signup = await postWithRetry(request, '/api/v1/auth/signup', {
    hospitalName: 'E2E H Notifications Hospital',
    email,
    password: disposablePassword,
  })
  expect(signup.status).toBe(201)

  const token = (await login(request, email, disposablePassword)).accessToken
  const site = await apiPut(request, sitePath, {
    name: 'E2E H Notifications Site',
    address: '1 H Notifications Street',
    latitude: publicSites[0].latitude,
    longitude: publicSites[0].longitude,
  }, token)
  expect(site.status).toBe(201)

  return token
}

async function createCanceledOrder(request: APIRequestContext): Promise<string> {
  const created = await postWithRetry(request, ordersPath, {
    pickupSiteId: publicSites[0].id,
    dropoffSiteId: hospitalSite.id,
    priority: 'routine',
    sampleType: 'blood',
  }, hospitalToken, { 'Idempotency-Key': uniqueKey() })
  expect(created.status).toBe(201)
  const orderId = (created.body as CreatedOrder).id

  const canceled = await postWithRetry(
    request,
    `${ordersPath}/${orderId}/cancel`,
    undefined,
    hospitalToken,
  )
  expect(canceled.status).toBe(200)
  return orderId
}

async function waitForHospitalNotifications(request: APIRequestContext): Promise<void> {
  const deadline = Date.now() + 60_000

  while (Date.now() < deadline) {
    const page = await listNotifications(request, hospitalToken)
    if (page.items.length >= hospitalNotificationCount) {
      hospitalNotificationIds = page.items.map((item) => item.id)
      return
    }

    await wait(1_000)
  }

  throw new Error('Hospital notifications were not created within 60 seconds.')
}

async function createDisposableRider(request: APIRequestContext): Promise<void> {
  const stamp = Date.now()
  const email = `e2e.h.rider.${stamp}@pulse.local`
  const phoneNumber = `+2348${String(stamp).slice(-6)}${String(Math.floor(Math.random() * 1000)).padStart(3, '0')}`
  const signup = await postWithRetry(request, '/api/v1/auth/rider-signup', {
    displayName: 'E2E H Rider',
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

async function waitForRiderNotification(request: APIRequestContext): Promise<void> {
  const deadline = Date.now() + 60_000

  while (Date.now() < deadline) {
    const page = await listNotifications(request, riderToken)
    const approved = page.items.find((item) => item.title === 'Rider approved')
    if (approved) {
      riderNotificationId = approved.id
      return
    }

    await wait(1_000)
  }

  throw new Error('Rider approval notification was not created within 60 seconds.')
}

function newestFirst(a: NotificationResponse, b: NotificationResponse): number {
  const byCreatedAt = Date.parse(b.createdAt) - Date.parse(a.createdAt)
  return byCreatedAt === 0 ? b.id.localeCompare(a.id) : byCreatedAt
}

function mockNotification(id: string, isRead = false): NotificationResponse {
  const now = new Date().toISOString()

  return {
    id,
    title: 'E2E notification',
    body: 'A test notification.',
    orderId: null,
    offerId: null,
    isRead,
    createdAt: now,
    readAt: isRead ? now : null,
  }
}

function mockNotificationPage(items: NotificationResponse[]): NotificationPage {
  return {
    items,
    page: 1,
    pageSize: 20,
    totalCount: items.length,
    totalPages: items.length === 0 ? 0 : 1,
    unreadCount: items.filter((item) => !item.isRead).length,
  }
}

test.describe.configure({ timeout: 240_000 })
test.skip(({ browserName }) => browserName !== 'chromium', 'H uses one disposable hospital and rider across cases')

test.beforeAll(async ({ request }) => {
  test.setTimeout(180_000)

  adminToken = await accessTokenForRole(request, 'admin')
  const existingHospitalToken = await accessTokenForRole(request, 'hospital')

  const publicSitesResult = await apiGet(request, publicSitesPath, existingHospitalToken)
  expect(publicSitesResult.status).toBe(200)
  publicSites = (publicSitesResult.body as SitePage).items
  expect(publicSites.length).toBeGreaterThan(0)

  hospitalToken = await createDisposableHospital(request)
  const siteResult = await apiGet(request, sitePath, hospitalToken)
  expect(siteResult.status).toBe(200)
  hospitalSite = siteResult.body as SiteSummary

  hospitalOrderIds.push(await createCanceledOrder(request))
  hospitalOrderIds.push(await createCanceledOrder(request))
  await waitForHospitalNotifications(request)

  await createDisposableRider(request)
  await waitForRiderNotification(request)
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
    for (const orderId of hospitalOrderIds) {
      const result = await postWithRetry(
        request,
        `${ordersPath}/${orderId}/cancel`,
        undefined,
        hospitalToken,
      )
      expect([200, 404, 409]).toContain(result.status)
    }
  }
})

test('H01 notification list requires authentication', async ({ request }) => {
  const result = await apiGet(request, notificationsPath)
  expectError(result, 401, 'UNAUTHORIZED')
})

test('H02 admin cannot use hospital notifications', async ({ request }) => {
  const result = await apiGet(request, notificationsPath, adminToken)
  expectError(result, 403, 'FORBIDDEN')
})

test('H04 notification page below 1 is rejected', async ({ request }) => {
  const result = await apiGet(request, notificationsGetPath({ page: 0 }), hospitalToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('H05 notification page size above 100 is rejected', async ({ request }) => {
  const result = await apiGet(request, notificationsGetPath({ pageSize: 101 }), hospitalToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('H06 notification page beyond range is empty', async ({ request }) => {
  const result = await apiGet(
    request,
    notificationsGetPath({ page: 999999, pageSize: 100 }),
    hospitalToken,
  )
  expect(result.status).toBe(200)

  const page = result.body as NotificationPage
  expect(page.items).toHaveLength(0)
  expect(page.totalCount).toBe(hospitalNotificationCount)
  expect(page.unreadCount).toBe(hospitalNotificationCount)
})

test('H07 unread-only hides read notifications', async ({ request }) => {
  const marked = await markRead(request, hospitalToken, hospitalNotificationIds[0])
  expect(marked.status).toBe(204)

  const page = await listNotifications(request, hospitalToken, { unreadOnly: 'true' })
  expect(page.items.map((item) => item.id)).toEqual([hospitalNotificationIds[1]])
  expect(page.unreadCount).toBe(1)
})

test('H08 notifications use stable newest-first order', async ({ request }) => {
  const first = await listNotifications(request, hospitalToken, { page: 1, pageSize: 1 })
  const second = await listNotifications(request, hospitalToken, { page: 2, pageSize: 1 })

  expect(first.items).toHaveLength(1)
  expect(second.items).toHaveLength(1)
  expect(second.items[0].id).not.toBe(first.items[0].id)

  const expected = [...first.items, ...second.items].sort(newestFirst)
  expect([...first.items, ...second.items]).toEqual(expected)
})

test('H09 marking an unknown notification read is not found', async ({ request }) => {
  const result = await markRead(request, hospitalToken, crypto.randomUUID())
  expectError(result, 404, 'NOTIFICATION_NOT_FOUND')
})

test('H10 marking another recipient notification read is not found', async ({ request }) => {
  const before = await listNotifications(request, riderToken)
  expect(before.items.map((item) => item.id)).toContain(riderNotificationId)
  expect(before.items.find((item) => item.id === riderNotificationId)?.isRead).toBe(false)

  const result = await markRead(request, hospitalToken, riderNotificationId)
  expectError(result, 404, 'NOTIFICATION_NOT_FOUND')

  const after = await listNotifications(request, riderToken)
  expect(after.items.find((item) => item.id === riderNotificationId)?.isRead).toBe(false)
})

test('H11 marking an already-read notification is idempotent', async ({ request }) => {
  const before = await listNotifications(request, hospitalToken)
  const first = await markRead(request, hospitalToken, hospitalNotificationIds[0])
  const second = await markRead(request, hospitalToken, hospitalNotificationIds[0])
  const after = await listNotifications(request, hospitalToken)

  expect(first.status).toBe(204)
  expect(second.status).toBe(204)
  expect(after.unreadCount).toBe(before.unreadCount)
})

test('H12 mark-all-read does not touch another recipient', async ({ request }) => {
  const riderBefore = await listNotifications(request, riderToken)

  const result = await markAllRead(request, hospitalToken)
  expect(result.status).toBe(204)

  const hospitalAfter = await listNotifications(request, hospitalToken)
  const riderAfter = await listNotifications(request, riderToken)
  expect(hospitalAfter.unreadCount).toBe(0)
  expect(riderAfter.unreadCount).toBe(riderBefore.unreadCount)
})

test('H13 mark-all-read is idempotent', async ({ request }) => {
  const first = await markAllRead(request, hospitalToken)
  const second = await markAllRead(request, hospitalToken)

  expect(first.status).toBe(204)
  expect(second.status).toBe(204)
})

test('H14 browser shows notification load failure safely', async ({ page }) => {
  await installSession(page, { role: 'hospital', hospitalId: browserHospitalId })
  await page.route(/\/api\/v1\/notifications(?:\?.*)?$/, async (route) => {
    await route.fulfill({
      status: 500,
      contentType: 'application/json',
      body: JSON.stringify({
        code: 'REQUEST_FAILED',
        message: 'We could not complete that. Please try again.',
      }),
    })
  })

  await page.goto('/app/notifications')

  await expect(page.getByText('Could not load notifications')).toBeVisible()
  const bodyText = await page.locator('body').innerText()
  expect(bodyText.toLowerCase()).not.toContain('stack trace')
})

test('H15 browser keeps the list when marking one read fails', async ({ page }) => {
  const id = crypto.randomUUID()
  const readPattern = new RegExp(`/api/v1/notifications/${id}/read$`)

  await installSession(page, { role: 'hospital', hospitalId: browserHospitalId })
  await page.route(/\/api\/v1\/notifications(?:\?.*)?$/, async (route) => {
    const url = new URL(route.request().url())
    const isShellPoll = url.searchParams.get('pageSize') === '3' && url.searchParams.get('unreadOnly') === 'true'
    const items = isShellPoll ? [] : [mockNotification(id)]

    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(mockNotificationPage(items)),
    })
  })
  await page.route(readPattern, async (route) => {
    await route.fulfill({
      status: 500,
      contentType: 'application/json',
      body: JSON.stringify({
        code: 'REQUEST_FAILED',
        message: 'We could not complete that. Please try again.',
      }),
    })
  })

  await page.goto('/app/notifications')
  await expect(page.getByRole('button', { name: 'Mark read' })).toBeVisible()

  await page.getByRole('button', { name: 'Mark read' }).click()

  await expect(page.getByText('Could not update notifications')).toBeVisible()
  await expect(page.getByText('E2E notification')).toBeVisible()
})

test('H16 existing unread notifications do not pop up again after refresh', async ({ page }) => {
  const oldNotification: NotificationResponse = {
    ...mockNotification(crypto.randomUUID()),
    title: 'Old unread notification',
  }
  const newNotification: NotificationResponse = {
    ...mockNotification(crypto.randomUUID()),
    title: 'New unread notification',
  }
  let shellNotifications: NotificationResponse[] = [oldNotification]

  await installSession(page, { role: 'hospital', hospitalId: browserHospitalId })
  await page.route(/\/api\/v1\/notifications(?:\?.*)?$/, async (route) => {
    const url = new URL(route.request().url())
    const isShellPoll =
      url.searchParams.get('pageSize') === '3' && url.searchParams.get('unreadOnly') === 'true'

    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(mockNotificationPage(isShellPoll ? shellNotifications : [])),
    })
  })

  const shellPoll = () =>
    page.waitForResponse((response) => {
      const url = new URL(response.url())
      return (
        url.pathname === '/api/v1/notifications' &&
        url.searchParams.get('pageSize') === '3' &&
        url.searchParams.get('unreadOnly') === 'true'
      )
    })

  const firstPoll = shellPoll()
  await page.goto('/app/notifications')
  await firstPoll
  await expect(page.getByText('Old unread notification')).toHaveCount(0)

  shellNotifications = [newNotification, oldNotification]
  await expect(page.getByText('New unread notification')).toBeVisible()
  await expect(page.getByText('Old unread notification')).toHaveCount(0)

  const reloadPoll = shellPoll()
  await page.reload()
  await reloadPoll
  await expect(page.getByText('Old unread notification')).toHaveCount(0)
  await expect(page.getByText('New unread notification')).toHaveCount(0)
})
