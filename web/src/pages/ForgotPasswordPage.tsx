import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { AuthError, requestPasswordReset } from '../auth/session'

function resetErrorMessage(error: unknown): string {
  if (error instanceof AuthError) {
    if (error.status === 429) {
      return 'Too many attempts. Wait a minute and try again.'
    }

    if (error.code === 'NETWORK_UNAVAILABLE') {
      return 'We could not connect. Check your internet connection and try again.'
    }

    if (error.code === 'REQUEST_TIMEOUT') {
      return 'That is taking too long. Please try again.'
    }
  }

  return 'We could not send the reset email. Try again.'
}

export function ForgotPasswordPage() {
  const [email, setEmail] = useState('')
  const [submitting, setSubmitting] = useState(false)
  const [message, setMessage] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError(null)
    setMessage(null)

    const trimmedEmail = email.trim()

    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(trimmedEmail)) {
      setError('Enter a valid email address.')
      return
    }

    setSubmitting(true)

    try {
      await requestPasswordReset(trimmedEmail)
      setMessage('If an account exists for that email, a reset link has been sent.')
    } catch (error) {
      setError(resetErrorMessage(error))
    } finally {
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
          <p className="text-[11px] font-bold tracking-[0.22em] text-paper/50 uppercase">Password help</p>
          <h1 className="display-title mt-5 max-w-lg text-5xl leading-[0.95] sm:text-6xl">
            Get back to your dispatch desk.
          </h1>
          <p className="mt-6 max-w-md text-sm leading-relaxed text-paper/65">
            Enter the email on your Pulse account. If it matches an account, we will send a secure link to choose a new password.
          </p>
        </div>

        <p className="mt-16 max-w-sm text-xs leading-relaxed text-paper/45">
          For your safety, Pulse does not say whether an email is registered.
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
            <p className="eyebrow">Reset password</p>
            <h2 className="mt-5 font-display text-4xl font-semibold tracking-tight">Forgot your password?</h2>
            <p className="mt-3 text-sm leading-relaxed text-muted">
              We will email you a link that expires in one hour.
            </p>

            {message ? (
              <p className="mt-6 rounded-2xl border border-forest/25 bg-forest/10 p-3 text-sm text-forest" role="status">
                {message}
              </p>
            ) : null}
            {error ? (
              <p className="mt-6 rounded-2xl border border-ember/35 bg-ember/10 p-3 text-sm text-ember-deep" role="alert">
                {error}
              </p>
            ) : null}

            <form className="mt-7 space-y-5" onSubmit={(event) => void handleSubmit(event)} noValidate>
              <div>
                <label className="label" htmlFor="resetEmail">Email</label>
                <input
                  id="resetEmail"
                  className="field"
                  type="email"
                  autoComplete="email"
                  maxLength={256}
                  value={email}
                  onChange={(event) => setEmail(event.target.value)}
                />
              </div>
              <button className="button-primary w-full" type="submit" disabled={submitting}>
                {submitting ? 'Sending…' : 'Send reset link'}
              </button>
            </form>
          </div>

          <p className="mt-6 text-center text-sm text-muted">
            Remembered it?{' '}
            <Link className="font-bold text-ember-deep hover:underline" to="/signin">
              Back to sign in
            </Link>
          </p>
        </div>
      </section>
    </main>
  )
}
