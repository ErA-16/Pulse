import { expect, test } from '@playwright/test'
import { postWithRetry, requireEnv } from './support/api'
import type { ApiResult } from './support/api'

const validSignup = {
  hospitalName: 'E2E Signup Hospital',
  email: 'e2e.signup@pulse.local',
  password: 'Valid!Password1',
}

function expectError(result: ApiResult, status: number, code: string): void {
  expect(result.status).toBe(status)
  expect(result.body).toEqual(expect.objectContaining({ code }))
}

test.describe('B - Authentication API', () => {
  test.describe.configure({ timeout: 120_000 })
  test.skip(({ browserName }) => browserName !== 'chromium', 'API tests run once')

  test('B01 unknown email cannot sign in', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/login', {
      email: `e2e.unknown.${Date.now()}@pulse.local`,
      password: 'Valid!Password1',
    })

    expectError(result, 401, 'INVALID_CREDENTIALS')
    expect(result.body).toEqual(expect.objectContaining({
      message: 'Email or password is incorrect.',
    }))
    expect(result.body).not.toHaveProperty('accessToken')
  })

  test('B02 wrong password cannot sign in', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/login', {
      email: requireEnv('PULSE_E2E_HOSPITAL_EMAIL'),
      password: 'Wrong!Password1',
    })

    expectError(result, 401, 'INVALID_CREDENTIALS')
    expect(result.body).toEqual(expect.objectContaining({
      message: 'Email or password is incorrect.',
    }))
    expect(result.body).not.toHaveProperty('accessToken')
  })

  test('B03 login body missing both fields', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/login', {})

    expectError(result, 400, 'VALIDATION_FAILED')
    expect(result.body).not.toHaveProperty('accessToken')
  })

  test('B04 login email is not an email', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/login', {
      email: 'not-an-email',
      password: 'Valid!Password1',
    })

    expectError(result, 400, 'VALIDATION_FAILED')
    expect(result.body).not.toHaveProperty('accessToken')
  })

  test('B05 login email exceeds 256 characters', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/login', {
      email: `${'a'.repeat(245)}@pulse.local`,
      password: 'Valid!Password1',
    })

    expectError(result, 400, 'VALIDATION_FAILED')
    expect(result.body).not.toHaveProperty('accessToken')
  })

  test('B06 login password is shorter than 8 characters', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/login', {
      email: validSignup.email,
      password: 'Aa1!xyz',
    })

    expectError(result, 400, 'VALIDATION_FAILED')
    expect(result.body).not.toHaveProperty('accessToken')
  })

  test('B07 login password exceeds 128 characters', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/login', {
      email: validSignup.email,
      password: `Aa1!${'x'.repeat(125)}`,
    })

    expectError(result, 400, 'VALIDATION_FAILED')
    expect(result.body).not.toHaveProperty('accessToken')
  })

  test('B08 hospital signup body is empty', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/signup', {})

    expectError(result, 400, 'VALIDATION_FAILED')
  })

  test('B09 hospital name is one character', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/signup', {
      ...validSignup,
      hospitalName: 'A',
    })

    expectError(result, 400, 'VALIDATION_FAILED')
  })

  test('B10 hospital name is whitespace only', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/signup', {
      ...validSignup,
      hospitalName: '   ',
    })

    expectError(result, 400, 'VALIDATION_FAILED')
  })

  test('B11 hospital name exceeds 200 characters', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/signup', {
      ...validSignup,
      hospitalName: 'A'.repeat(201),
    })

    expectError(result, 400, 'VALIDATION_FAILED')
  })

  test('B12 signup email is malformed', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/signup', {
      ...validSignup,
      email: 'bad@@pulse.local',
    })

    expectError(result, 400, 'VALIDATION_FAILED')
  })

  test('B13 signup email exceeds 256 characters', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/signup', {
      ...validSignup,
      email: `${'a'.repeat(245)}@pulse.local`,
    })

    expectError(result, 400, 'VALIDATION_FAILED')
  })

  test('B14 signup password is shorter than 15 characters', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/signup', {
      ...validSignup,
      password: 'Valid!Password',
    })

    expectError(result, 400, 'VALIDATION_FAILED')
  })

  test('B15 signup password exceeds 72 characters', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/signup', {
      ...validSignup,
      password: `Aa1!${'x'.repeat(69)}`,
    })

    expectError(result, 400, 'VALIDATION_FAILED')
  })

  test('B16 signup duplicate database email is rejected', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/signup', {
      ...validSignup,
      email: requireEnv('PULSE_E2E_HOSPITAL_EMAIL'),
    })

    expectError(result, 409, 'ACCOUNT_EXISTS')
  })

  test('B18 signup rolls back when Auth0 already has the email', async ({ request }) => {
    const result = await postWithRetry(request, '/api/v1/auth/signup', {
      ...validSignup,
      email: requireEnv('PULSE_E2E_RIDER_EMAIL'),
    })

    expectError(result, 409, 'ACCOUNT_EXISTS')
  })
})

test.describe('B - Signup page validation', () => {
  test('B19 signup UI rejects a one-character hospital name', async ({ page }) => {
    let signupRequests = 0

    page.on('request', (networkRequest) => {
      if (networkRequest.url().includes('/api/v1/auth/signup')) {
        signupRequests += 1
      }
    })

    await page.goto('/signup')
    await page.locator('#hospitalName').fill('A')
    await page.locator('#email').fill(validSignup.email)
    await page.locator('#password').fill(validSignup.password)
    await page.locator('#confirmPassword').fill(validSignup.password)
    await page.getByRole('button', { name: 'Create hospital account' }).click()

    await expect(page.getByText('Enter a hospital name between 2 and 200 characters.')).toBeVisible()
    expect(signupRequests).toBe(0)
  })

  test('B20 signup UI rejects mismatched passwords', async ({ page }) => {
    let signupRequests = 0

    page.on('request', (networkRequest) => {
      if (networkRequest.url().includes('/api/v1/auth/signup')) {
        signupRequests += 1
      }
    })

    await page.goto('/signup')
    await page.locator('#hospitalName').fill(validSignup.hospitalName)
    await page.locator('#email').fill(validSignup.email)
    await page.locator('#password').fill(validSignup.password)
    await page.locator('#confirmPassword').fill('Different!Password1')
    await page.getByRole('button', { name: 'Create hospital account' }).click()

    await expect(page.getByText('Passwords do not match.')).toBeVisible()
    expect(signupRequests).toBe(0)
  })
})
