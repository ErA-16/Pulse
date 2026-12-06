import { errorMessage } from '../api/client'

interface ErrorPanelProps {
  error: unknown
  title?: string
  onRetry?: () => void
}

export function ErrorPanel({ error, title = 'We could not finish that request', onRetry }: ErrorPanelProps) {
  return (
    <div className="rounded-2xl border border-ember/40 bg-ember/10 p-4 text-sm text-ember-deep" role="alert">
      <p className="font-semibold">{title}</p>
      <p className="mt-1">{errorMessage(error)}</p>
      {onRetry ? (
        <button className="button-secondary mt-3 px-3 py-1.5" type="button" onClick={onRetry}>
          Try again
        </button>
      ) : null}
    </div>
  )
}
