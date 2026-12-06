import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { createOrder, formatMoney, getOrderQuote, newIdempotencyKey } from '../api/orders'
import { getHospitalSite, getPublicSites, isSiteNotFoundError } from '../api/sites'
import { errorMessage } from '../api/client'
import { ErrorPanel } from '../components/ErrorPanel'
import { MapView } from '../components/MapView'
import type {
  CreateOrderRequest,
  HospitalSiteResponse,
  OrderQuoteResponse,
  Priority,
  SampleType,
  SiteSummary,
} from '../types/api'

const PAGE_SIZE = 20

const PRIORITY_DESCRIPTIONS: Record<Priority, string> = {
  routine: 'Lowest price. Longest wait.',
  urgent: 'Faster delivery for a higher price.',
  stat: 'Fastest delivery. Highest price.',
}

function formatDeadline(minutes: number): string {
  if (minutes < 60) {
    return `${minutes} min`
  }

  const hours = minutes / 60
  return Number.isInteger(hours) ? `${hours} hr` : `${hours.toFixed(1)} hr`
}

function validateOrder(
ownSite: HospitalSiteResponse | null, pickupSiteId: string): string | null {
  if (!ownSite) {
    return 'Save your hospital site before creating an order.'
  }

  if (!pickupSiteId) {
    return 'Choose a pickup site.'
  }

  if (pickupSiteId === ownSite.id) {
    return 'Choose a pickup site other than your own hospital site.'
  }

  return null
}

