import type { NotificationSummary, UserNotification } from '../types/api'
import { apiRequest } from './client'

/** Obtiene contadores livianos de notificaciones no leídas y solicitudes pendientes. */
export function getNotificationSummary(): Promise<NotificationSummary> {
  return apiRequest<NotificationSummary>('/api/notifications/summary', { auth: true })
}

/** Lista las notificaciones recientes del usuario autenticado. */
export function getNotifications(take = 30): Promise<UserNotification[]> {
  return apiRequest<UserNotification[]>(`/api/notifications?take=${take}`, { auth: true })
}

/** Marca una notificación como leída. */
export function markNotificationRead(id: string): Promise<void> {
  return apiRequest<void>(`/api/notifications/${id}/read`, {
    method: 'PATCH',
    auth: true,
  })
}

/** Marca todas las notificaciones sin leer como leídas. */
export function markAllNotificationsRead(): Promise<void> {
  return apiRequest<void>('/api/notifications/read-all', {
    method: 'PATCH',
    auth: true,
  })
}
