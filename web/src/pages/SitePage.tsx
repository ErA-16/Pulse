import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { getHospitalSite, isSiteNotFoundError, saveHospitalSite } from '../api/sites'
import { ErrorPanel } from '../components/ErrorPanel'
import { MapView } from '../components/MapView'
import type { HospitalSiteResponse } from '../types/api'

interface SiteForm {
  name: string
  address: string
  latitude: string
  longitude: string
}

type SiteFormErrors = Partial<Record<keyof SiteForm, string>>

const emptyForm: SiteForm = { name: '', address: '', latitude: '', longitude: '' }

function validate(form: SiteForm): SiteFormErrors {
  const errors: SiteFormErrors = {}
  const name = form.name.trim()
  const address = form.address.trim()
  const latitude = Number(form.latitude)
  const longitude = Number(form.longitude)

  if (name.length < 1 || name.length > 128) {
    errors.name = 'Enter a site name up to 128 characters.'
  }

  if (address.length < 1 || address.length > 256) {
    errors.address = 'Enter an address up to 256 characters.'
  }

  if (form.latitude.trim() === '' || !Number.isFinite(latitude) || latitude < -90 || latitude > 90) {
    errors.latitude = 'Use your current location to choose the site.'
  }

  if (form.longitude.trim() === '' || !Number.isFinite(longitude) || longitude < -180 || longitude > 180) {
    errors.longitude = 'Use your current location to choose the site.'
  }

  return errors
}

function isCooldownActive(site: HospitalSiteResponse | null): boolean {
  if (!site?.nextLocationChangeAt) {
    return false
  }

  return new Date(site.nextLocationChangeAt).getTime() > Date.now()
}

