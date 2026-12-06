import type { ReactNode } from 'react'

interface EmptyStateProps {
  title: string
  body: string
  children?: ReactNode
}

export function EmptyState({ title, body, children }: EmptyStateProps) {
  return (
    <div className="surface p-8 text-center">
      <h2 className="text-lg font-semibold">{title}</h2>
      <p className="mx-auto mt-2 max-w-md text-sm text-muted">{body}</p>
      {children ? <div className="mt-4 flex justify-center">{children}</div> : null}
    </div>
  )
}
