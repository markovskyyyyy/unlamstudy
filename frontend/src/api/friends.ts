import type {
  FriendRequest,
  FriendRequestsOverview,
  FriendSharedProgress,
  FriendSummary,
  StudentSearchResult,
} from '../types/api'
import { apiRequest } from './client'

/** Busca compañeros por nombre o correo institucional (sin exponer progreso privado). */
export function searchStudents(query: string, limit = 20): Promise<StudentSearchResult[]> {
  const params = new URLSearchParams({ q: query, limit: String(limit) })
  return apiRequest<StudentSearchResult[]>(`/api/friends/search?${params}`, { auth: true })
}

/** Lista los amigos aceptados del usuario autenticado. */
export function getFriends(): Promise<FriendSummary[]> {
  return apiRequest<FriendSummary[]>('/api/friends', { auth: true })
}

/** Lista las solicitudes de amistad pendientes (recibidas y enviadas). */
export function getFriendRequests(): Promise<FriendRequestsOverview> {
  return apiRequest<FriendRequestsOverview>('/api/friends/requests', { auth: true })
}

/** Envía una solicitud de amistad a otro estudiante. */
export function sendFriendRequest(addresseeId: string): Promise<FriendRequest> {
  return apiRequest<FriendRequest>('/api/friends/requests', {
    method: 'POST',
    body: { addresseeId },
    auth: true,
  })
}

/** Acepta una solicitud de amistad recibida. */
export function acceptFriendRequest(friendshipId: string): Promise<FriendRequest> {
  return apiRequest<FriendRequest>(`/api/friends/requests/${friendshipId}/accept`, {
    method: 'PATCH',
    auth: true,
  })
}

/** Rechaza una solicitud de amistad recibida. */
export function rejectFriendRequest(friendshipId: string): Promise<void> {
  return apiRequest<void>(`/api/friends/requests/${friendshipId}/reject`, {
    method: 'PATCH',
    auth: true,
  })
}

/** Cancela una solicitud de amistad enviada que todavía está pendiente. */
export function cancelFriendRequest(friendshipId: string): Promise<void> {
  return apiRequest<void>(`/api/friends/requests/${friendshipId}`, {
    method: 'DELETE',
    auth: true,
  })
}

/** Elimina una amistad aceptada. */
export function removeFriend(friendUserId: string): Promise<void> {
  return apiRequest<void>(`/api/friends/${friendUserId}`, {
    method: 'DELETE',
    auth: true,
  })
}

/** Obtiene el progreso compartido de un amigo aceptado (403 si no son amigos). */
export function getFriendProgress(friendUserId: string): Promise<FriendSharedProgress> {
  return apiRequest<FriendSharedProgress>(`/api/friends/${friendUserId}/progress`, { auth: true })
}
