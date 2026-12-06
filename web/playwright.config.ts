import { existsSync, readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { defineConfig, devices } from '@playwright/test'

const rootDir = fileURLToPath(new URL('.', import.meta.url))
const envPath = `${rootDir}e2e/support/.env.local`

if (existsSync(envPath)) {
  for (const line of readFileSync(envPath, 'utf8').split(/\r?\n/)) {
    const match = line.match(/^([A-Z0-9_]+)=(.*)$/)
    if (match && process.env[match[1]] === undefined) {
      process.env[match[1]] = match[2]
    }
  }
}

const webBaseURL = process.env.PULSE_E2E_WEB_BASE_URL ?? 'http://localhost:5173'
const apiBaseURL = process.env.PULSE_E2E_API_BASE_URL ?? 'http://localhost:5235'

process.env.PULSE_E2E_API_BASE_URL = apiBaseURL

export default defineConfig({
  rootDir,
  testDir: './e2e',
  fullyParallel: false,
  workers: 1,
  forbidOnly: !!process.env.CI,
  retries: 0,
  reporter: [['list']],
  timeout: 45_000,
  expect: { timeout: 8_000 },
  use: {
    baseURL: webBaseURL,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    video: 'off',
    actionTimeout: 10_000,
    navigationTimeout: 20_000,
  },
  projects: [
    { name: 'chromium', use: { ...devices['Desktop Chrome'] } },
    { name: 'firefox', use: { ...devices['Desktop Firefox'] } },
    { name: 'webkit', use: { ...devices['Desktop Safari'] } },
  ],
  webServer: {
    command: 'npm run dev -- --host',
    url: webBaseURL,
    reuseExistingServer: false,
    timeout: 120_000,
  },
})
