import { useEffect, useRef, useState } from 'react'
import { NavLink, Outlet, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth/AuthProvider'
import { listNotifications, markNotificationRead } from '../api/notifications'
import type { NotificationResponse } from '../types/api'

const NOTIFICATION_POLL_MS = 5000

function linkClass({ isActive }: { isActive: boolean }): string {
  return `rounded-full px-3 py-1.5 text-sm font-medium transition-colors ${
    isActive ? 'bg-ink text-paper shadow-sm' : 'text-muted hover:bg-cream hover:text-ink'
  }`
}

export function AppShell() {
  const { session, signOut } = useAuth()
  const navigate = useNavigate()
  const [notifications, setNotifications] = useState<NotificationResponse[]>([])
  const seenIdsRef = useRef(new Set<string>())
  const dismissedIdsRef = useRef(new Set<string>())
  const baselineLoadedRef = useRef(false)

  useEffect(() => {
    let active = true

    async function refresh() {
      try {
        const page = await listNotifications(1, 3, true)
        if (!active) {
          return
        }

        if (!baselineLoadedRef.current) {
          for (const item of page.items) {
            seenIdsRef.current.add(item.id)
          }

          baselineLoadedRef.current = true
          return
        }

        const fresh = page.items.filter((item) =>
          !seenIdsRef.current.has(item.id) && !dismissedIdsRef.current.has(item.id))

        if (fresh.length === 0) {
          return
        }

        for (const item of fresh) {
          seenIdsRef.current.add(item.id)
        }

        setNotifications((current) => [...fresh, ...current].slice(0, 3))
      } catch {
        return
      }
    }

    void refresh()
    const timer = window.setInterval(() => void refresh(), NOTIFICATION_POLL_MS)

    return () => {
      active = false
      window.clearInterval(timer)
    }
  }, [])

  function dismissNotification(id: string) {
    dismissedIdsRef.current.add(id)
    setNotifications((current) => current.filter((item) => item.id !== id))
  }

  function openNotification(notification: NotificationResponse) {
    void markNotificationRead(notification.id).catch(() => undefined)
    dismissNotification(notification.id)
    navigate(notification.orderId ? `/app/orders/${notification.orderId}` : '/app/notifications')
  }

  return (
    <div className="min-h-screen bg-cream">
      <header className="sticky top-0 z-30 border-b border-hairline bg-paper/95 backdrop-blur">
        <div className="mx-auto flex w-full max-w-6xl flex-wrap items-center gap-3 px-4 py-3 sm:px-6 lg:px-8">
          <NavLink to="/app" className="flex items-center gap-2 font-display text-xl font-semibold">
            <svg className="size-8" viewBox="0 0 40 40" fill="none" aria-hidden="true">
              <rect width="40" height="40" rx="12" fill="#2e4a3b" />
              <path d="M6 22h6l3.5-9 5 17 4.5-12 3 4H34" stroke="#fffcf7" strokeWidth="3" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
            <span>Pulse</span>
          </NavLink>
          <span className="hidden rounded-full bg-cream px-3 py-1 text-[10px] font-bold tracking-[0.14em] text-muted uppercase md:block">
            Hospital console
          </span>
          <nav className="flex flex-1 flex-wrap items-center gap-1" aria-label="Main navigation">
            <NavLink to="/app" end className={linkClass}>
              Dashboard
            </NavLink>
            <NavLink to="/app/site" className={linkClass}>
              Site
            </NavLink>
            <NavLink to="/app/orders/new" className={linkClass}>
              New order
            </NavLink>
            <NavLink to="/app/orders" end className={linkClass}>
              Orders
            </NavLink>
            <NavLink to="/app/notifications" className={linkClass}>
              Notifications
            </NavLink>
          </nav>
          <div className="flex items-center gap-3">
            <span className="hidden items-center gap-2 text-xs text-muted sm:flex">
              <span className="size-1.5 rounded-full bg-sage" />
              {session.userName ?? 'Hospital account'}
            </span>
            <button type="button" className="button-secondary py-1.5" onClick={() => void signOut()}>
              Sign out
            </button>
          </div>
        </div>
      </header>

      <div className="pointer-events-none fixed top-20 right-4 z-50 flex w-[min(24rem,calc(100vw-2rem))] flex-col gap-3 sm:right-6">
        {notifications.map((notification) => (
          <div
            key={notification.id}
            className="pointer-events-auto rounded-2xl border border-forest/30 bg-paper p-4 shadow-xl"
            role="status"
          >
            <div className="flex items-start justify-between gap-3">
              <div>
                <p className="font-semibold text-ink">{notification.title}</p>
                <p className="mt-1 text-sm text-muted">{notification.body}</p>
                <p className="mt-1 text-[11px] text-muted">
                  {new Date(notification.createdAt).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}
                </p>
              </div>
              <button
                className="text-sm font-bold text-muted hover:text-ink"
                type="button"
                aria-label="Close notification"
                onClick={() => dismissNotification(notification.id)}
              >
                ×
              </button>
            </div>
            <button
              className="button-secondary mt-3 px-3 py-1.5"
              type="button"
              onClick={() => openNotification(notification)}
            >
              {notification.orderId ? 'Open order' : 'Open notifications'}
            </button>
          </div>
        ))}
      </div>

      <main>
        <Outlet />
      </main>
    </div>
  )
}
