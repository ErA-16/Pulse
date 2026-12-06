import { useEffect, useRef, useState } from 'react'
import {
  LngLatBounds,
  Map as MapLibreMap,
  Marker as MapLibreMarker,
  setWorkerUrl,
} from 'maplibre-gl'
import type { GeoJSONSource } from 'maplibre-gl'
import workerUrl from 'maplibre-gl/dist/maplibre-gl-worker.mjs?worker&url'
import 'maplibre-gl/dist/maplibre-gl.css'
import { formatDistance, formatDriveTime, getDrivingRoute } from '../api/routes'
import type { RouteCoordinate, RouteResponse, TrackingPoint } from '../types/api'

setWorkerUrl(workerUrl)

interface MapPlace {
  name: string
  latitude: number
  longitude: number
}

interface MapViewProps {
  pickup?: MapPlace
  dropoff?: MapPlace
  riderLocation?: TrackingPoint | null
  onPickLocation?: (latitude: number, longitude: number) => void
  pickOnMapClick?: boolean
  onRouteResolved?: (route: RouteResponse | null) => void
  showLocationButton?: boolean
}

const routeSourceId = 'pulse-route'
const routeLayerId = 'pulse-route-line'

function nearestPointOnRoute(route: RouteResponse | null, point: TrackingPoint): RouteCoordinate | null {
  if (!route || route.geometry.length < 2) {
    return null
  }

  let bestPoint: RouteCoordinate | null = null
  let bestDistance = Number.POSITIVE_INFINITY

  for (let index = 1; index < route.geometry.length; index++) {
    const start = route.geometry[index - 1]
    const end = route.geometry[index]
    const segmentX = end.longitude - start.longitude
    const segmentY = end.latitude - start.latitude
    const segmentLengthSquared = segmentX * segmentX + segmentY * segmentY
    const pointX = point.longitude - start.longitude
    const pointY = point.latitude - start.latitude
    const progress = segmentLengthSquared === 0
      ? 0
      : Math.min(1, Math.max(0, (pointX * segmentX + pointY * segmentY) / segmentLengthSquared))
    const snappedLongitude = start.longitude + segmentX * progress
    const snappedLatitude = start.latitude + segmentY * progress
    const deltaLongitude = point.longitude - snappedLongitude
    const deltaLatitude = point.latitude - snappedLatitude
    const distance = deltaLongitude * deltaLongitude + deltaLatitude * deltaLatitude

    if (distance < bestDistance) {
      bestDistance = distance
      bestPoint = { latitude: snappedLatitude, longitude: snappedLongitude }
    }
  }

  return bestPoint
}

