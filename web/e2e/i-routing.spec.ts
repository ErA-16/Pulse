import { createServer } from 'node:http'
import type { IncomingMessage, Server, ServerResponse } from 'node:http'
import { expect, test } from '@playwright/test'
import type { APIRequestContext } from '@playwright/test'
import { accessTokenForRole, apiGet } from './support/api'
import type { ApiResult } from './support/api'
import { installSession } from './support/auth'

const routesPath = '/api/v1/routes/driving'
const upstreamPort = 5280
const upstreamUrl = `http://127.0.0.1:${upstreamPort}`
const browserHospitalId = '00000000-0000-0000-0000-000000000001'
const upstreamSecret = 'UPSTREAM_SECRET_BODY'

type UpstreamMode = 'ok' | 'reject' | 'timeout' | 'invalid-json' | 'one-point' | 'negative-distance'
type RouteParams = 'fromLatitude' | 'fromLongitude' | 'toLatitude' | 'toLongitude'

let hospitalToken = ''
let riderToken = ''
let upstreamMode: UpstreamMode = 'ok'
let upstreamServer: Server | null = null

function expectError(result: ApiResult, status: number, code: string): void {
  expect(result.status).toBe(status)
  expect(result.body).toEqual(expect.objectContaining({ code }))
}

function routePath(overrides: Partial<Record<RouteParams, string | number | undefined>> = {}): string {
  const values: Record<RouteParams, string | number | undefined> = {
    fromLatitude: 6.5,
    fromLongitude: 3.4,
    toLatitude: 6.6,
    toLongitude: 3.5,
    ...overrides,
  }
  const query = new URLSearchParams()

  for (const [key, value] of Object.entries(values)) {
    if (value !== undefined) {
      query.set(key, String(value))
    }
  }

  return `${routesPath}?${query.toString()}`
}

function validUpstreamRoute() {
  return {
    features: [
      {
        geometry: {
          coordinates: [
            [3.4, 6.5],
            [3.5, 6.6],
          ],
        },
        properties: {
          summary: {
            distance: 1000,
            duration: 60,
          },
        },
      },
    ],
  }
}

async function readJson(request: IncomingMessage): Promise<unknown> {
  const chunks: Buffer[] = []

  for await (const chunk of request) {
    chunks.push(chunk as Buffer)
  }

  return JSON.parse(Buffer.concat(chunks).toString('utf8')) as unknown
}

async function handleUpstream(request: IncomingMessage, response: ServerResponse): Promise<void> {
  if (request.method === 'POST' && request.url === '/__mode') {
    const body = await readJson(request) as { mode?: UpstreamMode }
    upstreamMode = body.mode ?? 'ok'
    response.writeHead(204).end()
    return
  }

  if (request.method !== 'POST' || request.url !== '/openrouteservice/v2/directions/driving-car/geojson') {
    response.writeHead(404).end()
    return
  }

  switch (upstreamMode) {
    case 'ok':
      response.writeHead(200, { 'Content-Type': 'application/json' }).end(JSON.stringify(validUpstreamRoute()))
      return
    case 'reject':
      response.writeHead(401, { 'Content-Type': 'application/json' }).end(JSON.stringify({ error: upstreamSecret }))
      return
    case 'timeout':
      setTimeout(() => {
        if (!response.writableEnded && !response.destroyed) {
          response.writeHead(200, { 'Content-Type': 'application/json' }).end(JSON.stringify(validUpstreamRoute()))
        }
      }, 2000)
      return
    case 'invalid-json':
      response.writeHead(200, { 'Content-Type': 'application/json' }).end('{not-json')
      return
    case 'one-point':
      response.writeHead(200, { 'Content-Type': 'application/json' }).end(JSON.stringify({
        features: [
          {
            geometry: { coordinates: [[3.4, 6.5]] },
            properties: { summary: { distance: 1000, duration: 60 } },
          },
        ],
      }))
      return
    case 'negative-distance':
      response.writeHead(200, { 'Content-Type': 'application/json' }).end(JSON.stringify({
        features: [
          {
            geometry: { coordinates: [[3.4, 6.5], [3.5, 6.6]] },
            properties: { summary: { distance: -1, duration: 60 } },
          },
        ],
      }))
      return
  }
}

async function setUpstreamMode(request: APIRequestContext, mode: UpstreamMode): Promise<void> {
  const response = await request.post(`${upstreamUrl}/__mode`, { data: { mode } })
  expect(response.status()).toBe(204)
}

