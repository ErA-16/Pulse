import { Link } from 'react-router-dom'
import { formatDateTime, formatMoney } from '../api/orders'
import type { OrderResponse } from '../types/api'
import { StatusBadge } from './StatusBadge'

export function OrderCard({ order }: { order: OrderResponse }) {
  return (
    <article className="surface p-5 transition-shadow hover:shadow-[0_24px_60px_-45px_rgba(23,21,15,0.65)]">
      <div className="flex flex-wrap items-start justify-between gap-5">
        <div className="min-w-[240px] flex-1">
          <div className="flex flex-wrap items-center gap-2">
            <StatusBadge status={order.status} />
            <span className="rounded-full border border-hairline bg-cream px-2.5 py-1 text-[11px] font-bold tracking-wide text-muted uppercase">
              {order.priority}
            </span>
            <span className="text-xs text-muted">{order.sampleType.replace('_', ' ')}</span>
            {order.isFlagged ? (
              <span className="rounded-full border border-ember/40 bg-ember/10 px-2.5 py-1 text-[11px] font-bold text-ember-deep">
                Sample flagged
              </span>
            ) : null}
            {order.latestTemperatureC !== null ? (
              <span className="rounded-full border border-hairline bg-paper px-2.5 py-1 text-[11px] font-semibold">
                {order.latestTemperatureC} °C
              </span>
            ) : null}
          </div>

          <div className="mt-5 flex items-center gap-3" aria-hidden="true">
            <span className="size-3 rounded-full border-4 border-ember bg-paper" />
            <span className="h-px flex-1 bg-hairline" />
            <span className="size-3 rounded-full border-4 border-ink bg-paper" />
          </div>
          <div className="mt-2 flex flex-wrap justify-between gap-4">
            <div className="max-w-[45%]">
              <p className="text-[10px] font-bold tracking-[0.14em] text-muted uppercase">Pickup</p>
              <p className="mt-1 truncate text-sm font-semibold">{order.pickupSite.name}</p>
              <p className="truncate text-xs text-muted">{order.pickupSite.address}</p>
            </div>
            <div className="max-w-[45%] text-right">
              <p className="text-[10px] font-bold tracking-[0.14em] text-muted uppercase">Dropoff</p>
              <p className="mt-1 truncate text-sm font-semibold">{order.dropoffSite.name}</p>
              <p className="truncate text-xs text-muted">{order.dropoffSite.address}</p>
            </div>
          </div>

          <p className="mt-4 text-xs text-muted">Created {formatDateTime(order.createdAt)}</p>
        </div>

        <div className="flex min-w-[140px] flex-col items-end gap-3">
          <p className="font-display text-2xl font-semibold">{formatMoney(order.price)}</p>
          <span className="rounded-full border border-hairline bg-cream px-3 py-1 text-xs">
            Due {formatDateTime(order.deadlineAt)}
          </span>
          <Link className="text-sm font-semibold text-ember-deep hover:underline" to={`/app/orders/${order.id}`}>
            Track order →
          </Link>
        </div>
      </div>
    </article>
  )
}
