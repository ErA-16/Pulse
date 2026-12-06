import { ApiError, apiRequest, toQuery } from './client'
import type { HospitalSiteResponse, SaveHospitalSiteRequest, SitePageResponse } from '../types/api'

export async function getHospitalSite(): Promise<HospitalSiteResponse> {
  return apiRequest<HospitalSiteResponse>('/api/v1/hospitals/me/site')
}

export async function saveHospitalSite(request: SaveHospitalSiteRequest): Promise<HospitalSiteResponse> {
  return apiRequest<HospitalSiteResponse>('/api/v1/hospitals/me/site', {
    method: 'PUT',
    body: JSON.stringify(request),
  })
}

export async function getPublicSites(page: number, pageSize: number): Promise<SitePageResponse> {
  return apiRequest<SitePageResponse>(`/api/v1/sites/public${toQuery({ page, pageSize })}`)
}

export function isSiteNotFoundError(error: unknown): boolean {
  return error instanceof ApiError && error.code === 'HOSPITAL_SITE_NOT_FOUND'
}
