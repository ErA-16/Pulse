import { expect, test } from '@playwright/test'
import { accessTokenForRole, apiGet } from './support/api'
import { clearSession, installSession, readStoredTokens } from './support/auth'

const hospitalHospitalId = '11111111-1111-4111-8111-111111111111'
const hospitalEmail = process.env.PULSE_E2E_HOSPITAL_EMAIL ?? ''
const hospitalPassword = process.env.PULSE_E2E_HOSPITAL_PASSWORD ?? ''

test.describe('A - Access, session, and roles', () => {
  test('A01 anonymous deep link redirects to sign-in and returns there after login', async ({ page }) => {
    await clearSession(page)
    await page.goto('/app/site', { waitUntil: 'domcontentloaded' })

    await expect(page).toHaveURL(/\/signin$/)
    await expect(page.getByRole('heading', { name: 'Sign in to Pulse' })).toBeVisible()

    await page.getByLabel('Email').fill(hospitalEmail)
    await page.locator('#signinPassword').fill(hospitalPassword)
    await page.getByRole('button', { name: 'Sign in' }).click()

    await expect(page).toHaveURL(/\/app\/site$/)
  })

  test('A02 anonymous deep links redirect to sign-in', async ({ page }) => {
    const paths = [
      '/app',
      '/app/orders/new',
      '/app/orders',
      '/app/orders/33333333-3333-4333-8333-333333333333',
      '/app/notifications',
    ]

    await clearSession(page)

    for (const path of paths) {
      await page.goto(path, { waitUntil: 'domcontentloaded' })
      await expect(page).toHaveURL(/\/signin$/)
      await expect(page.getByRole('heading', { name: 'Sign in to Pulse' })).toBeVisible()
    }
  })

  test('A03 unknown route shows the not-found page', async ({ page }) => {
    await page.goto('/this-page-does-not-exist')
    await expect(page.getByText('This page is not on the map')).toBeVisible()
  })

  test('A04 empty sign-in shows the required-fields error', async ({ page }) => {
    await page.goto('/signin')
    await page.getByRole('button', { name: 'Sign in' }).click()
    await expect(page.getByRole('alert')).toHaveText('Enter your email and password.')
  })

  test('A05 wrong password shows incorrect credentials', async ({ page }) => {
    await page.route('**/api/v1/auth/login', (route) => route.fulfill({
      status: 401,
      contentType: 'application/json',
      body: JSON.stringify({ code: 'INVALID_CREDENTIALS', message: 'Invalid credentials' }),
    }))

    await page.goto('/signin')
    await page.getByLabel('Email').fill('e2e.hospital@pulse.local')
    await page.locator('#signinPassword').fill('Wrong!Password')
    await page.getByRole('button', { name: 'Sign in' }).click()

    await expect(page.getByRole('alert')).toHaveText('Email or password is incorrect.')
  })

  test('A06 bad login response shows the generic sign-in error', async ({ page }) => {
    await page.route('**/api/v1/auth/login', (route) => route.fulfill({
      status: 400,
      contentType: 'application/json',
      body: JSON.stringify({ code: 'VALIDATION_ERROR', message: 'Bad request' }),
    }))

    await page.goto('/signin')
    await page.getByLabel('Email').fill('not-an-email')
    await page.locator('#signinPassword').fill('Some!Password')
    await page.getByRole('button', { name: 'Sign in' }).click()

    await expect(page.getByRole('alert')).toHaveText('Sign-in could not be completed. Try again.')
  })

  test('A07 hospital session opens the app shell', async ({ page }) => {
    await installSession(page, { role: 'hospital', hospitalId: hospitalHospitalId })
    await page.goto('/app')
    await expect(page.getByRole('navigation', { name: 'Main navigation' })).toBeVisible()
    await expect(page.getByRole('link', { name: 'New order' })).toBeVisible()
  })

  test('A08 hospital session opens the new-order page directly', async ({ page }) => {
    await installSession(page, { role: 'hospital', hospitalId: hospitalHospitalId })
    await page.goto('/app/orders/new')
    await expect(page.getByRole('heading', { name: 'Create an order' })).toBeVisible()
  })

  test('A09 rider session is refused hospital pages', async ({ page }) => {
    await installSession(page, { role: 'rider' })
    await page.goto('/app')
    await expect(page.getByRole('heading', { name: 'Hospital access required' })).toBeVisible()
  })

  test('A10 admin session is refused hospital pages', async ({ page }) => {
    await installSession(page, { role: 'admin' })
    await page.goto('/app')
    await expect(page.getByRole('heading', { name: 'Hospital access required' })).toBeVisible()
  })

  test('A11 hospital session without hospital id is refused hospital pages', async ({ page }) => {
    await installSession(page, { role: 'hospital' })
    await page.goto('/app')
    await expect(page.getByRole('heading', { name: 'Hospital access required' })).toBeVisible()
  })

  test('A12 stored hospital session survives reload', async ({ page }) => {
    await installSession(page, { role: 'hospital', hospitalId: hospitalHospitalId })
    await page.goto('/app')
    await page.reload()
    await expect(page.getByRole('navigation', { name: 'Main navigation' })).toBeVisible()
  })

  test('A13 malformed stored token clears the session', async ({ page }) => {
    await installSession(page, { role: 'hospital', hospitalId: hospitalHospitalId, malformed: true })
    await page.goto('/app')
    await expect(page).toHaveURL(/\/signin$/)
    await expect(readStoredTokens(page)).resolves.toBeNull()
  })

  test('A14 expired stored token clears the session', async ({ page }) => {
    await installSession(page, { role: 'hospital', hospitalId: hospitalHospitalId, expired: true })
    await page.goto('/app')
    await expect(page).toHaveURL(/\/signin$/, { timeout: 15_000 })
    await expect(readStoredTokens(page)).resolves.toBeNull()
  })

  test('A15 sign out clears the stored session', async ({ page }) => {
    await page.route('**/api/v1/auth/logout', (route) => route.fulfill({ status: 204 }))
    await installSession(page, { role: 'hospital', hospitalId: hospitalHospitalId })
    await page.goto('/app')
    await page.getByRole('button', { name: 'Sign out' }).click()
    await expect(page).toHaveURL(/\/signin$/)
    await expect(readStoredTokens(page)).resolves.toBeNull()
  })

  test('A16 missing API token returns 401', async ({ request }) => {
    const result = await apiGet(request, '/api/v1/hospitals/me/site')
    expect(result.status).toBe(401)
  })

  test('A17 rider API token is refused a hospital endpoint', async ({ request }) => {
    const token = await accessTokenForRole(request, 'rider')
    const result = await apiGet(request, '/api/v1/hospitals/me/site', token)
    expect(result.status).toBe(403)
  })

  test('A18 admin API token is refused a hospital endpoint', async ({ request }) => {
    const token = await accessTokenForRole(request, 'admin')
    const result = await apiGet(request, '/api/v1/hospitals/me/site', token)
    expect(result.status).toBe(403)
  })

  test('A19 hospital API token is refused a rider endpoint', async ({ request }) => {
    const token = await accessTokenForRole(request, 'hospital')
    const result = await apiGet(request, '/api/v1/riders/me', token)
    expect(result.status).toBe(403)
  })

  test('A20 unknown role session is refused hospital pages', async ({ page }) => {
    await installSession(page, { role: 'unknown' })
    await page.goto('/app')
    await expect(page.getByRole('heading', { name: 'Hospital access required' })).toBeVisible()
  })

  test('A21 admin session sees the sign-in form and can sign out', async ({ page }) => {
    await page.route('**/api/v1/auth/logout', (route) => route.fulfill({ status: 204 }))
    await installSession(page, { role: 'admin' })
    await page.goto('/signin')

    await expect(page.getByRole('heading', { name: 'Sign in to Pulse' })).toBeVisible()
    await expect(page.getByText('This account cannot open the hospital area. Sign out to use a hospital account.')).toBeVisible()

    await page.getByRole('button', { name: 'Sign out' }).click()

    await expect(page).toHaveURL(/\/signin$/)
    await expect(readStoredTokens(page)).resolves.toBeNull()
  })

  test('A22 admin can sign out from the blocked hospital page', async ({ page }) => {
    await page.route('**/api/v1/auth/logout', (route) => route.fulfill({ status: 204 }))
    await installSession(page, { role: 'admin' })
    await page.goto('/app')

    await expect(page.getByRole('heading', { name: 'Hospital access required' })).toBeVisible()
    await page.getByRole('button', { name: 'Sign out' }).click()

    await expect(page).toHaveURL(/\/signin$/)
    await expect(readStoredTokens(page)).resolves.toBeNull()
  })

  test('A23 hospital session leaves the sign-in page', async ({ page }) => {
    await installSession(page, { role: 'hospital', hospitalId: hospitalHospitalId })
    await page.goto('/signin')
    await expect(page).toHaveURL(/\/app$/)
  })
})