function mockOrder(id: string) {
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
      latitude: 6.6,
      longitude: 3.5,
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

test.describe.configure({ timeout: 120_000 })
test.skip(({ browserName }) => browserName !== 'chromium', 'I uses one local fake routing server across cases')

test.beforeAll(async ({ request }) => {
  hospitalToken = await accessTokenForRole(request, 'hospital')
  riderToken = await accessTokenForRole(request, 'rider')

  upstreamServer = createServer((incoming, outgoing) => {
    void handleUpstream(incoming, outgoing)
  })

  await new Promise<void>((resolve, reject) => {
    upstreamServer?.once('error', reject)
    upstreamServer?.listen(upstreamPort, '127.0.0.1', () => resolve())
  })
})

test.afterAll(async () => {
  const server = upstreamServer
  upstreamServer = null

  if (!server) {
    return
  }

  server.closeAllConnections()
  await new Promise<void>((resolve, reject) => {
    server.close((error) => {
      if (error) {
        reject(error)
      } else {
        resolve()
      }
    })
  })
})

test('I01 route lookup requires authentication', async ({ request }) => {
  const result = await apiGet(request, routePath())
  expectError(result, 401, 'UNAUTHORIZED')
})

test('I02 rider cannot request a driving route', async ({ request }) => {
  const result = await apiGet(request, routePath(), riderToken)
  expectError(result, 403, 'FORBIDDEN')
})

test('I03 route lookup without a query value is rejected', async ({ request }) => {
  const result = await apiGet(request, routePath({ fromLatitude: undefined }), hospitalToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('I04 route latitude above 90 is rejected', async ({ request }) => {
  const result = await apiGet(request, routePath({ fromLatitude: 90.1 }), hospitalToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('I05 route latitude below -90 is rejected', async ({ request }) => {
  const result = await apiGet(request, routePath({ toLatitude: -90.1 }), hospitalToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('I06 route longitude above 180 is rejected', async ({ request }) => {
  const result = await apiGet(request, routePath({ fromLongitude: 180.1 }), hospitalToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('I07 route longitude below -180 is rejected', async ({ request }) => {
  const result = await apiGet(request, routePath({ toLongitude: -180.1 }), hospitalToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('I08 non-numeric route coordinate is rejected', async ({ request }) => {
  const result = await apiGet(request, routePath({ fromLatitude: 'abc' }), hospitalToken)
  expectError(result, 400, 'VALIDATION_FAILED')
})

test('I10 upstream rejecting the key is unavailable', async ({ request }) => {
  await setUpstreamMode(request, 'reject')
  const result = await apiGet(request, routePath(), hospitalToken)
  expectError(result, 503, 'ROUTE_UNAVAILABLE')
  expect(JSON.stringify(result.body)).not.toContain(upstreamSecret)
})

test('I11 upstream timeout is unavailable', async ({ request }) => {
  await setUpstreamMode(request, 'timeout')
  const result = await apiGet(request, routePath(), hospitalToken)
  expectError(result, 503, 'ROUTE_UNAVAILABLE')
})

test('I12 upstream invalid JSON is unavailable', async ({ request }) => {
  await setUpstreamMode(request, 'invalid-json')
  const result = await apiGet(request, routePath(), hospitalToken)
  expectError(result, 503, 'ROUTE_UNAVAILABLE')
})

test('I13 upstream route with one point is unavailable', async ({ request }) => {
  await setUpstreamMode(request, 'one-point')
  const result = await apiGet(request, routePath(), hospitalToken)
  expectError(result, 503, 'ROUTE_UNAVAILABLE')
})

test('I14 upstream negative distance is unavailable', async ({ request }) => {
  await setUpstreamMode(request, 'negative-distance')
  const result = await apiGet(request, routePath(), hospitalToken)
  expectError(result, 503, 'ROUTE_UNAVAILABLE')
})

test('I15 map falls back to a straight line when road routing fails', async ({ page }) => {
  const id = crypto.randomUUID()
  const detailPattern = new RegExp(`/api/v1/orders/${id}(?:/tracking)?$`)
  const routePattern = /\/api\/v1\/routes\/driving(?:\?.*)?$/

  await installSession(page, { role: 'hospital', hospitalId: browserHospitalId })
  await page.route(detailPattern, async (route) => {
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
      body: JSON.stringify(mockOrder(id)),
    })
  })
  await page.route(routePattern, async (route) => {
    await route.fulfill({
      status: 503,
      contentType: 'application/json',
      body: JSON.stringify({
        code: 'ROUTE_UNAVAILABLE',
        message: 'Road routing is unavailable. Showing a direct line instead.',
      }),
    })
  })

  await page.goto(`/app/orders/${id}`)

  await expect(page.getByText('Direct distance')).toBeVisible()
  await expect(page.getByText('Road route unavailable; showing a direct line.')).toBeVisible()
  await expect(page.getByText('Map data © OpenStreetMap contributors.')).toBeVisible()

  const bodyText = await page.locator('body').innerText()
  expect(bodyText.toLowerCase()).not.toContain('stack trace')
})
