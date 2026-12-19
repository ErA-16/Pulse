import { useEffect, useState } from 'react'
import { listNotifications, markAllNotificationsRead, markNotificationRead } from '../api/notifications'
import { EmptyState } from '../components/EmptyState'
import { ErrorPanel } from '../components/ErrorPanel'
import { NotificationList } from '../components/NotificationList'
import { Pagination } from '../components/Pagination'
import type { NotificationPageResponse } from '../types/api'

const PAGE_SIZE = 20

export function NotificationsPage() {
  const [page, setPage] = useState(1)
  const [unreadOnly, setUnreadOnly] = useState(false)
  const [result, setResult] = useState<NotificationPageResponse | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<unknown>(null)
  const [actionError, setActionError] = useState<unknown>(null)

  async function load(): Promise<void> {
    setLoading(true)
    setError(null)

    try {
      const nextResult = await listNotifications(page, PAGE_SIZE, unreadOnly)
      setResult(nextResult)
    } catch (loadError) {
      setError(loadError)
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    let active = true
    let inFlight = false

    async function loadPage(showLoading: boolean) {
      if (inFlight) {
        return
      }

      inFlight = true

      if (showLoading) {
        setLoading(true)
        setError(null)
      }

      try {
        const nextResult = await listNotifications(page, PAGE_SIZE, unreadOnly)
        if (active) {
          setResult(nextResult)
          setError(null)
        }
      } catch (loadError) {
        if (active && showLoading) {
          setError(loadError)
        }
      } finally {
        inFlight = false

        if (active && showLoading) {
          setLoading(false)
        }
      }
    }

    function refresh() {
      void loadPage(false)
    }

    function handleVisibilityChange() {
      if (document.visibilityState === 'visible') {
        refresh()
      }
    }

    void loadPage(true)
    const intervalId = window.setInterval(refresh, 5000)
    window.addEventListener('focus', refresh)
    document.addEventListener('visibilitychange', handleVisibilityChange)

    return () => {
      active = false
      window.clearInterval(intervalId)
      window.removeEventListener('focus', refresh)
      document.removeEventListener('visibilitychange', handleVisibilityChange)
    }
  }, [page, unreadOnly])

  async function handleMarkRead(id: string) {
    setActionError(null)
    try {
      await markNotificationRead(id)
      await load()
    } catch (markError) {
      setActionError(markError)
    }
  }

  async function handleMarkAllRead() {
    setActionError(null)
    try {
      await markAllNotificationsRead()
      await load()
    } catch (markError) {
      setActionError(markError)
    }
  }

  return (
    <div className="page-shell space-y-6">
      <header className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <p className="text-xs font-bold tracking-[0.2em] text-ember-deep uppercase">Inbox</p>
          <h1 className="mt-2 font-display text-4xl font-semibold">Notifications</h1>
          {result ? <p className="mt-1 text-sm text-muted">{result.unreadCount} unread</p> : null}
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <label className="flex items-center gap-2 text-sm">
            <input
              type="checkbox"
              checked={unreadOnly}
              onChange={(event) => {
                setPage(1)
                setUnreadOnly(event.target.checked)
              }}
            />
            Unread only
          </label>
          <button className="button-secondary" type="button" onClick={() => void handleMarkAllRead()}>
            Mark all read
          </button>
        </div>
      </header>

      {error ? <ErrorPanel error={error} title="Could not load notifications" /> : null}
      {actionError ? <ErrorPanel error={actionError} title="Could not update notifications" /> : null}
      {loading ? <p className="text-sm text-muted">Loading notifications…</p> : null}

      {!loading && !error && result?.items.length === 0 ? (
        <EmptyState title="No notifications" body="Messages about your orders will appear here." />
      ) : null}

      {!loading && result && result.items.length > 0 ? (
        <div className="space-y-5">
          <NotificationList notifications={result.items} onMarkRead={(id) => void handleMarkRead(id)} />
          <div className="surface p-4">
            <Pagination
              page={page}
              pageSize={PAGE_SIZE}
              totalCount={result.totalCount}
              totalPages={result.totalPages}
              onPageChange={setPage}
            />
          </div>
        </div>
      ) : null}
    </div>
  )
}
