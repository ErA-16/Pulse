import { useEffect } from 'react'
import { useNavigate } from 'react-router-dom'
import { consumeSignInNext } from '../auth/keycloak'
import { useAuth } from '../auth/AuthProvider'

export function AuthCallbackPage() {
  const { session } = useAuth()
  const navigate = useNavigate()

  useEffect(() => {
    if (!session.initialized) {
      return
    }

    navigate(session.authenticated ? consumeSignInNext() : '/signin', {
      replace: true,
      state: session.authenticated ? undefined : { error: 'Sign-in did not complete. Try again.' },
    })
  }, [session.initialized, session.authenticated, navigate])

  return (
    <main className="page-shell">
      <div className="surface mx-auto max-w-md p-6 text-center">
        <h1 className="text-xl font-semibold">Finishing sign in…</h1>
        <p className="mt-2 text-sm text-muted">Please wait while we open your dashboard.</p>
      </div>
    </main>
  )
}
