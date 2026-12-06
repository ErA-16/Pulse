import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { listOrders } from '../api/orders'
import { EmptyState } from '../components/EmptyState'
import { ErrorPanel } from '../components/ErrorPanel'
import { OrderCard } from '../components/OrderCard'
import { Pagination } from '../components/Pagination'
import type { OrderListFilters, OrderResponse } from '../types/api'

const ORDERS_POLL_MS = 5000

const statusOptions: Array<{ value: OrderListFilters['status']; label: string }> = [
  { value: '', label: 'All statuses' },
  { value: 'pending', label: 'Pending' },
  { value: 'offered', label: 'Offered' },
  { value: 'accepted', label: 'Accepted' },
  { value: 'picked_up', label: 'Picked up' },
  { value: 'in_transit', label: 'In transit' },
  { value: 'delivered', label: 'Delivered' },
  { value: 'delivery_failed', label: 'Delivery failed' },
  { value: 'cancel_requested', label: 'Cancel requested' },
  { value: 'cancelled', label: 'Cancelled' },
  { value: 'sla_breached', label: 'SLA breached' },
]

export function OrdersPage() {
  const [filters, setFilters] = useState<OrderListFilters>({ page: 1, pageSize: 20, status: '', from: '', to: '' })
  const [applied, setApplied] = useState<OrderListFilters>(filters)
  const [orders, setOrders] = useState<OrderResponse[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [loading, setLoading] = useState(true)
  const [filterError, setFilterError] = useState<string | null>(null)
  const [error, setError] = useState<unknown>(null)
  const [refreshing, setRefreshing] = useState(false)
  const [refreshError, setRefreshError] = useState(false)
  const [reloadKey, setReloadKey] = useState(0)

  useEffect(() => {
    let active = true

    async function load() {
      setLoading(true)
      setError(null)
      setRefreshError(false)

      try {
        const page = await listOrders(applied)
        if (active) {
          setOrders(page.items)
          setTotalCount(page.totalCount)
          setTotalPages(page.totalPages)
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
  }, [applied, reloadKey])

  useEffect(() => {
    let active = true

    const timer = window.setInterval(() => {
      setRefreshing(true)

      listOrders(applied)
        .then((page) => {
          if (active) {
            setOrders(page.items)
            setTotalCount(page.totalCount)
            setTotalPages(page.totalPages)
            setError(null)
            setRefreshError(false)
          }
        })
        .catch(() => {
          if (active) {
            setRefreshError(true)
          }
        })
        .finally(() => {
          if (active) {
            setRefreshing(false)
          }
        })
    }, ORDERS_POLL_MS)

    return () => {
      active = false
      window.clearInterval(timer)
    }
  }, [applied])

  function applyFilters(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setFilterError(null)

    const fromDate = filters.from ? new Date(filters.from) : null
    const toDate = filters.to ? new Date(filters.to) : null

    if ((fromDate && Number.isNaN(fromDate.getTime())) || (toDate && Number.isNaN(toDate.getTime()))) {
      setFilterError('Enter valid dates.')
      return
    }

    if (fromDate && toDate && fromDate > toDate) {
      setFilterError('The start date must not be later than the end date.')
      return
    }

    setApplied({
      page: 1,
      pageSize: filters.pageSize,
      status: filters.status,
      from: fromDate ? fromDate.toISOString() : '',
      to: toDate ? toDate.toISOString() : '',
    })
  }

  function changePage(page: number) {
    setFilters({ ...filters, page })
    setApplied({ ...applied, page })
  }

  function changePageSize(pageSize: number) {
    setFilters({ ...filters, pageSize, page: 1 })
    setApplied({ ...applied, pageSize, page: 1 })
  }

  return (
    <div className="page-shell space-y-6">
      <header className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <p className="text-xs font-bold tracking-[0.2em] text-ember-deep uppercase">Dispatch history</p>
          <h1 className="mt-2 font-display text-4xl font-semibold">Orders</h1>
          <p className="mt-2 text-sm text-muted">Every sample move, from request to delivery.</p>
        </div>
        <Link className="button-primary" to="/app/orders/new">
          New order
        </Link>
      </header>

      <div className="surface flex flex-wrap items-center gap-6 p-5">
        <div>
          <p className="text-3xl font-display font-semibold">{totalCount}</p>
          <p className="mt-1 text-xs font-bold tracking-[0.14em] text-muted uppercase">Orders in view</p>
        </div>
        <div className="hidden h-12 w-px bg-hairline sm:block" />
        <div>
          <p className="font-semibold">
            {refreshing ? 'Updating…' : refreshError ? 'Refresh failed' : 'Live'}
          </p>
          <p className="mt-1 text-xs text-muted">List status · checks every 5 seconds</p>
        </div>
      </div>

      <form className="surface grid gap-4 p-5 sm:grid-cols-2 lg:grid-cols-5" onSubmit={applyFilters}>
        <div>
          <label className="label" htmlFor="statusFilter">Status</label>
          <select
            id="statusFilter"
            className="field"
            value={filters.status ?? ''}
            onChange={(event) => setFilters({ ...filters, status: event.target.value as OrderListFilters['status'] })}
          >
            {statusOptions.map((option) => (
              <option key={option.value ?? 'all'} value={option.value}>
                {option.label}
              </option>
            ))}
          </select>
        </div>
        <div>
          <label className="label" htmlFor="fromFilter">From</label>
          <input
            id="fromFilter"
            className="field"
            type="datetime-local"
            value={filters.from ?? ''}
            onChange={(event) => setFilters({ ...filters, from: event.target.value })}
          />
        </div>
        <div>
          <label className="label" htmlFor="toFilter">To</label>
          <input
            id="toFilter"
            className="field"
            type="datetime-local"
            value={filters.to ?? ''}
            onChange={(event) => setFilters({ ...filters, to: event.target.value })}
          />
        </div>
        <div>
          <label className="label" htmlFor="pageSize">Rows per page</label>
          <select
            id="pageSize"
            className="field"
            value={filters.pageSize}
            onChange={(event) => changePageSize(Number(event.target.value))}
          >
            <option value={20}>20</option>
            <option value={50}>50</option>
            <option value={100}>100</option>
          </select>
        </div>
        <div className="flex items-end">
          <button className="button-primary w-full" type="submit">
            Apply filters
          </button>
        </div>
        {filterError ? <p className="text-sm text-ember-deep sm:col-span-2 lg:col-span-5">{filterError}</p> : null}
      </form>

      {error ? (
        <ErrorPanel
          error={error}
          title="Could not load orders"
          onRetry={() => setReloadKey((current) => current + 1)}
        />
      ) : null}
      {refreshError && !error ? (
        <p className="text-sm text-ember-deep">Could not refresh just now. Showing the last list we received.</p>
      ) : null}
      {loading ? <p className="text-sm text-muted">Loading orders…</p> : null}

      {!loading && !error && orders.length === 0 ? (
        <EmptyState title="No orders found" body="Try different filters or create a new order." />
      ) : null}

      {!loading && orders.length > 0 ? (
        <div className="space-y-4">
          {orders.map((order) => <OrderCard key={order.id} order={order} />)}
          <div className="surface p-4">
            <Pagination
              page={applied.page}
              pageSize={applied.pageSize}
              totalCount={totalCount}
              totalPages={totalPages}
              onPageChange={changePage}
            />
          </div>
        </div>
      ) : null}
    </div>
  )
}
