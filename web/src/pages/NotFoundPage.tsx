import { Link } from 'react-router-dom'

export function NotFoundPage() {
  return (
    <main className="page-shell">
      <div className="surface mx-auto max-w-xl p-8 text-center">
        <p className="text-xs font-bold tracking-[0.2em] text-ember-deep uppercase">404</p>
        <h1 className="mt-3 font-display text-3xl font-semibold">This page is not on the map</h1>
        <p className="mt-2 text-sm text-muted">The address may have changed, or the page may not exist.</p>
        <Link className="button-primary mt-6" to="/">
          Back to home
        </Link>
      </div>
    </main>
  )
}
