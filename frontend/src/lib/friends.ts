import type { FriendSummary, UserRole } from '../types/api'
import { formatDate } from './format'

const SOCIAL_UPDATED_EVENT = 'unlamstudy:social-updated'

/** Avisa a la barra superior y vistas sociales que cambió el estado de amigos/notificaciones. */
export function notifySocialUpdated(source?: string): void {
  if (typeof window !== 'undefined') {
    window.dispatchEvent(new CustomEvent(SOCIAL_UPDATED_EVENT, { detail: { source } }))
  }
}

/** Se suscribe a cambios de estado de amigos/notificaciones en otras vistas. */
export function subscribeToSocialUpdates(listener: (source?: string) => void): () => void {
  if (typeof window === 'undefined') {
    return () => undefined
  }

  const handler = (event: Event) => {
    const custom = event as CustomEvent<{ source?: string }>
    listener(custom.detail?.source)
  }

  window.addEventListener(SOCIAL_UPDATED_EVENT, handler)
  return () => window.removeEventListener(SOCIAL_UPDATED_EVENT, handler)
}

/** Obtiene hasta 2 iniciales a partir del nombre completo. */
export function getInitials(name: string): string {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase() ?? '')
    .join('')
}

/** Etiqueta en español para el rol de usuario. */
export function formatRoleLabel(role: UserRole): string {
  if (role === 'Admin') return 'Administrador'
  if (role === 'Moderator') return 'Moderador'
  return 'Estudiante'
}

/** Formatea un promedio numérico o devuelve un guion cuando no hay notas. */
export function formatAverageGrade(grade: number | null): string {
  if (grade === null) return '—'
  return grade.toLocaleString('es-AR', {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  })
}

/** Calcula el porcentaje de materias aprobadas sobre el total del plan. */
export function careerCompletionPercentage(approvedCount: number, totalCount: number): number {
  if (totalCount <= 0 || approvedCount <= 0) return 0
  return Math.min(100, Math.round((approvedCount / totalCount) * 100))
}

/** Formatea una fecha ISO de forma relativa para notificaciones y solicitudes recientes. */
export function formatRelativeTime(isoDate: string, now = new Date()): string {
  const date = new Date(isoDate)
  const diffMs = now.getTime() - date.getTime()

  if (Number.isNaN(diffMs) || diffMs < 0) {
    return formatDate(isoDate)
  }

  const diffSeconds = Math.floor(diffMs / 1000)
  if (diffSeconds < 60) return 'Hace unos segundos'

  const diffMinutes = Math.floor(diffSeconds / 60)
  if (diffMinutes < 60) return `Hace ${diffMinutes} min`

  const diffHours = Math.floor(diffMinutes / 60)
  if (diffHours < 24) return `Hace ${diffHours} h`

  const diffDays = Math.floor(diffHours / 24)
  if (diffDays === 1) return 'Ayer'
  if (diffDays < 7) return `Hace ${diffDays} días`

  return formatDate(isoDate)
}

function normalizeForFilter(value: string): string {
  return value
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .trim()
}

/** Filtra la lista de amigos aceptados por nombre o por materia en curso (nombre o código). */
export function filterFriends(friends: FriendSummary[], query: string): FriendSummary[] {
  const term = normalizeForFilter(query)
  if (!term) return friends

  return friends.filter((friend) => {
    if (normalizeForFilter(friend.fullName).includes(term)) return true

    return friend.currentSubjects.some(
      (subject) =>
        normalizeForFilter(subject.name).includes(term) ||
        normalizeForFilter(subject.code).includes(term),
    )
  })
}
