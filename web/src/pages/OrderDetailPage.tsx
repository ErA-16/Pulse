import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { useLocation, useParams } from 'react-router-dom'
import { cancelOrder, canShowRiderPhone, decideSample, formatDateTime, formatMoney, getOrder, getOrderTracking, isActiveOrderStatus, validateDecisionReason } from '../api/orders'
import { formatDistance, formatDriveTime, straightLineDistanceMeters } from '../api/routes'
import { ErrorPanel } from '../components/ErrorPanel'
import { MapView } from '../components/MapView'
import { StatusBadge } from '../components/StatusBadge'
import type { DecideSampleRequest, OrderResponse, OrderTrackingResponse, RouteResponse } from '../types/api'

interface OrderNoticeState {
  notice?: string
}

function canCancel(order: OrderResponse): boolean {
  return !['delivered', 'cancelled', 'cancel_requested'].includes(order.status)
}

function formatTimeLeft(deadlineAt: string, now: number): string {
  const difference = new Date(deadlineAt).getTime() - now

  if (!Number.isFinite(difference)) {
    return 'Not available'
  }

  if (difference <= 0) {
    return 'Deadline passed'
  }

  const totalMinutes = Math.ceil(difference / 60000)

  if (totalMinutes < 60) {
    return `${totalMinutes} min left`
  }

  const hours = Math.floor(totalMinutes / 60)
  const minutes = totalMinutes % 60
  return minutes === 0 ? `${hours} hr left` : `${hours} hr ${minutes} min left`
}

