import { useCallback, useContext, useEffect, useRef, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { acceptFriendRequest, rejectFriendRequest } from '../api/friends'
import {
  getNotifications,
  getNotificationSummary,
  markAllNotificationsRead,
  markNotificationRead,
} from '../api/notifications'
import {
  formatRelativeTime,
  getInitials,
  notifySocialUpdated,
  subscribeToSocialUpdates,
} from '../lib/friends'
import type { NotificationSummary, UserNotification } from '../types/api'
import { Spinner } from './ui/Feedback'
import { BellIcon, CheckIcon, UserCheckIcon, UserPlusIcon } from './ui/Icons'
import { ToastContext } from './ui/toastContext'

const POLL_INTERVAL_MS = 30_000

interface NotificationBellProps {
  onSummaryChange?: (summary: NotificationSummary) => void
}

/**
 * Campana de notificaciones en la barra superior. Sondea periódicamente
 * invitaciones de amistad y permite aceptarlas o rechazarlas directamente
 * desde el desplegable.
 */
export function NotificationBell({ onSummaryChange }: NotificationBellProps) {
  const toast = useContext(ToastContext)
  const navigate = useNavigate()
  const containerRef = useRef<HTMLDivElement>(null)

  const [open, setOpen] = useState(false)
  const [summary, setSummary] = useState<NotificationSummary>({
    unreadCount: 0,
    pendingFriendRequestsCount: 0,
  })
  const [notifications, setNotifications] = useState<UserNotification[]>([])
  const [loadingList, setLoadingList] = useState(false)
  const [listError, setListError] = useState<string | null>(null)
  const [busyId, setBusyId] = useState<string | null>(null)
  const [markingAll, setMarkingAll] = useState(false)

  const showToast = useCallback(
    (kind: 'success' | 'error' | 'info', message: string) => {
      toast?.showToast(kind, message)
    },
    [toast],
  )

  const refreshSummary = useCallback(async () => {
    try {
      const next = await getNotificationSummary()
      setSummary(next)
      onSummaryChange?.(next)
    } catch {
      // Sondeo silencioso: no interrumpe la navegación si la API está despertando.
    }
  }, [onSummaryChange])

  const loadNotifications = useCallback(async () => {
    setLoadingList(true)
    setListError(null)
    try {
      const items = await getNotifications(25)
      setNotifications(items)
    } catch {
      setListError('No se pudieron cargar las notificaciones.')
    } finally {
      setLoadingList(false)
    }
  }, [])

  useEffect(() => {
    let active = true

    getNotificationSummary()
      .then((next) => {
        if (!active) return
        setSummary(next)
        onSummaryChange?.(next)
      })
      .catch(() => undefined)

    const interval = window.setInterval(() => {
      if (document.visibilityState === 'visible') {
        void refreshSummary()
      }
    }, POLL_INTERVAL_MS)

    const handleVisibilityOrFocus = () => {
      if (document.visibilityState === 'visible') {
        void refreshSummary()
      }
    }

    const unsubscribe = subscribeToSocialUpdates((source) => {
      if (source === 'notification-bell') return
      void refreshSummary()
      if (open) {
        void loadNotifications()
      }
    })

    window.addEventListener('focus', handleVisibilityOrFocus)
    document.addEventListener('visibilitychange', handleVisibilityOrFocus)

    return () => {
      active = false
      window.clearInterval(interval)
      window.removeEventListener('focus', handleVisibilityOrFocus)
      document.removeEventListener('visibilitychange', handleVisibilityOrFocus)
      unsubscribe()
    }
  }, [loadNotifications, onSummaryChange, open, refreshSummary])

  useEffect(() => {
    if (!open) return

    const handlePointerDown = (event: MouseEvent) => {
      if (containerRef.current && !containerRef.current.contains(event.target as Node)) {
        setOpen(false)
      }
    }
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setOpen(false)
    }

    document.addEventListener('mousedown', handlePointerDown)
    document.addEventListener('keydown', handleKeyDown)
    return () => {
      document.removeEventListener('mousedown', handlePointerDown)
      document.removeEventListener('keydown', handleKeyDown)
    }
  }, [open])

  const handleToggleOpen = () => {
    const nextOpen = !open
    setOpen(nextOpen)
    if (nextOpen) {
      void loadNotifications()
    }
  }

  const handleMarkRead = async (notification: UserNotification) => {
    if (notification.isRead) return

    try {
      await markNotificationRead(notification.id)
      setNotifications((current) =>
        current.map((item) => (item.id === notification.id ? { ...item, isRead: true } : item)),
      )
      await refreshSummary()
    } catch {
      // No bloquea la acción principal.
    }
  }

  const handleMarkAllRead = async () => {
    setMarkingAll(true)
    try {
      await markAllNotificationsRead()
      setNotifications((current) => current.map((item) => ({ ...item, isRead: true })))
      await refreshSummary()
    } catch (cause) {
      showToast(
        'error',
        cause instanceof Error ? cause.message : 'No se pudieron marcar como leídas.',
      )
    } finally {
      setMarkingAll(false)
    }
  }

  const handleAccept = async (notification: UserNotification) => {
    if (!notification.referenceId) return

    setBusyId(notification.id)
    try {
      await acceptFriendRequest(notification.referenceId)
      setNotifications((current) =>
        current.map((item) =>
          item.id === notification.id
            ? { ...item, isRead: true, friendRequestStatus: 'Accepted' }
            : item,
        ),
      )
      showToast(
        'success',
        notification.actorFullName
          ? `Ahora sos amigo de ${notification.actorFullName}. Ya pueden ver su progreso compartido.`
          : 'Solicitud de amistad aceptada.',
      )
      notifySocialUpdated('notification-bell')
      await refreshSummary()
    } catch (cause) {
      showToast(
        'error',
        cause instanceof Error ? cause.message : 'No se pudo aceptar la solicitud.',
      )
      await loadNotifications()
      await refreshSummary()
    } finally {
      setBusyId(null)
    }
  }

  const handleReject = async (notification: UserNotification) => {
    if (!notification.referenceId) return

    setBusyId(notification.id)
    try {
      await rejectFriendRequest(notification.referenceId)
      setNotifications((current) =>
        current.map((item) =>
          item.id === notification.id
            ? { ...item, isRead: true, friendRequestStatus: 'Rejected' }
            : item,
        ),
      )
      showToast('info', 'Rechazaste la solicitud de amistad.')
      notifySocialUpdated('notification-bell')
      await refreshSummary()
    } catch (cause) {
      showToast(
        'error',
        cause instanceof Error ? cause.message : 'No se pudo rechazar la solicitud.',
      )
      await loadNotifications()
      await refreshSummary()
    } finally {
      setBusyId(null)
    }
  }

  const handleOpenFriendProgress = async (notification: UserNotification) => {
    await handleMarkRead(notification)
    setOpen(false)
    if (notification.actorUserId) {
      navigate(`/amigos/${notification.actorUserId}`)
    } else {
      navigate('/amigos')
    }
  }

  const badgeCount = summary.unreadCount
  const badgeLabel = badgeCount > 9 ? '9+' : String(badgeCount)

  return (
    <div ref={containerRef} className="relative">
      <button
        type="button"
        onClick={handleToggleOpen}
        aria-label={
          badgeCount > 0
            ? `Notificaciones (${badgeCount} sin leer)`
            : 'Notificaciones'
        }
        aria-haspopup="dialog"
        aria-expanded={open}
        className="relative flex h-9 w-9 items-center justify-center rounded-xl text-secondary transition-colors hover:bg-inset hover:text-primary"
      >
        <BellIcon className="h-5 w-5" />
        {badgeCount > 0 && (
          <span
            aria-hidden="true"
            className="absolute -right-0.5 -top-0.5 flex h-4.5 min-w-4.5 items-center justify-center rounded-full bg-accent px-1 text-[10px] font-bold leading-none text-white shadow-sm"
          >
            {badgeLabel}
          </span>
        )}
      </button>

      {open && (
        <div
          role="dialog"
          aria-label="Centro de notificaciones"
          className="absolute right-0 mt-2 w-[calc(100vw-2rem)] max-w-sm rounded-2xl border border-line bg-elevated shadow-pop sm:w-96"
        >
          <div className="flex items-center justify-between gap-2 border-b border-line-faint px-4 py-3">
            <div className="flex items-center gap-2">
              <h2 className="text-sm font-semibold text-primary">Notificaciones</h2>
              {badgeCount > 0 && (
                <span className="badge bg-accent-soft text-accent-text">{badgeCount} nuevas</span>
              )}
            </div>
            {badgeCount > 0 && (
              <button
                type="button"
                onClick={() => void handleMarkAllRead()}
                disabled={markingAll}
                className="text-xs font-medium text-accent-text transition-colors hover:text-accent-text-hover disabled:opacity-50"
              >
                {markingAll ? 'Marcando…' : 'Marcar todo leído'}
              </button>
            )}
          </div>

          <div className="max-h-96 overflow-y-auto">
            {loadingList ? (
              <div className="flex items-center justify-center py-10">
                <Spinner label="Cargando notificaciones…" />
              </div>
            ) : listError ? (
              <p className="px-4 py-8 text-center text-sm text-danger">{listError}</p>
            ) : notifications.length === 0 ? (
              <div className="px-5 py-10 text-center">
                <span className="mx-auto flex h-11 w-11 items-center justify-center rounded-2xl bg-subtle text-faint">
                  <BellIcon className="h-5 w-5" />
                </span>
                <p className="mt-3 text-sm font-semibold text-primary">No tenés notificaciones</p>
                <p className="mt-1 text-xs text-muted">
                  Cuando alguien te envíe o acepte una solicitud de amistad, va a aparecer acá.
                </p>
              </div>
            ) : (
              <ul className="divide-y divide-line-faint">
                {notifications.map((item) => {
                  const isPendingInvite =
                    item.type === 'FriendRequestReceived' &&
                    item.friendRequestStatus === 'Pending' &&
                    item.referenceId !== null
                  const isBusy = busyId === item.id

                  return (
                    <li
                      key={item.id}
                      className={`px-4 py-3.5 transition-colors ${
                        item.isRead ? 'bg-transparent' : 'bg-accent-soft/35'
                      }`}
                    >
                      <div className="flex items-start gap-3">
                        <span
                          className={`mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-xl text-xs font-bold ${
                            item.type === 'FriendRequestAccepted'
                              ? 'bg-success-soft text-success'
                              : 'bg-accent-soft text-accent-text'
                          }`}
                        >
                          {item.actorFullName ? (
                            getInitials(item.actorFullName)
                          ) : item.type === 'FriendRequestAccepted' ? (
                            <UserCheckIcon className="h-4 w-4" />
                          ) : (
                            <UserPlusIcon className="h-4 w-4" />
                          )}
                        </span>

                        <div className="min-w-0 flex-1">
                          <div className="flex items-start justify-between gap-2">
                            <p className="text-xs font-semibold text-primary">{item.title}</p>
                            {!item.isRead && (
                              <span
                                className="mt-1 h-2 w-2 shrink-0 rounded-full bg-accent"
                                aria-label="Sin leer"
                              />
                            )}
                          </div>
                          <p className="mt-0.5 text-xs leading-relaxed text-secondary">
                            {item.message}
                          </p>
                          <p className="mt-1 text-[11px] text-faint">
                            {formatRelativeTime(item.createdAt)}
                          </p>

                          {isPendingInvite && (
                            <div className="mt-2.5 flex items-center gap-2">
                              <button
                                type="button"
                                onClick={() => void handleAccept(item)}
                                disabled={isBusy}
                                className="btn btn-primary btn-sm flex-1 py-1.5 text-xs"
                              >
                                <CheckIcon className="h-3.5 w-3.5" />
                                {isBusy ? 'Procesando…' : 'Aceptar'}
                              </button>
                              <button
                                type="button"
                                onClick={() => void handleReject(item)}
                                disabled={isBusy}
                                className="btn btn-secondary btn-sm flex-1 py-1.5 text-xs"
                              >
                                Rechazar
                              </button>
                            </div>
                          )}

                          {item.type === 'FriendRequestReceived' &&
                            item.friendRequestStatus === 'Accepted' && (
                              <div className="mt-2 flex items-center justify-between gap-2">
                                <span className="badge bg-success-soft text-success">Aceptada</span>
                                {item.actorUserId && (
                                  <button
                                    type="button"
                                    onClick={() => void handleOpenFriendProgress(item)}
                                    className="text-xs font-semibold text-accent-text hover:text-accent-text-hover"
                                  >
                                    Ver progreso →
                                  </button>
                                )}
                              </div>
                            )}

                          {item.type === 'FriendRequestReceived' &&
                            item.friendRequestStatus === 'Rejected' && (
                              <span className="badge mt-2 bg-inset text-muted">Rechazada</span>
                            )}

                          {item.type === 'FriendRequestAccepted' && item.actorUserId && (
                            <div className="mt-2">
                              <button
                                type="button"
                                onClick={() => void handleOpenFriendProgress(item)}
                                className="text-xs font-semibold text-accent-text hover:text-accent-text-hover"
                              >
                                Ver progreso compartido →
                              </button>
                            </div>
                          )}

                          {!item.isRead && !isPendingInvite && item.type !== 'FriendRequestAccepted' && (
                            <button
                              type="button"
                              onClick={() => void handleMarkRead(item)}
                              className="mt-2 text-[11px] font-medium text-muted hover:text-primary"
                            >
                              Marcar como leída
                            </button>
                          )}
                        </div>
                      </div>
                    </li>
                  )
                })}
              </ul>
            )}
          </div>

          <div className="border-t border-line-faint px-4 py-2.5 text-center">
            <Link
              to={summary.pendingFriendRequestsCount > 0 ? '/amigos?tab=requests' : '/amigos'}
              onClick={() => setOpen(false)}
              className="text-xs font-semibold text-accent-text transition-colors hover:text-accent-text-hover"
            >
              Ver amigos y solicitudes →
            </Link>
          </div>
        </div>
      )}
    </div>
  )
}
