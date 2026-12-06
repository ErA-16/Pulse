import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { listOrders } from '../api/orders'
import { listNotifications } from '../api/notifications'
import { getHospitalSite, isSiteNotFoundError } from '../api/sites'
import { ErrorPanel } from '../components/ErrorPanel'
import { EmptyState } from '../components/EmptyState'
import { OrderCard } from '../components/OrderCard'
import type { HospitalSiteResponse, NotificationResponse, OrderResponse } from '../types/api'

export function DashboardPage() {
  const [orders, setOrders] = useState<OrderResponse[]>([])
  const [notifications, setNotifications] = useState<NotificationResponse[]>([])
  const [unreadCount, setUnreadCount] = useState(0)
  const [site, setSite] = useState<HospitalSiteResponse | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<unknown>(null)

  useEffect(() => {
    let active = true

    async function load() {
      setLoading(true)
      setError(null)

      try {
        const [orderPage, notificationPage, hospitalSite] = await Promise.all([
          listOrders({ page: 1, pageSize: 5 }),
          listNotifications(1, 5, false),
          getHospitalSite().catch((siteError: unknown) => {
            if (isSiteNotFoundError(siteError)) {
              return null
            }

            throw siteError
          }),
        ])

        if (active) {
          setOrders(orderPage.items)
          setNotifications(notificationPage.items)
          setUnreadCount(notificationPage.unreadCount)
          setSite(hospitalSite)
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
  }, [])

  return (
    <div className="page-shell space-y-8">
      <header className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <p className="text-xs font-bold tracking-[0.2em] text-ember-deep uppercase">Hospital dashboard</p>
          <h1 className="mt-2 font-display text-4xl font-semibold">Today’s dispatch</h1>
        </div>
        <Link className="button-primary" to="/app/orders/new">
          Create order
        </Link>
      </header>

      <section className="surface relative overflow-hidden p-6">
        <div className="flex flex-wrap items-center justify-between gap-6">
          <div>
            <p className="text-[11px] font-bold tracking-[0.22em] text-ember-deep uppercase">Dispatch control</p>
            <h2 className="mt-3 font-display text-3xl font-semibold">Ready when your samples are.</h2>
            <p className="mt-3 max-w-xl text-sm text-muted">
              Create an order, follow its route, and act when a sample is flagged.
            </p>
          </div>
          <svg className="w-full max-w-xs" viewBox="0 0 240 90" fill="none" aria-hidden="true">
            <path id="dashboard-route" className="route-draw" d="M5 70C60 75 70 20 125 30S190 75 235 20" stroke="#e4572e" strokeWidth="3" strokeLinecap="round" />
            <circle cx="125" cy="30" r="6" fill="#e9a23b" />
            <circle className="route-marker" r="5" fill="#2e4a3b">
              <animateMotion dur="3s" repeatCount="indefinite" rotate="auto">
                <mpath href="#dashboard-route" />
              </animateMotion>
            </circle>
          </svg>
        </div>
      </section>

      <div className="grid gap-4 sm:grid-cols-3">
        <div className="surface p-5">
          <p className="text-3xl font-display font-semibold">{orders.length}</p>
          <p className="mt-1 text-xs font-bold tracking-[0.14em] text-muted uppercase">Recent orders</p>
        </div>
        <div className="surface p-5">
          <p className="text-3xl font-display font-semibold">{unreadCount}</p>
          <p className="mt-1 text-xs font-bold tracking-[0.14em] text-muted uppercase">Unread alerts</p>
        </div>
        <div className="surface p-5">
          <p className="text-3xl font-display font-semibold">{site ? 'Ready' : 'Action'}</p>
          <p className="mt-1 text-xs font-bold tracking-[0.14em] text-muted uppercase">Dispatch site</p>
        </div>
      </div>

      {error ? <ErrorPanel error={error} /> : null}

      {site ? (
        <div className="surface flex flex-wrap items-center justify-between gap-3 p-5">
          <div>
            <p className="text-xs text-muted">Dispatch site</p>
            <p className="mt-1 font-semibold">{site.name}</p>
            <p className="text-sm text-muted">{site.address}</p>
          </div>
          <Link className="text-sm font-semibold text-ember-deep hover:underline" to="/app/site">
            Edit site
          </Link>
        </div>
      ) : (
        <div className="surface flex flex-wrap items-center justify-between gap-3 border-ember/40 p-5">
          <div>
            <p className="font-semibold">Set your dispatch site</p>
            <p className="mt-1 text-sm text-muted">You need a saved site before you can create an order.</p>
          </div>
          <Link className="button-primary" to="/app/site">
            Add site
          </Link>
        </div>
      )}

      <section className="grid gap-6 lg:grid-cols-[1.4fr_0.6fr]">
        <div className="space-y-4">
          <div className="flex items-center justify-between">
            <h2 className="text-xl font-semibold">Recent orders</h2>
            <Link className="text-sm font-semibold text-ember-deep hover:underline" to="/app/orders">
              View all
            </Link>
          </div>
          {loading ? <p className="text-sm text-muted">Loading orders…</p> : null}
          {!loading && orders.length === 0 ? (
            <EmptyState title="No orders yet" body="Create your first order to see it here." />
          ) : null}
          {!loading && orders.length > 0 ? orders.map((order) => <OrderCard key={order.id} order={order} />) : null}
        </div>

        <div className="space-y-4">
          <div className="flex items-center justify-between">
            <h2 className="text-xl font-semibold">Notifications</h2>
            <Link className="text-sm font-semibold text-ember-deep hover:underline" to="/app/notifications">
              View all
            </Link>
          </div>
          <div className="surface p-5">
            <p className="text-3xl font-display font-semibold">{unreadCount}</p>
            <p className="mt-1 text-sm text-muted">Unread messages</p>
          </div>
          {!loading && notifications.length === 0 ? (
            <div className="surface p-5 text-sm text-muted">No notifications yet.</div>
          ) : null}
          {!loading && notifications.length > 0 ? (
            <div className="space-y-3">
              {notifications.map((notification) => (
                <div key={notification.id} className="surface p-4">
                  <p className="font-semibold">{notification.title}</p>
                  <p className="mt-1 text-sm text-muted">{notification.body}</p>
                </div>
              ))}
            </div>
          ) : null}
        </div>
      </section>
    </div>
  )
}
