import { Navigate, Outlet, useLocation } from 'react-router-dom'
import { useAuth } from '../auth/AuthProvider'

export function ProtectedRoute() {
  const { session, signOut } = useAuth()
  const location = useLocation()

  if (!session.initialized) {
    return (
      <main className="page-shell">
        <div className="surface mx-auto max-w-md p-6 text-center">
          <h1 className="text-xl font-semibold">Checking sign-in…</h1>
          <p className="mt-2 text-sm text-muted">Please wait while we check your session.</p>
        </div>
      </main>
    )
  }

  if (!session.authenticated) {
    return <Navigate to="/signin" replace state={{ from: location.pathname }} />
  }

  if (!session.roles.includes('hospital') || !session.hospitalId) {
    return (
      <main className="page-shell">
        <div className="surface max-w-xl p-6">
          <h1 className="text-2xl font-semibold">Hospital access required</h1>
          <p className="mt-2 text-sm text-muted">
            This area is for verified hospital accounts. Sign in with a hospital account to continue.
          </p>
          <button
            className="button-secondary mt-5 px-4 py-2"
            type="button"
            onClick={() => void signOut()}
          >
            Sign out
          </button>
        </div>
      </main>
    )
  }

  return <Outlet />
}