export function NewOrderPage() {
  const navigate = useNavigate()
  const [ownSite, setOwnSite] = useState<HospitalSiteResponse | null>(null)
  const [publicSites, setPublicSites] = useState<SiteSummary[]>([])
  const [page, setPage] = useState(1)
  const [totalPages, setTotalPages] = useState(1)
  const [selectedSiteId, setSelectedSiteId] = useState('')
  const [priority, setPriority] = useState<Priority>('routine')
  const [sampleType, setSampleType] = useState<SampleType>('blood')
  const [loading, setLoading] = useState(true)
  const [submitting, setSubmitting] = useState(false)
  const [validationError, setValidationError] = useState<string | null>(null)
  const [error, setError] = useState<unknown>(null)
  const [quote, setQuote] = useState<OrderQuoteResponse | null>(null)
  const [quoteLoading, setQuoteLoading] = useState(false)
  const [quoteError, setQuoteError] = useState<string | null>(null)
  const keyRef = useRef(newIdempotencyKey())
  const fingerprintRef = useRef('')
  const quoteRequestRef = useRef(0)
  const selectedSite = publicSites.find((site) => site.id === selectedSiteId) ?? null
  const pickup = selectedSite
  const dropoff = ownSite
  const selectedQuoteOption = quote?.options.find((option) => option.priority === priority) ?? null
  const quoteReady = Boolean(quote && selectedQuoteOption && !quoteLoading && !quoteError && !loading)

  useEffect(() => {
    let active = true

    async function load() {
      setLoading(true)
      setError(null)

      try {
        const [site, sites] = await Promise.all([
          getHospitalSite().catch((siteError: unknown) => {
            if (isSiteNotFoundError(siteError)) {
              return null
            }

            throw siteError
          }),
          getPublicSites(page, PAGE_SIZE),
        ])

        if (active) {
          setOwnSite(site)
          setPublicSites(sites.items)
          setTotalPages(sites.totalPages)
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
  }, [page])

  async function loadQuote(pickupSiteId: string, dropoffSiteId: string) {
    const requestId = ++quoteRequestRef.current
    setQuote(null)
    setQuoteError(null)

    if (!pickupSiteId || !dropoffSiteId) {
      setQuoteLoading(false)
      return
    }

    setQuoteLoading(true)

    try {
      const response = await getOrderQuote(pickupSiteId, dropoffSiteId)
      if (requestId === quoteRequestRef.current) {
        setQuote(response)
      }
    } catch (quoteFailure) {
      if (requestId === quoteRequestRef.current) {
        setQuoteError(errorMessage(quoteFailure))
      }
    } finally {
      if (requestId === quoteRequestRef.current) {
        setQuoteLoading(false)
      }
    }
  }

  function handlePickupChange(siteId: string) {
    setSelectedSiteId(siteId)
    void loadQuote(siteId, ownSite?.id ?? '')
  }

  function retryQuote() {
    void loadQuote(selectedSiteId, ownSite?.id ?? '')
  }

  function changeSitePage(nextPage: number) {
    setPage(nextPage)
    setSelectedSiteId('')
    void loadQuote('', ownSite?.id ?? '')
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError(null)

    const problem = validateOrder(ownSite, selectedSiteId)
    setValidationError(problem)

    if (problem || !ownSite) {
      return
    }

    if (!quoteReady) {
      setValidationError('Wait for the price and deadline before creating the order.')
      return
    }

    const request: CreateOrderRequest = {
      pickupSiteId: selectedSiteId,
      dropoffSiteId: ownSite.id,
      priority,
      sampleType,
    }
    const fingerprint = JSON.stringify(request)

    if (fingerprintRef.current !== fingerprint) {
      keyRef.current = newIdempotencyKey()
      fingerprintRef.current = fingerprint
    }

    setSubmitting(true)
    try {
      const created = await createOrder(request, keyRef.current)
      navigate(`/app/orders/${created.id}`, { replace: true })
    } catch (submitError) {
      setError(submitError)
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <div className="page-shell">
      <div className="mx-auto max-w-5xl">
        <p className="text-xs font-bold tracking-[0.2em] text-ember-deep uppercase">New dispatch</p>
        <h1 className="mt-2 font-display text-4xl font-semibold">Create an order</h1>
        <p className="mt-2 text-sm text-muted">
          Choose where the sample is picked up. Your saved hospital site is the drop-off. Price and deadline are calculated by the server.
        </p>

        {error ? <div className="mt-6"><ErrorPanel error={error} title="Could not create the order" /></div> : null}

        {!loading && !ownSite ? (
          <div className="surface mt-6 flex flex-wrap items-center justify-between gap-3 border-ember/40 p-5">
            <div>
              <p className="font-semibold">No saved site</p>
              <p className="mt-1 text-sm text-muted">Add your hospital site before dispatching a sample.</p>
            </div>
            <Link className="button-primary" to="/app/site">
              Add site
            </Link>
          </div>
        ) : null}

        {!loading && ownSite ? (
          <form className="mt-8 grid gap-6 lg:grid-cols-[minmax(0,1fr)_360px]" onSubmit={(event) => void handleSubmit(event)} noValidate>
            <div className="surface space-y-6 p-6">
              <div className="rounded-xl bg-cream p-4">
                <p className="text-xs text-muted">Drop-off site</p>
                <p className="mt-1 font-semibold">{ownSite.name}</p>
                <p className="text-sm text-muted">{ownSite.address}</p>
              </div>

              <div>
                <label className="label" htmlFor="publicSite">Pickup site</label>
                <select
                  id="publicSite"
                  className="field"
                  value={selectedSiteId}
                  onChange={(event) => handlePickupChange(event.target.value)}
                >
                  <option value="">Choose a pickup site</option>
                  {publicSites.map((site) => (
                    <option key={site.id} value={site.id}>
                      {site.name} - {site.address}
                    </option>
                  ))}
                </select>
              <div className="mt-3 flex items-center gap-3">
                <button
                  type="button"
                  className="button-secondary px-3 py-1.5"
                  disabled={page <= 1}
                  onClick={() => changeSitePage(page - 1)}
                >
                  Previous sites
                </button>
                <span className="text-xs text-muted">Page {page} of {Math.max(totalPages, 1)}</span>
                <button
                  type="button"
                  className="button-secondary px-3 py-1.5"
                  disabled={page >= totalPages}
                  onClick={() => changeSitePage(page + 1)}
                >
                  Next sites
                </button>
              </div>
            </div>

            <div>
              <p className="label">Priority, price, and deadline</p>
              {quoteLoading ? <p className="text-sm text-muted">Checking prices...</p> : null}
              {quoteError ? (
                <div className="rounded-2xl border border-ember/40 bg-ember/10 p-4 text-sm text-ember-deep" role="alert">
                  <p className="font-semibold">Could not check prices</p>
                  <p className="mt-1">{quoteError}</p>
                  <button
                    className="button-secondary mt-3 px-3 py-1.5"
                    type="button"
                    onClick={retryQuote}
                  >
                    Try again
                  </button>
                </div>
              ) : null}
              {!quoteLoading && !quoteError && !quote ? (
                <p className="text-sm text-muted">Choose a pickup site to see the prices.</p>
              ) : null}
              {quote ? (
                <div className="mt-2 grid gap-3">
                  {quote.options.map((option) => (
                    <button
                      key={option.priority}
                      className={`rounded-xl border p-3 text-left transition ${
                        priority === option.priority
                          ? 'border-ember bg-ember/5'
                          : 'border-hairline bg-white hover:border-ember/50'
                      }`}
                      type="button"
                      aria-pressed={priority === option.priority}
                      onClick={() => setPriority(option.priority)}
                    >
                      <span className="flex flex-wrap items-center justify-between gap-2">
                        <span className="text-sm font-bold uppercase">{option.priority}</span>
                        <span className="text-sm font-bold">{formatMoney(option.price)}</span>
                      </span>
                      <span className="mt-1 block text-xs text-muted">
                        {formatDeadline(option.deadlineMinutes)} deadline
                      </span>
                      <span className="mt-1 block text-xs text-muted">{PRIORITY_DESCRIPTIONS[option.priority]}</span>
                    </button>
                  ))}
                </div>
              ) : null}
              <p className="mt-2 text-xs text-muted">
                The deadline starts when the order is created. The drive time on the map is only an estimate.
              </p>
            </div>

            {selectedQuoteOption && quote ? (
              <div className="rounded-xl border border-hairline bg-cream/60 p-4">
                <p className="font-semibold">Price breakdown for {priority}</p>
                <dl className="mt-3 grid gap-2 text-sm">
                  <div className="flex justify-between gap-4">
                    <dt className="text-muted">Base fee</dt>
                    <dd className="font-semibold">{formatMoney(quote.baseFeeNgn)}</dd>
                  </div>
                  <div className="flex justify-between gap-4">
                    <dt className="text-muted">Distance fee</dt>
                    <dd className="font-semibold">{formatMoney(quote.distanceFeeNgn)}</dd>
                  </div>
                  <div className="flex justify-between gap-4">
                    <dt className="text-muted">Priority multiplier</dt>
                    <dd className="font-semibold">{selectedQuoteOption.multiplier}x</dd>
                  </div>
                  <div className="flex justify-between gap-4">
                    <dt className="text-muted">Deadline</dt>
                    <dd className="font-semibold">{formatDeadline(selectedQuoteOption.deadlineMinutes)}</dd>
                  </div>
                  <div className="flex justify-between gap-4 border-t border-hairline pt-2">
                    <dt className="font-semibold">Total</dt>
                    <dd className="font-bold text-ember-deep">{formatMoney(selectedQuoteOption.price)}</dd>
                  </div>
                </dl>
              </div>
            ) : null}

            <div>
              <label className="label" htmlFor="sampleType">Sample type</label>
              <select
                id="sampleType"
                className="field"
                value={sampleType}
                onChange={(event) => setSampleType(event.target.value as SampleType)}
              >
                <option value="blood">Blood</option>
                <option value="lab_sample">Lab sample</option>
                <option value="other">Other</option>
              </select>
            </div>

              {validationError ? <p className="text-sm text-ember-deep">{validationError}</p> : null}
              <button className="button-primary" type="submit" disabled={submitting || !quoteReady}>
                {submitting ? 'Creating order...' : 'Create order'}
              </button>
            </div>

            <aside className="surface h-fit p-4">
              <div className="flex items-center justify-between gap-3">
                <p className="font-semibold">Route preview</p>
                <span className="rounded-full bg-cream px-3 py-1 text-[10px] font-bold tracking-[0.14em] text-muted uppercase">
                  Lagos
                </span>
              </div>
              {pickup && dropoff ? (
                <div className="mt-4">
                  <MapView pickup={pickup} dropoff={dropoff} showLocationButton={false} />
                </div>
              ) : (
                <div className="mt-4 flex h-80 items-center justify-center rounded-2xl border border-dashed border-hairline bg-cream/60 p-6 text-center text-sm text-muted">
                  Choose a pickup site to see the route.
                </div>
              )}
            </aside>
          </form>
        ) : null}
      </div>
    </div>
  )
}
