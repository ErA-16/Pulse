import { apiRequest, toQuery } from './client'
import type { RouteResponse } from '../types/api'

interface RoutePoint {
  latitude: number
  longitude: number
}

export async function getDrivingRoute(from: RoutePoint, to: RoutePoint): Promise<RouteResponse> {
  return apiRequest<RouteResponse>(`/api/v1/routes/driving${toQuery({
    fromLatitude: from.latitude,
    fromLongitude: from.longitude,
    toLatitude: to.latitude,
    toLongitude: to.longitude,
  })}`)
}

export function straightLineDistanceMeters(from: RoutePoint, to: RoutePoint): number {
  const earthRadiusMeters = 6_371_000
  const fromLatitude = (from.latitude * Math.PI) / 180
  const toLatitude = (to.latitude * Math.PI) / 180
  const latitudeDelta = ((to.latitude - from.latitude) * Math.PI) / 180
  const longitudeDelta = ((to.longitude - from.longitude) * Math.PI) / 180
  const a = Math.sin(latitudeDelta / 2) ** 2
    + Math.cos(fromLatitude) * Math.cos(toLatitude) * Math.sin(longitudeDelta / 2) ** 2
  const c = 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a))
  return earthRadiusMeters * c
}

export function formatDistance(meters: number): string {
  if (!Number.isFinite(meters) || meters < 0) {
    return 'Not available'
  }

  if (meters < 1000) {
    return `${Math.round(meters)} m`
  }

  return `${(meters / 1000).toFixed(1)} km`
}

export function formatDriveTime(seconds: number): string {
  if (!Number.isFinite(seconds) || seconds < 0) {
    return 'Not available'
  }

  const totalMinutes = Math.max(1, Math.round(seconds / 60))

  if (totalMinutes < 60) {
    return `${totalMinutes} min`
  }

  const hours = Math.floor(totalMinutes / 60)
  const minutes = totalMinutes % 60
  return minutes === 0 ? `${hours} hr` : `${hours} hr ${minutes} min`
}
