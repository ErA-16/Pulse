import { apiRequest, toQuery } from './client'
import type { NotificationPageResponse } from '../types/api'

export async function listNotifications(
  page: number,
  pageSize: number,
  unreadOnly: boolean,
): Promise<NotificationPageResponse> {
  const query = toQuery({ page, pageSize, unreadOnly })

  return apiRequest<NotificationPageResponse>(`/api/v1/notifications${query}`)
}

export async function markNotificationRead(id: string): Promise<void> {
  await apiRequest<void>(`/api/v1/notifications/${encodeURIComponent(id)}/read`, {
    method: 'POST',
  })
}

export async function markAllNotificationsRead(): Promise<void> {
  await apiRequest<void>('/api/v1/notifications/read-all', {
    method: 'POST',
  })
}