export function MapView({
  pickup,
  dropoff,
  riderLocation,
  onPickLocation,
  pickOnMapClick = false,
  onRouteResolved,
  showLocationButton = true,
}: MapViewProps) {
  const containerRef = useRef<HTMLDivElement>(null)
  const mapRef = useRef<MapLibreMap | null>(null)
  const markersRef = useRef<MapLibreMarker[]>([])
  const lastFitKeyRef = useRef('')
  const onPickLocationRef = useRef(onPickLocation)
  const onRouteResolvedRef = useRef(onRouteResolved)
  const [ready, setReady] = useState(false)
  const [locationError, setLocationError] = useState<string | null>(null)
  const [routeState, setRouteState] = useState<{
    key: string
    route: RouteResponse | null
    unavailable: boolean
  }>({ key: '', route: null, unavailable: false })
  const pickupLatitude = pickup?.latitude
  const pickupLongitude = pickup?.longitude
  const dropoffLatitude = dropoff?.latitude
  const dropoffLongitude = dropoff?.longitude
  const mapClickEnabled = onPickLocation !== undefined && pickOnMapClick
  const routeKey = [
    pickupLatitude,
    pickupLongitude,
    dropoffLatitude,
    dropoffLongitude,
  ].join('|')
  const route = routeState.key === routeKey ? routeState.route : null
  const routeUnavailable = routeState.key === routeKey && routeState.unavailable

  useEffect(() => {
    onPickLocationRef.current = onPickLocation
  }, [onPickLocation])

  useEffect(() => {
    onRouteResolvedRef.current = onRouteResolved
  }, [onRouteResolved])

  useEffect(() => {
    if (!containerRef.current || mapRef.current) {
      return
    }

    const map = new MapLibreMap({
      container: containerRef.current,
      style: 'https://tiles.openfreemap.org/styles/positron',
      center: [3.3792, 6.5244],
      zoom: 10,
      maxBounds: [
        [2.6, 6.3],
        [4.1, 6.85],
      ],
    })

    mapRef.current = map
    map.once('load', () => setReady(true))

    return () => {
      markersRef.current.forEach((marker) => marker.remove())
      markersRef.current = []
      map.remove()
      mapRef.current = null
    }
  }, [])

  useEffect(() => {
    let active = true

    if (
      pickupLatitude === undefined
      || pickupLongitude === undefined
      || dropoffLatitude === undefined
      || dropoffLongitude === undefined
    ) {
      onRouteResolvedRef.current?.(null)
      return
    }

    onRouteResolvedRef.current?.(null)

    void getDrivingRoute(
      { latitude: pickupLatitude, longitude: pickupLongitude },
      { latitude: dropoffLatitude, longitude: dropoffLongitude },
    )
      .then((currentRoute) => {
        if (active) {
          setRouteState({ key: routeKey, route: currentRoute, unavailable: false })
          onRouteResolvedRef.current?.(currentRoute)
        }
      })
      .catch(() => {
        if (active) {
          setRouteState({ key: routeKey, route: null, unavailable: true })
          onRouteResolvedRef.current?.(null)
        }
      })

    return () => {
      active = false
    }
  }, [
    routeKey,
    pickupLatitude,
    pickupLongitude,
    dropoffLatitude,
    dropoffLongitude,
  ])

  useEffect(() => {
    const map = mapRef.current
    if (!map || !ready) {
      return
    }

    if (
      pickupLatitude === undefined
      || pickupLongitude === undefined
      || dropoffLatitude === undefined
      || dropoffLongitude === undefined
    ) {
      if (map.getLayer(routeLayerId)) {
        map.removeLayer(routeLayerId)
      }
      if (map.getSource(routeSourceId)) {
        map.removeSource(routeSourceId)
      }
      return
    }

    const coordinates = route && route.geometry.length >= 2
      ? route.geometry.map((point) => [point.longitude, point.latitude])
      : [
          [pickupLongitude, pickupLatitude],
          [dropoffLongitude, dropoffLatitude],
        ]

    const data = {
      type: 'Feature' as const,
      properties: {},
      geometry: {
        type: 'LineString' as const,
        coordinates,
      },
    }

    const source = map.getSource(routeSourceId) as GeoJSONSource | undefined

    if (source) {
      source.setData(data)
    } else {
      map.addSource(routeSourceId, { type: 'geojson', data })
      map.addLayer({
        id: routeLayerId,
        type: 'line',
        source: routeSourceId,
        layout: {
          'line-join': 'round',
          'line-cap': 'round',
        },
        paint: {
          'line-color': '#2e4a3b',
          'line-width': 4,
          'line-opacity': 0.72,
        },
      })
    }
  }, [
    ready,
    route,
    pickupLatitude,
    pickupLongitude,
    dropoffLatitude,
    dropoffLongitude,
  ])

  useEffect(() => {
    const map = mapRef.current
    if (!map || !ready) {
      return
    }

    markersRef.current.forEach((marker) => marker.remove())
    markersRef.current = []

    const bounds = new LngLatBounds()

    const addMarker = (
      label: string,
      longitude: number,
      latitude: number,
      className: string,
    ) => {
      const element = document.createElement('div')
      element.className = `flex h-8 w-8 items-center justify-center rounded-full border-2 border-paper text-xs font-bold text-paper shadow-md ${className}`
      element.textContent = label
      element.setAttribute('aria-label', label)

      const marker = new MapLibreMarker({ element })
        .setLngLat([longitude, latitude])
        .addTo(map)

      markersRef.current.push(marker)
      bounds.extend([longitude, latitude])
    }

    if (pickupLatitude !== undefined && pickupLongitude !== undefined) {
      addMarker('P', pickupLongitude, pickupLatitude, 'bg-ink')
    }

    if (dropoffLatitude !== undefined && dropoffLongitude !== undefined) {
      addMarker('D', dropoffLongitude, dropoffLatitude, 'bg-ember')
    }

    if (riderLocation) {
      const snapped = nearestPointOnRoute(route, riderLocation)
      addMarker(
        'R',
        snapped?.longitude ?? riderLocation.longitude,
        snapped?.latitude ?? riderLocation.latitude,
        'bg-amber',
      )
    }

    if (route) {
      route.geometry.forEach((point) => bounds.extend([point.longitude, point.latitude]))
    }

    const fitKey = [
      pickupLatitude,
      pickupLongitude,
      dropoffLatitude,
      dropoffLongitude,
      route?.geometry.length ?? 0,
      route?.distanceMeters ?? 0,
    ].join('|')

    if (!bounds.isEmpty() && fitKey !== lastFitKeyRef.current) {
      lastFitKeyRef.current = fitKey
      map.fitBounds(bounds, { padding: 72, maxZoom: 13, duration: 0 })
    }
  }, [
    ready,
    route,
    riderLocation,
    pickupLatitude,
    pickupLongitude,
    dropoffLatitude,
    dropoffLongitude,
  ])

  useEffect(() => {
    const map = mapRef.current
    if (!map || !ready) {
      return
    }

    const canvas = map.getCanvas()
    canvas.style.cursor = mapClickEnabled ? 'crosshair' : ''

    if (!mapClickEnabled) {
      return () => {
        canvas.style.cursor = ''
      }
    }

    const handleClick = (event: { lngLat: { lat: number; lng: number } }) => {
      onPickLocationRef.current?.(event.lngLat.lat, event.lngLat.lng)
    }

    map.on('click', handleClick)

    return () => {
      map.off('click', handleClick)
      canvas.style.cursor = ''
    }
  }, [ready, mapClickEnabled])

  function useMyLocation() {
    if (!navigator.geolocation) {
      setLocationError('Could not get your location. Check your browser and device location settings, then try again.')
      return
    }

    setLocationError(null)
    navigator.geolocation.getCurrentPosition(
      (position) => {
        mapRef.current?.flyTo({
          center: [position.coords.longitude, position.coords.latitude],
          zoom: 13,
        })
        onPickLocationRef.current?.(position.coords.latitude, position.coords.longitude)
      },
      () => setLocationError('Could not get your location. Check your browser and device location settings, then try again.'),
      { enableHighAccuracy: true, timeout: 10000 },
    )
  }

  return (
    <div className="space-y-2">
      <div ref={containerRef} className="h-80 w-full rounded-2xl border border-hairline" />
      {route ? (
        <div className="flex flex-wrap items-center gap-2">
          <span className="rounded-full bg-cream px-3 py-1 text-[11px] font-semibold text-ink">
            {formatDistance(route.distanceMeters)} by road · about {formatDriveTime(route.durationSeconds)} driving
          </span>
        </div>
      ) : null}
      <div className="flex flex-wrap items-center gap-3">
        {showLocationButton ? (
          <button type="button" className="button-secondary px-3 py-1.5" onClick={useMyLocation}>
            Use my location
          </button>
        ) : null}
        <span className="text-xs text-muted">
          {routeUnavailable ? 'Road route unavailable; showing a direct line. ' : null}
          Map data © OpenStreetMap contributors.
        </span>
      </div>
      <div className="flex flex-wrap items-center gap-3 text-[11px] font-semibold text-muted">
        <span className="inline-flex items-center gap-1.5">
          <span className="h-4 w-4 rounded-full bg-ink" /> Pickup
        </span>
        <span className="inline-flex items-center gap-1.5">
          <span className="h-4 w-4 rounded-full bg-ember" /> Drop-off
        </span>
        <span className="inline-flex items-center gap-1.5">
          <span className="h-4 w-4 rounded-full bg-amber" /> Rider
        </span>
        <span className="inline-flex items-center gap-1.5">
          <span className="h-0.5 w-5 bg-forest" /> Route
        </span>
      </div>
      {locationError ? <p className="text-xs text-ember-deep">{locationError}</p> : null}
    </div>
  )
}
