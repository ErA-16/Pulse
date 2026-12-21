import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import {
  errorMessage,
  hasRepeatedPasswordCharacters,
  hasSequentialPasswordCharacters,
  signup,
  validateSignupInput,
} from '../api/client'
import type { SignupRequest } from '../types/api'

type SignupFormErrors = Partial<Record<keyof SignupRequest | 'confirmPassword', string>>

function EyeIcon({ hidden }: { hidden: boolean }) {
  return (
    <svg className="size-5" viewBox="0 0 24 24" fill="none" aria-hidden="true">
      <path d="M2.5 12s3.5-6 9.5-6 9.5 6 9.5 6-3.5 6-9.5 6-9.5-6-9.5-6Z" stroke="currentColor" strokeWidth="1.8" />
      <circle cx="12" cy="12" r="2.5" stroke="currentColor" strokeWidth="1.8" />
      {hidden ? <path d="M4 4l16 16" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" /> : null}
    </svg>
  )
}

export function SignupPage() {
  const navigate = useNavigate()
  const [form, setForm] = useState<SignupRequest>({ hospitalName: '', email: '', password: '' })
  const [confirmPassword, setConfirmPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [showConfirmPassword, setShowConfirmPassword] = useState(false)
  const [errors, setErrors] = useState<SignupFormErrors>({})
  const [requestError, setRequestError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  const passwordChecks = [
    { label: '15 to 72 characters', met: form.password.length >= 15 && form.password.length <= 72 },
    { label: 'No 3+ repeated characters', met: form.password.length > 0 && !hasRepeatedPasswordCharacters(form.password) },
    { label: 'No 3+ sequential characters', met: form.password.length > 0 && !hasSequentialPasswordCharacters(form.password) },
  ]

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const nextErrors: SignupFormErrors = { ...validateSignupInput(form) }
    if (form.password !== confirmPassword) {
      nextErrors.confirmPassword = 'Passwords do not match.'
    }
    setErrors(nextErrors)
    setRequestError(null)

    if (Object.keys(nextErrors).length > 0) {
      return
    }

    setSubmitting(true)
    try {
      await signup({
        hospitalName: form.hospitalName.trim(),
        email: form.email.trim(),
        password: form.password,
      })
      navigate('/signin', { state: { notice: 'Hospital account created. Sign in to continue.' } })
    } catch (error) {
      setRequestError(errorMessage(error))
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
          <p className="text-[11px] font-bold tracking-[0.22em] text-paper/50 uppercase">Hospital onboarding</p>
          <h1 className="display-title mt-5 max-w-lg text-5xl leading-[0.95] sm:text-6xl">
            Put your site on the route.
          </h1>
          <p className="mt-6 max-w-md text-sm leading-relaxed text-paper/65">
            Register your hospital first, then sign in securely to add dispatch sites and move samples.
          </p>

          <div className="mt-10 max-w-md rounded-2xl border border-paper/10 bg-paper/5 p-4">
            <div className="flex items-center justify-between gap-3">
              <p className="text-[10px] font-bold tracking-[0.18em] text-paper/45 uppercase">Dispatch flow</p>
              <span className="text-[10px] text-paper/40">Three steps</span>
            </div>
            <div className="mt-4 space-y-3">
              <div className="flex items-center gap-3">
                <span className="flex size-7 shrink-0 items-center justify-center rounded-full border border-paper/15 text-[10px] font-bold text-paper/70">01</span>
                <div>
                  <p className="text-sm font-semibold text-paper/85">Pickup confirmed</p>
                  <p className="text-xs text-paper/45">The site is set and the sample is ready.</p>
                </div>
              </div>
              <div className="flex items-center gap-3">
                <span className="flex size-7 shrink-0 items-center justify-center rounded-full border border-paper/15 text-[10px] font-bold text-paper/70">02</span>
                <div>
                  <p className="text-sm font-semibold text-paper/85">Rider assigned</p>
                  <p className="text-xs text-paper/45">A nearby rider takes the order.</p>
                </div>
              </div>
              <div className="flex items-center gap-3">
                <span className="flex size-7 shrink-0 items-center justify-center rounded-full border border-paper/15 text-[10px] font-bold text-paper/70">03</span>
                <div>
                  <p className="text-sm font-semibold text-paper/85">Sample delivered</p>
                  <p className="text-xs text-paper/45">Delivery is recorded on the order.</p>
                </div>
              </div>
            </div>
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
              <p className="eyebrow">Create your account</p>
              <span className="rounded-full bg-forest/12 px-3 py-1.5 text-[10px] font-bold text-forest">
                Hospital owner
              </span>
            </div>
            <h2 className="mt-5 font-display text-4xl font-semibold tracking-tight">Start with the hospital.</h2>
            <p className="mt-3 text-sm leading-relaxed text-muted">
              We will use these details to create your hospital account. Use 15 to 72 characters and avoid three or more repeated or sequential characters.
            </p>

            <form className="mt-7 space-y-5" onSubmit={(event) => void handleSubmit(event)} noValidate>
              {requestError ? (
                <div className="rounded-2xl border border-ember/35 bg-ember/10 p-3 text-sm text-ember-deep" role="alert">
                  {requestError}
                </div>
              ) : null}

              <div>
                <label className="label" htmlFor="hospitalName">Hospital name</label>
                <input
                  id="hospitalName"
                  className="field"
                  maxLength={200}
                  value={form.hospitalName}
                  onChange={(event) => setForm({ ...form, hospitalName: event.target.value })}
                />
                {errors.hospitalName ? <p className="mt-2 text-xs text-ember-deep">{errors.hospitalName}</p> : null}
              </div>

              <div>
                <label className="label" htmlFor="email">Hospital email</label>
                <input
                  id="email"
                  className="field"
                  type="email"
                  maxLength={256}
                  value={form.email}
                  onChange={(event) => setForm({ ...form, email: event.target.value })}
                />
                {errors.email ? <p className="mt-2 text-xs text-ember-deep">{errors.email}</p> : null}
              </div>

              <div>
                <label className="label" htmlFor="password">Password</label>
                <div className="relative">
                  <input
                    id="password"
                    className="field pr-12"
                    type={showPassword ? 'text' : 'password'}
                    maxLength={72}
                    value={form.password}
                    onChange={(event) => setForm({ ...form, password: event.target.value })}
                    aria-describedby="password-requirements"
                    aria-invalid={Boolean(errors.password)}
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
                <ul id="password-requirements" className="mt-3 grid gap-1.5" aria-label="Password requirements">
                  {passwordChecks.map((check) => (
                    <li key={check.label} className={`flex items-center gap-2 text-xs ${check.met ? 'text-forest' : 'text-muted'}`}>
                      <span className={`size-1.5 rounded-full ${check.met ? 'bg-forest' : 'bg-hairline'}`} aria-hidden="true" />
                      <span>{check.label}</span>
                      <span className="sr-only">{check.met ? 'Met' : 'Not met'}</span>
                    </li>
                  ))}
                </ul>
                {errors.password ? <p className="mt-2 text-xs text-ember-deep">{errors.password}</p> : null}
              </div>

              <div>
                <label className="label" htmlFor="confirmPassword">Confirm password</label>
                <div className="relative">
                  <input
                    id="confirmPassword"
                    className="field pr-12"
                    type={showConfirmPassword ? 'text' : 'password'}
                    maxLength={72}
                    value={confirmPassword}
                    onChange={(event) => setConfirmPassword(event.target.value)}
                    aria-invalid={Boolean(errors.confirmPassword)}
                  />
                  <button
                    className="absolute inset-y-0 right-0 flex items-center px-3 text-muted transition-colors hover:text-ink focus-visible:text-ember focus-visible:outline-none"
                    type="button"
                    onClick={() => setShowConfirmPassword((current) => !current)}
                    aria-label={showConfirmPassword ? 'Hide confirm password' : 'Show confirm password'}
                    aria-pressed={showConfirmPassword}
                  >
                    <EyeIcon hidden={showConfirmPassword} />
                  </button>
                </div>
                {errors.confirmPassword ? <p className="mt-2 text-xs text-ember-deep">{errors.confirmPassword}</p> : null}
              </div>

              <button className="button-primary w-full" type="submit" disabled={submitting}>
                {submitting ? 'Creating account…' : 'Create hospital account'}
              </button>
            </form>
          </div>

          <p className="mt-6 text-center text-sm text-muted">
            Already have an account?{' '}
            <Link className="font-bold text-ember-deep hover:underline" to="/signin">
              Sign in
            </Link>
          </p>
        </div>
      </section>
    </main>
  )
}
