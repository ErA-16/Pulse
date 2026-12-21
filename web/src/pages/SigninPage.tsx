import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth/AuthProvider'
import { AuthError } from '../auth/session'

interface SigninState {
  notice?: string
  error?: string
  from?: string
}

function EyeIcon({ hidden }: { hidden: boolean }) {
  return (
    <svg className="size-5" viewBox="0 0 24 24" fill="none" aria-hidden="true">
      <path d="M2.5 12s3.5-6 9.5-6 9.5 6 9.5 6-3.5 6-9.5 6-9.5-6-9.5-6Z" stroke="currentColor" strokeWidth="1.8" />
      <circle cx="12" cy="12" r="2.5" stroke="currentColor" strokeWidth="1.8" />
      {hidden ? <path d="M4 4l16 16" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" /> : null}
    </svg>
  )
}

function signInErrorMessage(error: unknown): string {
  if (error instanceof AuthError) {
    if (error.status === 401) {
      return 'Email or password is incorrect.'
    }

    if (error.status === 429) {
      return 'Too many attempts. Wait a minute and try again.'
    }

    if (error.code === 'NETWORK_UNAVAILABLE') {
      return 'We could not connect. Check your internet connection and try again.'
    }

    if (error.code === 'REQUEST_TIMEOUT') {
      return 'Sign-in is taking too long. Please try again.'
    }

    if (error.status >= 500) {
      return 'Sign-in is not available right now. Try again shortly.'
    }
  }

  return 'Sign-in could not be completed. Try again.'
}

export function SigninPage() {
  const { session, signIn, signOut } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const state = (location.state as SigninState | null) ?? {}
  const nextPath = state.from && state.from.startsWith('/') && !state.from.startsWith('//') ? state.from : '/app'
  const canOpenHospital = session.authenticated
    && session.roles.includes('hospital')
    && Boolean(session.hospitalId)
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [error, setError] = useState<string | null>(state.error ?? null)
  const [submitting, setSubmitting] = useState(false)

  useEffect(() => {
    if (canOpenHospital) {
      navigate(nextPath, { replace: true })
    }
  }, [canOpenHospital, navigate, nextPath])

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError(null)

    if (!email.trim() || !password) {
      setError('Enter your email and password.')
      return
    }

    setSubmitting(true)

    try {
      await signIn(email.trim(), password)
      setSubmitting(false)
    } catch (error) {
      setError(signInErrorMessage(error))
      setSubmitting(false)
    }
  }

  return (
    <main className="auth-shell">
      <section className="auth-brand">
        <Link to="/" className="inline-flex items-center gap-3" aria-label="Pulse home">
          <svg className="size-10" viewBox="0 0 40 40" fill="none" aria-hidden="true">
            <rect width="40" height="40" rx="12" fill="#fffcf7" />
            <path d="M6 22h6l3.5-9 5 17 4.5-12 3 4H34" stroke="#e4572e" strokeWidth="3" strokeLinecap="round" strokeLinejoin="round" />
          </svg>
          <span className="font-display text-2xl font-semibold text-paper">Pulse</span>
        </Link>

        <div className="relative mt-16">
          <p className="text-[11px] font-bold tracking-[0.22em] text-paper/50 uppercase">Hospital sign in</p>
          <h1 className="display-title mt-5 max-w-lg text-5xl leading-[0.95] sm:text-6xl">
            Back to the dispatch desk.
          </h1>
          <p className="mt-6 max-w-md text-sm leading-relaxed text-paper/65">
            Use your hospital account to dispatch and track time-critical samples across Lagos.
          </p>

          <div className="auth-map-panel mt-10 max-w-md rounded-2xl border border-paper/10 bg-paper/5 p-4">
            <div className="flex items-center justify-between gap-3">
              <p className="text-[10px] font-bold tracking-[0.18em] text-paper/45 uppercase">Dispatch area</p>
              <span className="text-[10px] text-paper/40">Lagos</span>
            </div>
            <svg className="mt-4 h-36 w-full" viewBox="0 0 420 140" fill="none" aria-hidden="true">
              <path d="M0 35H420M0 70H420M0 105H420M84 0V140M210 0V140M336 0V140" stroke="#fffcf7" strokeOpacity="0.08" />
              <rect x="18" y="18" width="92" height="58" rx="6" fill="#fffcf7" fillOpacity="0.035" />
              <rect x="144" y="84" width="108" height="42" rx="6" fill="#fffcf7" fillOpacity="0.025" />
              <rect x="268" y="18" width="118" height="58" rx="6" fill="#fffcf7" fillOpacity="0.035" />
              <circle cx="84" cy="98" r="5" fill="#e9a23b" />
              <circle cx="210" cy="70" r="5" fill="#fffcf7" fillOpacity="0.65" />
              <circle cx="336" cy="42" r="7" fill="#e4572e" />
              <circle className="auth-map-ring" cx="336" cy="42" r="13" stroke="#e4572e" strokeOpacity="0.35" />
            </svg>
          </div>
        </div>

        <p className="mt-16 max-w-sm text-xs leading-relaxed text-paper/45">
          Built for hospitals, laboratories, and blood banks moving time-critical samples across Lagos.
        </p>
      </section>

      <section className="auth-form">
        <div className="w-full max-w-md">
          <Link to="/" className="auth-mobile-brand" aria-label="Pulse home">
            <svg className="size-10 shrink-0" viewBox="0 0 40 40" fill="none" aria-hidden="true">
              <rect width="40" height="40" rx="12" fill="#17150f" />
              <path d="M6 22h6l3.5-9 5 17 4.5-12 3 4H34" stroke="#e4572e" strokeWidth="3" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
            <span className="font-display text-2xl font-semibold text-ink">Pulse</span>
          </Link>
          <div className="surface p-6 sm:p-8">
            <div className="flex items-center justify-between gap-4">
              <p className="eyebrow">Welcome back</p>
              <span className="rounded-full bg-forest/12 px-3 py-1.5 text-[10px] font-bold text-forest">
                Secure access
              </span>
            </div>
            <h2 className="mt-5 font-display text-4xl font-semibold tracking-tight">Sign in to Pulse</h2>
            <p className="mt-3 text-sm leading-relaxed text-muted">
              Enter your hospital email and password to open your dispatch desk.
            </p>

            {state.notice ? (
              <p className="mt-6 rounded-2xl border border-forest/25 bg-forest/10 p-3 text-sm text-forest">
                {state.notice}
              </p>
            ) : null}
            {session.authenticated && !canOpenHospital ? (
              <div className="mt-6 rounded-2xl border border-forest/25 bg-forest/10 p-3 text-sm text-forest">
                <p>This account cannot open the hospital area. Sign out to use a hospital account.</p>
                <button
                  className="button-secondary mt-3 px-3 py-1.5"
                  type="button"
                  onClick={() => void signOut()}
                >
                  Sign out
                </button>
              </div>
            ) : null}
            {error ? (
              <p className="mt-6 rounded-2xl border border-ember/35 bg-ember/10 p-3 text-sm text-ember-deep" role="alert">
                {error}
              </p>
            ) : null}

            <form className="mt-7 space-y-5" onSubmit={(event) => void handleSubmit(event)} noValidate>
              <div>
                <label className="label" htmlFor="signinEmail">Email</label>
                <input
                  id="signinEmail"
                  className="field"
                  type="email"
                  autoComplete="username"
                  maxLength={256}
                  value={email}
                  onChange={(event) => setEmail(event.target.value)}
                />
              </div>
              <div>
                <div className="flex items-center justify-between gap-3">
                  <label className="label" htmlFor="signinPassword">Password</label>
                  <Link className="text-xs font-bold text-ember-deep hover:underline" to="/forgot-password">
                    Forgot password?
                  </Link>
                </div>
                <div className="relative">
                  <input
                    id="signinPassword"
                    className="field pr-12"
                    type={showPassword ? 'text' : 'password'}
                    autoComplete="current-password"
                    maxLength={128}
                    value={password}
                    onChange={(event) => setPassword(event.target.value)}
                  />
                  <button
                    className="absolute inset-y-0 right-0 flex items-center px-3 text-muted transition-colors hover:text-ink focus-visible:text-ember focus-visible:outline-none"
                    type="button"
                    onClick={() => setShowPassword((current) => !current)}
                    aria-label={showPassword ? 'Hide password' : 'Show password'}
                    aria-pressed={showPassword}
                  >
                    <EyeIcon hidden={showPassword} />
                  </button>
                </div>
              </div>
              <button className="button-primary w-full" type="submit" disabled={submitting}>
                {submitting ? 'Signing in…' : 'Sign in'}
              </button>
            </form>
          </div>

          <p className="mt-6 text-center text-sm text-muted">
            New to Pulse?{' '}
            <Link className="font-bold text-ember-deep hover:underline" to="/signup">
              Create a hospital account
            </Link>
          </p>
        </div>
      </section>
    </main>
  )
}