export function OrderDetailPage() {
  const { id = '' } = useParams()
  const location = useLocation()
  const routeNotice = (location.state as OrderNoticeState | null)?.notice ?? null
  const [order, setOrder] = useState<OrderResponse | null>(null)
  const [tracking, setTracking] = useState<OrderTrackingResponse | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<unknown>(null)
  const [actionError, setActionError] = useState<unknown>(null)
  const [notice, setNotice] = useState<string | null>(routeNotice)
  const [decision, setDecision] = useState<DecideSampleRequest['decision']>('accepted')
  const [reason, setReason] = useState('')
  const [decisionError, setDecisionError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  const [route, setRoute] = useState<RouteResponse | null>(null)
  const [now, setNow] = useState(() => Date.now())

  async function refresh(): Promise<void> {
    const [currentOrder, currentTracking] = await Promise.all([
      getOrder(id),
      getOrderTracking(id),
    ])
    setOrder(currentOrder)
    setTracking(currentTracking)
  }

  useEffect(() => {
    let active = true

    async function load() {
      setLoading(true)
      setError(null)

      try {
        const [currentOrder, currentTracking] = await Promise.all([
          getOrder(id),
          getOrderTracking(id),
        ])

        if (active) {
          setOrder(currentOrder)
          setTracking(currentTracking)
        }
      } catch (loadError) {
        if (active) {
          setError(loadError)
        }
      } finally {
        if (active) {
          setLoading(false)
        }
      }
    }

    void load()
    return () => {
      active = false
    }
  }, [id])

  const trackingActive = order ? isActiveOrderStatus(order.status) : false

  useEffect(() => {
    if (!trackingActive) {
      return
    }

    const interval = window.setInterval(() => {
      void Promise.all([getOrder(id), getOrderTracking(id)])
        .then(([currentOrder, currentTracking]) => {
          setOrder(currentOrder)
          setTracking(currentTracking)
        })
        .catch(() => undefined)
    }, 5000)

    return () => window.clearInterval(interval)
  }, [id, trackingActive])

  useEffect(() => {
    const interval = window.setInterval(() => setNow(Date.now()), 30000)
    return () => window.clearInterval(interval)
  }, [])

  async function handleCancel() {
    if (!window.confirm('Cancel this order?')) {
      return
    }

    setActionError(null)
    setSubmitting(true)
    try {
      const result = await cancelOrder(id)
      setNotice(`Order cancelled. Cancellation fee: ${formatMoney(result.fee)}.`)
      await refresh()
    } catch (cancelError) {
      setActionError(cancelError)
    } finally {
      setSubmitting(false)
    }
  }

  async function handleDecision(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const problem = validateDecisionReason(decision, reason)
    setDecisionError(problem)

    if (problem) {
      return
    }

    setActionError(null)
    setSubmitting(true)
    try {
      const updated = await decideSample(id, { decision, reason: reason.trim() || null })
      setOrder(updated)
      setNotice(decision === 'accepted' ? 'Sample accepted.' : 'Sample rejected and the rider was notified.')
      setReason('')
    } catch (decisionErrorValue) {
      setActionError(decisionErrorValue)
    } finally {
      setSubmitting(false)
    }
  }

  if (loading) {
    return (
      <main className="page-shell">
        <p className="text-sm text-muted">Loading order...</p>
      </main>
    )
  }

  if (error || !order) {
    return (
      <main className="page-shell">
        <ErrorPanel error={error ?? new Error('The order was not found.')} title="Could not load this order" />
      </main>
    )
  }

  const sampleDecisionVisible = order.isFlagged
    && order.sampleDecision === 'pending'
    && order.dropoffSite.type === 'hospital'
  const straightDistance = straightLineDistanceMeters(order.pickupSite, order.dropoffSite)
  const distanceLabel = route ? formatDistance(route.distanceMeters) : formatDistance(straightDistance)
  const distanceHint = route ? 'Road distance' : 'Direct distance'
  const driveTimeLabel = route ? formatDriveTime(route.durationSeconds) : 'Not available'
  const timeLeftLabel = ['delivered', 'cancelled'].includes(order.status)
    ? 'Closed'
    : formatTimeLeft(order.deadlineAt, now)
  const timeline = [
    { label: 'Order created', at: order.createdAt },
    { label: 'Rider accepted', at: order.acceptedAt },
    { label: 'Picked up', at: order.pickedUpAt },
    { label: 'In transit', at: order.inTransitAt },
    { label: 'Delivered', at: order.completedAt },
  ]

  return (
    <div className="page-shell space-y-6">
      <header className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <p className="text-xs font-bold tracking-[0.2em] text-ember-deep uppercase">Order detail</p>
          <h1 className="mt-2 font-display text-3xl font-semibold">{order.pickupSite.name} to {order.dropoffSite.name}</h1>
          <p className="mt-1 text-xs text-muted">{order.id}</p>
        </div>
        <div className="flex flex-wrap items-center gap-3">
          {tracking?.simulatedFault ? (
            <span className="chip border-amber/40 bg-amber/15 text-amber-900">{tracking.simulatedFault}</span>
          ) : null}
          <StatusBadge status={order.status} />
          {canCancel(order) ? (
            <button className="button-secondary" type="button" disabled={submitting} onClick={() => void handleCancel()}>
              Cancel order
            </button>
          ) : null}
        </div>
      </header>

      {notice ? <p className="rounded-xl border border-sage/30 bg-sage/15 p-3 text-sm">{notice}</p> : null}
      {actionError ? <ErrorPanel error={actionError} title="The action did not complete" /> : null}

      <section className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <div className="surface p-4">
          <p className="text-xs text-muted">Price</p>
          <p className="mt-1 font-semibold">{formatMoney(order.price)}</p>
        </div>
        <div className="surface p-4">
          <p className="text-xs text-muted">Priority</p>
          <p className="mt-1 font-semibold uppercase">{order.priority}</p>
        </div>
        <div className="surface p-4">
          <p className="text-xs text-muted">Sample</p>
          <p className="mt-1 font-semibold">{order.sampleType.replace('_', ' ')}</p>
        </div>
        <div className="surface p-4">
          <p className="text-xs text-muted">Time left to deadline</p>
          <p className="mt-1 font-semibold">{timeLeftLabel}</p>
          <p className="mt-1 text-xs text-muted">{formatDateTime(order.deadlineAt)}</p>
        </div>
        <div className="surface p-4">
          <p className="text-xs text-muted">{distanceHint}</p>
          <p className="mt-1 font-semibold">{distanceLabel}</p>
        </div>
        <div className="surface p-4">
          <p className="text-xs text-muted">Drive time</p>
          <p className="mt-1 font-semibold">{driveTimeLabel}</p>
        </div>
        <div className="surface p-4">
          <p className="text-xs text-muted">Rider</p>
          <p className="mt-1 font-semibold">{order.riderDisplayName ?? 'Not assigned'}</p>
        </div>
      </section>

      <section className="surface space-y-3 p-5">
        <h2 className="text-xl font-semibold">Sites</h2>
        <div className="grid gap-4 sm:grid-cols-2">
          <div>
            <p className="text-xs font-semibold tracking-wide text-muted uppercase">Pickup</p>
            <p className="mt-1 font-semibold">{order.pickupSite.name}</p>
            <p className="text-sm text-muted">{order.pickupSite.address}</p>
          </div>
          <div>
            <p className="text-xs font-semibold tracking-wide text-muted uppercase">Dropoff</p>
            <p className="mt-1 font-semibold">{order.dropoffSite.name}</p>
            <p className="text-sm text-muted">{order.dropoffSite.address}</p>
          </div>
        </div>
        <MapView
          pickup={order.pickupSite}
          dropoff={order.dropoffSite}
          riderLocation={tracking?.location ?? null}
          onRouteResolved={setRoute}
          showLocationButton={false}
        />
      </section>

      <section className="surface space-y-3 p-5">
        <h2 className="text-xl font-semibold">Handover</h2>
        {order.riderDisplayName ? (
          <p className="text-sm">
            Rider: <span className="font-semibold">{order.riderDisplayName}</span>
          </p>
        ) : (
          <p className="text-sm text-muted">Waiting for a rider to accept this order.</p>
        )}
        {canShowRiderPhone(order) ? (
          <p className="text-sm">
            Rider phone:{' '}
            <a className="font-semibold text-ember-deep hover:underline" href={`tel:${order.riderPhoneNumber}`}>
              {order.riderPhoneNumber}
            </a>
          </p>
        ) : (
          <p className="text-sm text-muted">
            {order.assignedRiderId
              ? 'The rider phone is shared after pickup.'
              : 'The rider phone will appear after pickup.'}
          </p>
        )}
        <p className="text-sm text-muted">
          {tracking?.location
            ? `Rider location updated ${formatDateTime(tracking.location.updatedAt)}.`
            : 'No rider location has been shared yet.'}
        </p>
        {tracking?.simulatedFault ? (
          <p className="text-sm font-semibold text-amber-800">
            {tracking.simulatedFault}
          </p>
        ) : null}
        <p className="text-sm">
          Latest temperature:{' '}
          {order.latestTemperatureC !== null && order.latestTemperatureC !== undefined
            ? `${order.latestTemperatureC.toFixed(1)} °C`
            : 'Not reported yet'}
        </p>
        {order.isFlagged ? (
          <p className="text-sm text-ember-deep">
            Sample flagged at {order.flaggedAt ? formatDateTime(order.flaggedAt) : 'an earlier time'}.
          </p>
        ) : null}
        {order.sampleDecision && order.sampleDecision !== 'pending' ? (
          <div className="text-sm">
            <p className="font-semibold capitalize">Sample {order.sampleDecision}</p>
            {order.sampleDecisionReason ? <p className="text-muted">{order.sampleDecisionReason}</p> : null}
          </div>
        ) : null}
      </section>

      <section className="surface space-y-3 p-5">
        <h2 className="text-xl font-semibold">Timeline</h2>
        <ol className="space-y-3">
          {timeline.map((item) => (
            <li key={item.label} className="flex items-start gap-3">
              <span className={`mt-1.5 h-2.5 w-2.5 rounded-full ${item.at ? 'bg-forest' : 'bg-hairline'}`} />
              <div>
                <p className="text-sm font-semibold">{item.label}</p>
                <p className="text-xs text-muted">{item.at ? formatDateTime(item.at) : 'Pending'}</p>
              </div>
            </li>
          ))}
        </ol>
      </section>

      {sampleDecisionVisible ? (
        <section className="surface p-5">
          <h2 className="text-xl font-semibold">Sample decision</h2>
          <p className="mt-1 text-sm text-muted">Accept or reject the delivered sample as the receiving hospital.</p>
          <form className="mt-4 space-y-4" onSubmit={(event) => void handleDecision(event)}>
            <div>
              <label className="label" htmlFor="sampleDecision">Decision</label>
              <select
                id="sampleDecision"
                className="field"
                value={decision}
                onChange={(event) => setDecision(event.target.value as DecideSampleRequest['decision'])}
              >
                <option value="accepted">Accept</option>
                <option value="rejected">Reject</option>
              </select>
            </div>
            <div>
              <label className="label" htmlFor="sampleDecisionReason">Reason</label>
              <textarea
                id="sampleDecisionReason"
                className="field min-h-24"
                maxLength={256}
                value={reason}
                onChange={(event) => setReason(event.target.value)}
              />
              {decisionError ? <p className="mt-1 text-xs text-ember-deep">{decisionError}</p> : null}
            </div>
            <button className="button-primary" type="submit" disabled={submitting}>
              Submit decision
            </button>
          </form>
        </section>
      ) : null}

    </div>
  )
}
