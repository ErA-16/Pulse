import type { OrderStatus } from '../types/api'

const statusStyles: Record<OrderStatus, string> = {
  pending: 'bg-cream text-ink border-hairline',
  offered: 'bg-amber/20 text-ink border-amber/40',
  accepted: 'bg-sage/15 text-ink border-sage/30',
  picked_up: 'bg-sage/15 text-ink border-sage/30',
  in_transit: 'bg-sage/15 text-ink border-sage/30',
  delivered: 'bg-sage text-paper border-sage',
  delivery_failed: 'bg-ember/15 text-ember-deep border-ember/40',
  cancel_requested: 'bg-amber/20 text-ink border-amber/40',
  cancelled: 'bg-charcoal text-paper border-charcoal',
  sla_breached: 'bg-ember text-paper border-ember',
}

export function StatusBadge({ status }: { status: OrderStatus }) {
  const label = status
    .split('_')
    .map((part) => part.charAt(0).toUpperCase() + part.slice(1))
    .join(' ')

  return (
    <span className={`inline-flex rounded-full border px-2.5 py-1 text-xs font-semibold ${statusStyles[status]}`}>
      {label}
    </span>
  )
}