export function SitePage() {
  const [site, setSite] = useState<HospitalSiteResponse | null>(null)
  const [form, setForm] = useState<SiteForm>(emptyForm)
  const [errors, setErrors] = useState<SiteFormErrors>({})
  const [loadError, setLoadError] = useState<unknown>(null)
  const [saveError, setSaveError] = useState<unknown>(null)
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [locating, setLocating] = useState(false)
  const [locationError, setLocationError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)

  useEffect(() => {
    let active = true

    async function load() {
      setLoading(true)
      setLoadError(null)

      try {
        const currentSite = await getHospitalSite().catch((error: unknown) => {
          if (isSiteNotFoundError(error)) {
            return null
          }

          throw error
        })

        if (active) {
          setSite(currentSite)
          setForm(currentSite ? {
            name: currentSite.name,
            address: currentSite.address,
            latitude: String(currentSite.latitude),
            longitude: String(currentSite.longitude),
          } : emptyForm)
        }
      } catch (error) {
        if (active) {
          setLoadError(error)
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

  const locationLocked = isCooldownActive(site)
  const latitude = Number(form.latitude)
  const longitude = Number(form.longitude)
  const hasPoint = form.latitude.trim() !== ''
    && form.longitude.trim() !== ''
    && Number.isFinite(latitude)
    && Number.isFinite(longitude)
    && latitude >= -90
    && latitude <= 90
    && longitude >= -180
    && longitude <= 180

  function setPoint(latitude: number, longitude: number) {
    setForm((current) => ({
      ...current,
      latitude: latitude.toFixed(6),
      longitude: longitude.toFixed(6),
    }))
    setErrors((current) => ({ ...current, latitude: undefined, longitude: undefined }))
    setLocationError(null)
  }

  function useMyLocation() {
    if (locationLocked) {
      return
    }

    if (!navigator.geolocation || !window.isSecureContext) {
      setLocationError('Could not get your location. Check your browser and device location settings, then try again.')
      return
    }

    setLocating(true)
    setLocationError(null)
    navigator.geolocation.getCurrentPosition(
      (position) => {
        setPoint(position.coords.latitude, position.coords.longitude)
        setLocating(false)
      },
      () => {
        setLocationError('Could not get your location. Check your browser and device location settings, then try again.')
        setLocating(false)
      },
      { enableHighAccuracy: true, timeout: 10000, maximumAge: 0 },
    )
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const nextErrors = validate(form)
    setErrors(nextErrors)
    setSaveError(null)
    setNotice(null)

    if (Object.keys(nextErrors).length > 0) {
      return
    }

    setSaving(true)
    try {
      const saved = await saveHospitalSite({
        name: form.name.trim(),
        address: form.address.trim(),
        latitude,
        longitude,
      })
      setSite(saved)
      setNotice('Site saved.')
    } catch (error) {
      setSaveError(error)
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="page-shell">
      <div className="mx-auto max-w-5xl">
        <p className="text-xs font-bold tracking-[0.2em] text-ember-deep uppercase">Dispatch configuration</p>
        <h1 className="mt-2 font-display text-4xl font-semibold">Hospital site</h1>
        <p className="mt-2 max-w-2xl text-sm text-muted">
          Add the address, then use your current location to place the site. This is the fixed delivery point for your orders. Coordinates can be changed once every 72 hours.
        </p>

        {loading ? <p className="mt-6 text-sm text-muted">Loading site...</p> : null}
        {loadError ? <div className="mt-6"><ErrorPanel error={loadError} title="Could not load your site" /></div> : null}

        {!loading && !loadError ? (
          <form className="mt-8 grid gap-6 lg:grid-cols-[minmax(0,1fr)_360px]" onSubmit={(event) => void handleSubmit(event)} noValidate>
            <div className="surface space-y-5 p-6">
              {saveError ? <ErrorPanel error={saveError} title="Could not save the site" /> : null}
              {notice ? <p className="rounded-xl border border-sage/30 bg-sage/15 p-3 text-sm">{notice}</p> : null}
              {locationLocked ? (
                <p className="rounded-xl border border-amber/40 bg-amber/15 p-3 text-sm">
                  Coordinates are locked until {new Date(site?.nextLocationChangeAt ?? '').toLocaleString()}.
                </p>
              ) : null}

              <div>
                <label className="label" htmlFor="siteName">Site name</label>
                <input
                  id="siteName"
                  className="field"
                  maxLength={128}
                  value={form.name}
                  onChange={(event) => setForm({ ...form, name: event.target.value })}
                />
                {errors.name ? <p className="mt-1 text-xs text-ember-deep">{errors.name}</p> : null}
              </div>

              <div>
                <label className="label" htmlFor="siteAddress">Address</label>
                <textarea
                  id="siteAddress"
                  className="field min-h-24"
                  maxLength={256}
                  value={form.address}
                  onChange={(event) => setForm({ ...form, address: event.target.value })}
                />
                {errors.address ? <p className="mt-1 text-xs text-ember-deep">{errors.address}</p> : null}
              </div>

              <div className="rounded-2xl border border-hairline bg-cream/70 p-4">
                <div className="flex flex-wrap items-center justify-between gap-3">
                  <div>
                    <p className="font-semibold">Dispatch point</p>
                    <p className="mt-1 text-xs text-muted">Use your current location to place the site. You can still move and zoom the map.</p>
                  </div>
                  <button
                    type="button"
                    className="button-secondary px-3 py-1.5"
                    disabled={locating || locationLocked}
                    onClick={useMyLocation}
                  >
                    {locating ? 'Finding...' : 'Use my current location'}
                  </button>
                </div>

                {locationError ? <p className="mt-3 text-xs text-ember-deep">{locationError}</p> : null}

                <p className="mt-3 text-xs text-muted">
                  {hasPoint
                    ? `Selected ${latitude.toFixed(5)}, ${longitude.toFixed(5)}.`
                    : 'No point selected yet. Use your current location to choose one.'}
                </p>

                {errors.latitude || errors.longitude ? (
                  <p className="mt-3 text-xs text-ember-deep">{errors.latitude ?? errors.longitude}</p>
                ) : null}
              </div>

              <button className="button-primary" type="submit" disabled={saving}>
                {saving ? 'Saving...' : site ? 'Save changes' : 'Add site'}
              </button>
            </div>

            <aside className="surface p-4">
              <div className="flex items-center justify-between gap-3">
                <p className="font-semibold">Map preview</p>
                <span className="rounded-full bg-cream px-3 py-1 text-[10px] font-bold tracking-[0.14em] text-muted uppercase">
                  Hospital site
                </span>
              </div>
              <div className="mt-4">
                <MapView
                  pickup={hasPoint ? { name: form.name || 'Hospital site', latitude, longitude } : undefined}
                  onPickLocation={locationLocked ? undefined : setPoint}
                  showLocationButton={false}
                />
                <p className="mt-2 text-xs text-muted">
                  {locationLocked ? 'The pin is locked until the 72-hour wait ends.' : 'Use the button above to set the site. The map is for viewing only.'}
                </p>
              </div>
            </aside>
          </form>
        ) : null}
      </div>
    </div>
  )
}
