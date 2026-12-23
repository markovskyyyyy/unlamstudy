import { useCallback, useEffect, useMemo, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import {
  acceptFriendRequest,
  cancelFriendRequest,
  getFriendRequests,
  getFriends,
  rejectFriendRequest,
  removeFriend,
  searchStudents,
  sendFriendRequest,
} from '../api/friends'
import { Alert } from '../components/Alert'
import { EmptyState, ListSkeleton, Skeleton } from '../components/ui/Feedback'
import {
  ArrowRightIcon,
  CheckIcon,
  ClockIcon,
  LockIcon,
  SearchIcon,
  StarIcon,
  UserCheckIcon,
  UserPlusIcon,
  UsersIcon,
  XIcon,
} from '../components/ui/Icons'
import { useToast } from '../components/ui/toastContext'
import { formatDate } from '../lib/format'
import {
  filterFriends,
  formatRelativeTime,
  formatRoleLabel,
  getInitials,
  notifySocialUpdated,
  subscribeToSocialUpdates,
} from '../lib/friends'
import type {
  FriendRequest,
  FriendRequestsOverview,
  FriendSummary,
  StudentSearchResult,
} from '../types/api'

type Tab = 'friends' | 'requests' | 'search'

function parseTab(value: string | null): Tab {
  if (value === 'requests' || value === 'search') return value
  return 'friends'
}

export function FriendsPage() {
  const { showToast } = useToast()
  const [searchParams, setSearchParams] = useSearchParams()
  const tab = parseTab(searchParams.get('tab'))

  const [friends, setFriends] = useState<FriendSummary[]>([])
  const [requests, setRequests] = useState<FriendRequestsOverview>({
    incoming: [],
    outgoing: [],
  })
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)

  const [friendFilter, setFriendFilter] = useState('')
  const [confirmRemoveId, setConfirmRemoveId] = useState<string | null>(null)
  const [busyKey, setBusyKey] = useState<string | null>(null)

  const [searchQuery, setSearchQuery] = useState('')
  const [debouncedQuery, setDebouncedQuery] = useState('')
  const [searchResults, setSearchResults] = useState<StudentSearchResult[] | null>(null)
  const [searching, setSearching] = useState(false)
  const [searchError, setSearchError] = useState<string | null>(null)

  const setActiveTab = (next: Tab) => {
    setConfirmRemoveId(null)
    if (next === 'friends') {
      setSearchParams({}, { replace: true })
    } else {
      setSearchParams({ tab: next }, { replace: true })
    }
  }

  const loadSocialData = useCallback(async (showLoader = false) => {
    if (showLoader) setLoading(true)
    try {
      const [friendsData, requestsData] = await Promise.all([
        getFriends(),
        getFriendRequests(),
      ])
      setFriends(friendsData)
      setRequests(requestsData)
      setError(null)
    } catch {
      setError('No se pudo cargar tu lista de amigos y solicitudes. Intentá de nuevo.')
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    let active = true

    Promise.all([getFriends(), getFriendRequests()])
      .then(([friendsData, requestsData]) => {
        if (!active) return
        setFriends(friendsData)
        setRequests(requestsData)
        setError(null)
      })
      .catch(() => {
        if (active) {
          setError('No se pudo cargar tu lista de amigos y solicitudes. Intentá de nuevo.')
        }
      })
      .finally(() => {
        if (active) setLoading(false)
      })

    const unsubscribe = subscribeToSocialUpdates((source) => {
      if (source === 'friends-page') return
      void loadSocialData(false)
    })

    return () => {
      active = false
      unsubscribe()
    }
  }, [loadSocialData])

  useEffect(() => {
    const timer = window.setTimeout(() => {
      const term = searchQuery.trim()

      if (term.length >= 2) {
        if (term !== debouncedQuery) {
          setSearching(true)
          setSearchError(null)
        }
      } else {
        setSearchResults(null)
        setSearchError(null)
        setSearching(false)
      }

      setDebouncedQuery(term)
    }, 300)

    return () => window.clearTimeout(timer)
  }, [debouncedQuery, searchQuery])

  useEffect(() => {
    if (debouncedQuery.length < 2) return

    let active = true

    searchStudents(debouncedQuery, 20)
      .then((results) => {
        if (active) setSearchResults(results)
      })
      .catch((cause) => {
        if (active) {
          setSearchError(
            cause instanceof Error
              ? cause.message
              : 'No se pudo completar la búsqueda de compañeros.',
          )
        }
      })
      .finally(() => {
        if (active) setSearching(false)
      })

    return () => {
      active = false
    }
  }, [debouncedQuery])

  const filteredFriends = useMemo(
    () => filterFriends(friends, friendFilter),
    [friendFilter, friends],
  )

  const handleSendRequest = async (student: StudentSearchResult) => {
    setBusyKey(`send-${student.userId}`)
    try {
      const created = await sendFriendRequest(student.userId)
      setSearchResults((current) =>
        current
          ? current.map((item) =>
              item.userId === student.userId
                ? {
                    ...item,
                    relationshipStatus: 'OutgoingPending',
                    friendshipId: created.friendshipId,
                  }
                : item,
            )
          : current,
      )
      showToast(
        'success',
        `Enviaste una solicitud de amistad a ${student.fullName}. Le llegará una notificación para aceptarla.`,
      )
      notifySocialUpdated('friends-page')
      await loadSocialData(false)
    } catch (cause) {
      showToast(
        'error',
        cause instanceof Error ? cause.message : 'No se pudo enviar la solicitud de amistad.',
      )
    } finally {
      setBusyKey(null)
    }
  }

  const handleAccept = async (friendshipId: string, fullName: string, otherUserId?: string) => {
    setBusyKey(`accept-${friendshipId}`)
    try {
      await acceptFriendRequest(friendshipId)
      if (otherUserId) {
        setSearchResults((current) =>
          current
            ? current.map((item) =>
                item.userId === otherUserId
                  ? { ...item, relationshipStatus: 'Friends', friendshipId }
                  : item,
              )
            : current,
        )
      }
      showToast(
        'success',
        `Ahora sos amigo de ${fullName}. Ya pueden ver su progreso compartido.`,
      )
      notifySocialUpdated('friends-page')
      await loadSocialData(false)
    } catch (cause) {
      showToast(
        'error',
        cause instanceof Error ? cause.message : 'No se pudo aceptar la solicitud.',
      )
    } finally {
      setBusyKey(null)
    }
  }

  const handleReject = async (friendshipId: string, fullName: string, otherUserId?: string) => {
    setBusyKey(`reject-${friendshipId}`)
    try {
      await rejectFriendRequest(friendshipId)
      if (otherUserId) {
        setSearchResults((current) =>
          current
            ? current.map((item) =>
                item.userId === otherUserId
                  ? { ...item, relationshipStatus: 'None', friendshipId: null }
                  : item,
              )
            : current,
        )
      }
      showToast('info', `Rechazaste la solicitud de ${fullName}.`)
      notifySocialUpdated('friends-page')
      await loadSocialData(false)
    } catch (cause) {
      showToast(
        'error',
        cause instanceof Error ? cause.message : 'No se pudo rechazar la solicitud.',
      )
    } finally {
      setBusyKey(null)
    }
  }

  const handleCancel = async (friendshipId: string, fullName: string, otherUserId?: string) => {
    setBusyKey(`cancel-${friendshipId}`)
    try {
      await cancelFriendRequest(friendshipId)
      if (otherUserId) {
        setSearchResults((current) =>
          current
            ? current.map((item) =>
                item.userId === otherUserId
                  ? { ...item, relationshipStatus: 'None', friendshipId: null }
                  : item,
              )
            : current,
        )
      }
      showToast('info', `Cancelaste la solicitud enviada a ${fullName}.`)
      notifySocialUpdated('friends-page')
      await loadSocialData(false)
    } catch (cause) {
      showToast(
        'error',
        cause instanceof Error ? cause.message : 'No se pudo cancelar la solicitud.',
      )
    } finally {
      setBusyKey(null)
    }
  }

  const handleRemoveFriend = async (friend: FriendSummary) => {
    setBusyKey(`remove-${friend.userId}`)
    try {
      await removeFriend(friend.userId)
      setConfirmRemoveId(null)
      setSearchResults((current) =>
        current
          ? current.map((item) =>
              item.userId === friend.userId
                ? { ...item, relationshipStatus: 'None', friendshipId: null }
                : item,
            )
          : current,
      )
      showToast('info', `Eliminaste a ${friend.fullName} de tu lista de amigos.`)
      notifySocialUpdated('friends-page')
      await loadSocialData(false)
    } catch (cause) {
      showToast(
        'error',
        cause instanceof Error ? cause.message : 'No se pudo eliminar al amigo.',
      )
    } finally {
      setBusyKey(null)
    }
  }

  const pendingTotal = requests.incoming.length + requests.outgoing.length

  return (
    <div className="space-y-6">
      <header className="card relative overflow-hidden p-6 sm:p-7">
        <div className="pointer-events-none absolute -right-16 -top-16 h-48 w-48 rounded-full bg-accent-soft blur-2xl" />
        <div className="relative flex flex-wrap items-center justify-between gap-5">
          <div className="max-w-2xl">
            <span className="badge bg-accent-soft text-accent-text">
              <UsersIcon className="h-3.5 w-3.5" />
              Comunidad UNLaM
            </span>
            <h1 className="page-title mt-3">Amigos y compañeros</h1>
            <p className="mt-1.5 text-sm leading-relaxed text-muted">
              Buscá otros estudiantes de Ingeniería Informática, gestioná tus invitaciones pendientes
              y seguí las materias en curso y el avance compartido únicamente con tus amigos aceptados.
            </p>
            <p className="mt-2.5 inline-flex items-center gap-1.5 rounded-full border border-line bg-subtle px-3 py-1 text-xs font-medium text-secondary">
              <LockIcon className="h-3.5 w-3.5 text-accent-text" />
              Tus materias y progreso permanecen privados hasta aceptar la amistad
            </p>
          </div>

          <div className="flex flex-wrap gap-2">
            <div className="rounded-xl bg-accent-soft px-4 py-2.5 text-center">
              <p className="text-xl font-bold text-accent-text">{friends.length}</p>
              <p className="text-[10px] font-semibold uppercase tracking-wide text-accent-text">
                {friends.length === 1 ? 'Amigo' : 'Amigos'}
              </p>
            </div>
            <div className="rounded-xl bg-warning-soft px-4 py-2.5 text-center">
              <p className="text-xl font-bold text-warning">{requests.incoming.length}</p>
              <p className="text-[10px] font-semibold uppercase tracking-wide text-warning">
                Recibidas
              </p>
            </div>
            <div className="rounded-xl bg-inset px-4 py-2.5 text-center">
              <p className="text-xl font-bold text-secondary">{requests.outgoing.length}</p>
              <p className="text-[10px] font-semibold uppercase tracking-wide text-muted">
                Enviadas
              </p>
            </div>
          </div>
        </div>
      </header>

      <div className="flex gap-1 rounded-xl border border-line bg-surface p-1 shadow-card">
        <button
          type="button"
          onClick={() => setActiveTab('friends')}
          className={`flex flex-1 items-center justify-center gap-2 rounded-lg px-3 py-2.5 text-sm font-semibold transition-colors ${
            tab === 'friends' ? 'bg-accent text-white shadow-sm' : 'text-secondary hover:bg-inset'
          }`}
        >
          <span>Mis amigos</span>
          <span
            className={`rounded-full px-2 py-0.5 text-[11px] font-bold ${
              tab === 'friends' ? 'bg-white/20 text-white' : 'bg-inset text-muted'
            }`}
          >
            {friends.length}
          </span>
        </button>

        <button
          type="button"
          onClick={() => setActiveTab('requests')}
          className={`flex flex-1 items-center justify-center gap-2 rounded-lg px-3 py-2.5 text-sm font-semibold transition-colors ${
            tab === 'requests' ? 'bg-accent text-white shadow-sm' : 'text-secondary hover:bg-inset'
          }`}
        >
          <span>Solicitudes</span>
          {pendingTotal > 0 && (
            <span
              className={`rounded-full px-2 py-0.5 text-[11px] font-bold ${
                tab === 'requests'
                  ? 'bg-white/20 text-white'
                  : requests.incoming.length > 0
                    ? 'bg-warning-soft text-warning'
                    : 'bg-inset text-muted'
              }`}
            >
              {requests.incoming.length > 0 ? requests.incoming.length : pendingTotal}
            </span>
          )}
        </button>

        <button
          type="button"
          onClick={() => setActiveTab('search')}
          className={`flex flex-1 items-center justify-center gap-2 rounded-lg px-3 py-2.5 text-sm font-semibold transition-colors ${
            tab === 'search' ? 'bg-accent text-white shadow-sm' : 'text-secondary hover:bg-inset'
          }`}
        >
          <SearchIcon className="h-4 w-4" />
          <span className="hidden sm:inline">Buscar compañeros</span>
          <span className="sm:hidden">Buscar</span>
        </button>
      </div>

      {error && <Alert variant="error">{error}</Alert>}

      <div className="animate-fade-in">
        {tab === 'friends' && (
          <FriendsListTab
            friends={friends}
            filteredFriends={filteredFriends}
            loading={loading}
            filter={friendFilter}
            onFilterChange={setFriendFilter}
            confirmRemoveId={confirmRemoveId}
            onConfirmRemoveChange={setConfirmRemoveId}
            busyKey={busyKey}
            onRemove={handleRemoveFriend}
            onGoToSearch={() => setActiveTab('search')}
          />
        )}

        {tab === 'requests' && (
          <RequestsTab
            requests={requests}
            loading={loading}
            busyKey={busyKey}
            onAccept={(item) => void handleAccept(item.friendshipId, item.fullName, item.userId)}
            onReject={(item) => void handleReject(item.friendshipId, item.fullName, item.userId)}
            onCancel={(item) => void handleCancel(item.friendshipId, item.fullName, item.userId)}
            onGoToSearch={() => setActiveTab('search')}
          />
        )}

        {tab === 'search' && (
          <SearchStudentsTab
            query={searchQuery}
            debouncedQuery={debouncedQuery}
            results={searchResults}
            searching={searching}
            error={searchError}
            busyKey={busyKey}
            onQueryChange={setSearchQuery}
            onSendRequest={handleSendRequest}
            onAccept={(item) =>
              item.friendshipId && void handleAccept(item.friendshipId, item.fullName, item.userId)
            }
            onReject={(item) =>
              item.friendshipId && void handleReject(item.friendshipId, item.fullName, item.userId)
            }
            onCancel={(item) =>
              item.friendshipId && void handleCancel(item.friendshipId, item.fullName, item.userId)
            }
          />
        )}
      </div>
    </div>
  )
}

function FriendsListTab({
  friends,
  filteredFriends,
  loading,
  filter,
  onFilterChange,
  confirmRemoveId,
  onConfirmRemoveChange,
  busyKey,
  onRemove,
  onGoToSearch,
}: {
  friends: FriendSummary[]
  filteredFriends: FriendSummary[]
  loading: boolean
  filter: string
  onFilterChange: (value: string) => void
  confirmRemoveId: string | null
  onConfirmRemoveChange: (userId: string | null) => void
  busyKey: string | null
  onRemove: (friend: FriendSummary) => Promise<void>
  onGoToSearch: () => void
}) {
  if (loading) {
    return (
      <div className="grid gap-4 md:grid-cols-2">
        {Array.from({ length: 4 }).map((_, index) => (
          <div key={index} className="card space-y-3 p-5">
            <div className="flex items-center gap-3">
              <Skeleton className="h-12 w-12 rounded-2xl" />
              <div className="flex-1 space-y-2">
                <Skeleton className="h-4 w-1/2" />
                <Skeleton className="h-3 w-1/3" />
              </div>
            </div>
            <Skeleton className="h-8 w-full" />
          </div>
        ))}
      </div>
    )
  }

  if (friends.length === 0) {
    return (
      <EmptyState
        icon={<UsersIcon className="h-7 w-7" />}
        title="Todavía no agregaste compañeros"
        description="Buscá estudiantes de la UNLaM y enviá una solicitud de amistad para ver qué materias están cursando y comparar su avance."
        action={
          <button type="button" onClick={onGoToSearch} className="btn btn-primary btn-sm">
            <UserPlusIcon className="h-4 w-4" />
            Buscar compañeros
          </button>
        }
      />
    )
  }

  return (
    <div className="space-y-4">
      <div className="card p-3">
        <div className="relative">
          <span className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-faint">
            <SearchIcon className="h-4 w-4" />
          </span>
          <input
            type="search"
            value={filter}
            onChange={(event) => onFilterChange(event.target.value)}
            placeholder="Filtrar amigos por nombre o materia en curso (ej.: Álgebra, 03627)…"
            className="input border-transparent bg-subtle pl-10 pr-8 shadow-none"
          />
          {filter && (
            <button
              type="button"
              onClick={() => onFilterChange('')}
              aria-label="Limpiar filtro"
              className="absolute right-2.5 top-1/2 -translate-y-1/2 rounded-md p-1 text-faint hover:bg-inset hover:text-secondary"
            >
              <XIcon className="h-4 w-4" />
            </button>
          )}
        </div>
      </div>

      {filteredFriends.length === 0 ? (
        <EmptyState
          icon={<SearchIcon className="h-7 w-7" />}
          title="Ningún amigo coincide con el filtro"
          description="Probá con otro nombre o código de materia."
          action={
            <button
              type="button"
              onClick={() => onFilterChange('')}
              className="btn btn-secondary btn-sm"
            >
              Mostrar todos ({friends.length})
            </button>
          }
        />
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {filteredFriends.map((friend) => {
            const isConfirming = confirmRemoveId === friend.userId
            const isRemoving = busyKey === `remove-${friend.userId}`
            const previewSubjects = friend.currentSubjects.slice(0, 4)
            const extraCount = friend.currentSubjects.length - previewSubjects.length

            return (
              <article
                key={friend.userId}
                className="card flex flex-col justify-between gap-4 p-5 transition-colors hover:border-accent-border"
              >
                <div className="space-y-3.5">
                  <div className="flex items-start gap-3.5">
                    <span className="flex h-12 w-12 shrink-0 items-center justify-center rounded-2xl bg-gradient-to-br from-emerald-600 to-emerald-900 text-sm font-bold text-white shadow-sm">
                      {getInitials(friend.fullName)}
                    </span>
                    <div className="min-w-0 flex-1">
                      <div className="flex flex-wrap items-center gap-1.5">
                        <h2 className="truncate font-semibold text-primary">{friend.fullName}</h2>
                        {friend.role !== 'Student' && (
                          <span className="badge bg-inset text-secondary">
                            {formatRoleLabel(friend.role)}
                          </span>
                        )}
                      </div>
                      <p className="truncate text-xs text-muted">{friend.emailHint}</p>
                      <div className="mt-1 flex flex-wrap items-center gap-2 text-xs text-faint">
                        <span className="inline-flex items-center gap-1 font-medium text-warning">
                          <StarIcon className="h-3.5 w-3.5" />
                          {friend.reputationPoints} pts
                        </span>
                        <span>·</span>
                        <span>Amigos desde {formatDate(friend.friendsSince)}</span>
                      </div>
                    </div>
                  </div>

                  <div className="flex flex-wrap items-center gap-2">
                    <span className="badge bg-inset text-secondary">
                      {friend.currentSubjectsCount}{' '}
                      {friend.currentSubjectsCount === 1 ? 'materia en curso' : 'materias en curso'}
                    </span>
                    <span className="badge bg-info-soft text-info">
                      {friend.approvedSubjectsCount}{' '}
                      {friend.approvedSubjectsCount === 1 ? 'aprobada' : 'aprobadas'}
                    </span>
                    {friend.commonCurrentSubjectsCount > 0 && (
                      <span className="badge bg-accent-soft text-accent-text">
                        Cursan {friend.commonCurrentSubjectsCount}{' '}
                        {friend.commonCurrentSubjectsCount === 1 ? 'materia' : 'materias'} juntos
                      </span>
                    )}
                  </div>

                  <div>
                    <p className="text-[11px] font-semibold uppercase tracking-wide text-faint">
                      Materias en curso
                    </p>
                    {previewSubjects.length === 0 ? (
                      <p className="mt-1.5 text-xs text-muted">
                        Todavía no marcó materias en curso.
                      </p>
                    ) : (
                      <div className="mt-2 flex flex-wrap gap-1.5">
                        {previewSubjects.map((subject) => (
                          <Link
                            key={subject.subjectId}
                            to={`/subjects/${subject.subjectId}`}
                            className={`inline-flex items-center gap-1 rounded-lg border px-2 py-1 text-xs font-medium transition-colors ${
                              subject.isSharedWithMe
                                ? 'border-accent-border bg-accent-soft text-accent-text hover:bg-accent-soft-strong'
                                : 'border-line-faint bg-subtle text-secondary hover:border-line-strong'
                            }`}
                          >
                            <span className="font-semibold">{subject.code}</span>
                            <span className="max-w-[11rem] truncate">{subject.name}</span>
                          </Link>
                        ))}
                        {extraCount > 0 && (
                          <span className="inline-flex items-center rounded-lg bg-inset px-2 py-1 text-xs font-medium text-muted">
                            +{extraCount} más
                          </span>
                        )}
                      </div>
                    )}
                  </div>
                </div>

                <div className="flex flex-wrap items-center justify-between gap-2 border-t border-line-faint pt-3.5">
                  <Link
                    to={`/amigos/${friend.userId}`}
                    className="btn btn-primary btn-sm flex-1"
                  >
                    Ver progreso compartido
                    <ArrowRightIcon className="h-4 w-4" />
                  </Link>

                  {isConfirming ? (
                    <div className="flex items-center gap-1.5">
                      <button
                        type="button"
                        onClick={() => void onRemove(friend)}
                        disabled={isRemoving}
                        className="btn btn-danger btn-sm"
                      >
                        {isRemoving ? 'Eliminando…' : 'Confirmar'}
                      </button>
                      <button
                        type="button"
                        onClick={() => onConfirmRemoveChange(null)}
                        disabled={isRemoving}
                        className="btn btn-secondary btn-sm"
                      >
                        Cancelar
                      </button>
                    </div>
                  ) : (
                    <button
                      type="button"
                      onClick={() => onConfirmRemoveChange(friend.userId)}
                      className="btn btn-ghost btn-sm text-muted hover:text-danger"
                    >
                      Eliminar
                    </button>
                  )}
                </div>
              </article>
            )
          })}
        </div>
      )}
    </div>
  )
}

function RequestsTab({
  requests,
  loading,
  busyKey,
  onAccept,
  onReject,
  onCancel,
  onGoToSearch,
}: {
  requests: FriendRequestsOverview
  loading: boolean
  busyKey: string | null
  onAccept: (item: FriendRequest) => void
  onReject: (item: FriendRequest) => void
  onCancel: (item: FriendRequest) => void
  onGoToSearch: () => void
}) {
  if (loading) {
    return <ListSkeleton rows={4} />
  }

  return (
    <div className="grid gap-6 lg:grid-cols-2">
      <section className="card p-5">
        <div className="flex items-center justify-between gap-2">
          <div>
            <h2 className="section-title">Solicitudes recibidas</h2>
            <p className="mt-0.5 text-sm text-muted">
              Aceptá una invitación para compartir tus materias en curso y tu avance.
            </p>
          </div>
          {requests.incoming.length > 0 && (
            <span className="badge bg-warning-soft text-warning">
              {requests.incoming.length}
            </span>
          )}
        </div>

        {requests.incoming.length === 0 ? (
          <div className="mt-4 rounded-xl border border-dashed border-line-strong px-5 py-8 text-center">
            <span className="mx-auto flex h-11 w-11 items-center justify-center rounded-2xl bg-subtle text-faint">
              <UserCheckIcon className="h-5 w-5" />
            </span>
            <p className="mt-3 text-sm font-semibold text-primary">
              No tenés solicitudes recibidas pendientes
            </p>
            <p className="mt-1 text-xs text-muted">
              Cuando un compañero te agregue, vas a recibir una notificación arriba y podrás aceptarla acá.
            </p>
          </div>
        ) : (
          <ul className="mt-4 space-y-3">
            {requests.incoming.map((item) => {
              const isBusy =
                busyKey === `accept-${item.friendshipId}` ||
                busyKey === `reject-${item.friendshipId}`

              return (
                <li
                  key={item.friendshipId}
                  className="rounded-xl border border-line-faint bg-subtle/50 p-4"
                >
                  <div className="flex flex-wrap items-center justify-between gap-3">
                    <div className="flex min-w-0 items-center gap-3">
                      <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-accent-soft text-xs font-bold text-accent-text">
                        {getInitials(item.fullName)}
                      </span>
                      <div className="min-w-0">
                        <p className="truncate text-sm font-semibold text-primary">{item.fullName}</p>
                        <p className="truncate text-xs text-muted">{item.emailHint}</p>
                        <p className="mt-0.5 text-[11px] text-faint">
                          {item.reputationPoints} pts · {formatRelativeTime(item.createdAt)}
                        </p>
                      </div>
                    </div>

                    <div className="flex items-center gap-2">
                      <button
                        type="button"
                        onClick={() => onAccept(item)}
                        disabled={isBusy}
                        className="btn btn-primary btn-sm"
                      >
                        <CheckIcon className="h-4 w-4" />
                        {busyKey === `accept-${item.friendshipId}` ? 'Aceptando…' : 'Aceptar'}
                      </button>
                      <button
                        type="button"
                        onClick={() => onReject(item)}
                        disabled={isBusy}
                        className="btn btn-secondary btn-sm"
                      >
                        Rechazar
                      </button>
                    </div>
                  </div>
                </li>
              )
            })}
          </ul>
        )}
      </section>

      <section className="card p-5">
        <div className="flex items-center justify-between gap-2">
          <div>
            <h2 className="section-title">Solicitudes enviadas</h2>
            <p className="mt-0.5 text-sm text-muted">
              Invitaciones que todavía esperan respuesta del otro estudiante.
            </p>
          </div>
          {requests.outgoing.length > 0 && (
            <span className="badge bg-inset text-secondary">{requests.outgoing.length}</span>
          )}
        </div>

        {requests.outgoing.length === 0 ? (
          <div className="mt-4 rounded-xl border border-dashed border-line-strong px-5 py-8 text-center">
            <span className="mx-auto flex h-11 w-11 items-center justify-center rounded-2xl bg-subtle text-faint">
              <ClockIcon className="h-5 w-5" />
            </span>
            <p className="mt-3 text-sm font-semibold text-primary">
              No tenés solicitudes enviadas pendientes
            </p>
            <p className="mt-1 text-xs text-muted">
              Buscá a tus compañeros por nombre o correo institucional para sumarlos.
            </p>
            <button
              type="button"
              onClick={onGoToSearch}
              className="btn btn-secondary btn-sm mt-4"
            >
              <SearchIcon className="h-4 w-4" />
              Buscar compañeros
            </button>
          </div>
        ) : (
          <ul className="mt-4 space-y-3">
            {requests.outgoing.map((item) => {
              const isCanceling = busyKey === `cancel-${item.friendshipId}`

              return (
                <li
                  key={item.friendshipId}
                  className="rounded-xl border border-line-faint bg-subtle/50 p-4"
                >
                  <div className="flex flex-wrap items-center justify-between gap-3">
                    <div className="flex min-w-0 items-center gap-3">
                      <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-inset text-xs font-bold text-secondary">
                        {getInitials(item.fullName)}
                      </span>
                      <div className="min-w-0">
                        <div className="flex flex-wrap items-center gap-1.5">
                          <p className="truncate text-sm font-semibold text-primary">
                            {item.fullName}
                          </p>
                          <span className="badge bg-warning-soft text-warning">Pendiente</span>
                        </div>
                        <p className="truncate text-xs text-muted">{item.emailHint}</p>
                        <p className="mt-0.5 text-[11px] text-faint">
                          Enviada {formatRelativeTime(item.createdAt).toLowerCase()}
                        </p>
                      </div>
                    </div>

                    <button
                      type="button"
                      onClick={() => onCancel(item)}
                      disabled={isCanceling}
                      className="btn btn-secondary btn-sm text-danger"
                    >
                      {isCanceling ? 'Cancelando…' : 'Cancelar'}
                    </button>
                  </div>
                </li>
              )
            })}
          </ul>
        )}
      </section>
    </div>
  )
}

function SearchStudentsTab({
  query,
  debouncedQuery,
  results,
  searching,
  error,
  busyKey,
  onQueryChange,
  onSendRequest,
  onAccept,
  onReject,
  onCancel,
}: {
  query: string
  debouncedQuery: string
  results: StudentSearchResult[] | null
  searching: boolean
  error: string | null
  busyKey: string | null
  onQueryChange: (value: string) => void
  onSendRequest: (student: StudentSearchResult) => Promise<void>
  onAccept: (student: StudentSearchResult) => void
  onReject: (student: StudentSearchResult) => void
  onCancel: (student: StudentSearchResult) => void
}) {
  return (
    <div className="space-y-4">
      <div className="card p-4">
        <label htmlFor="student-search-input" className="label">
          Buscá por nombre, apellido o correo @alumno.unlam.edu.ar
        </label>
        <div className="relative">
          <span className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-faint">
            <SearchIcon className="h-4 w-4" />
          </span>
          <input
            id="student-search-input"
            type="search"
            autoFocus
            value={query}
            onChange={(event) => onQueryChange(event.target.value)}
            placeholder="Ej.: Ana Gómez, jperez, maria.lopez@alumno.unlam.edu.ar…"
            className="input bg-subtle py-2.5 pl-10 pr-9"
          />
          {query && (
            <button
              type="button"
              onClick={() => onQueryChange('')}
              aria-label="Limpiar búsqueda"
              className="absolute right-2.5 top-1/2 -translate-y-1/2 rounded-md p-1 text-faint hover:bg-inset hover:text-secondary"
            >
              <XIcon className="h-4 w-4" />
            </button>
          )}
        </div>
        <p className="mt-2.5 flex items-center gap-1.5 text-xs text-muted">
          <LockIcon className="h-3.5 w-3.5 shrink-0 text-faint" />
          Por privacidad, en la búsqueda solo se muestran datos básicos. El progreso y las materias en
          curso solo se ven una vez aceptada la amistad.
        </p>
      </div>

      {error && <Alert variant="error">{error}</Alert>}

      {searching && <ListSkeleton rows={4} />}

      {!searching && debouncedQuery.length > 0 && debouncedQuery.length < 2 && (
        <Alert variant="info">Escribí al menos 2 caracteres para buscar compañeros.</Alert>
      )}

      {!searching && !results && debouncedQuery.length === 0 && (
        <EmptyState
          icon={<UserPlusIcon className="h-7 w-7" />}
          title="Encontrá a tus compañeros de cursada"
          description="Ingresá un nombre, apellido o correo institucional para enviar una solicitud de amistad. Cuando la acepten, ambos podrán ver las materias que cursan juntos y su progreso."
        />
      )}

      {!searching && results && results.length === 0 && (
        <EmptyState
          icon={<SearchIcon className="h-7 w-7" />}
          title={`Sin resultados para “${debouncedQuery}”`}
          description="Verificá el nombre o probá buscando por el prefijo de su correo @alumno.unlam.edu.ar."
        />
      )}

      {!searching && results && results.length > 0 && (
        <section className="space-y-2.5">
          <p className="text-sm text-muted">
            {results.length} {results.length === 1 ? 'estudiante encontrado' : 'estudiantes encontrados'}
          </p>

          {results.map((student) => {
            const isSending = busyKey === `send-${student.userId}`
            const isAccepting = student.friendshipId !== null && busyKey === `accept-${student.friendshipId}`
            const isRejecting = student.friendshipId !== null && busyKey === `reject-${student.friendshipId}`
            const isCanceling = student.friendshipId !== null && busyKey === `cancel-${student.friendshipId}`
            const isBusy = isSending || isAccepting || isRejecting || isCanceling

            return (
              <article
                key={student.userId}
                className="card flex flex-wrap items-center justify-between gap-4 p-4"
              >
                <div className="flex min-w-0 items-center gap-3.5">
                  <span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-inset text-xs font-bold text-secondary">
                    {getInitials(student.fullName)}
                  </span>
                  <div className="min-w-0">
                    <div className="flex flex-wrap items-center gap-2">
                      <h3 className="truncate font-semibold text-primary">{student.fullName}</h3>
                      {student.role !== 'Student' && (
                        <span className="badge bg-inset text-secondary">
                          {formatRoleLabel(student.role)}
                        </span>
                      )}
                    </div>
                    <p className="truncate text-xs text-muted">{student.emailHint}</p>
                    <p className="mt-0.5 inline-flex items-center gap-1 text-xs text-faint">
                      <StarIcon className="h-3.5 w-3.5 text-warning" />
                      {student.reputationPoints} pts de reputación
                    </p>
                  </div>
                </div>

                <div className="flex flex-wrap items-center gap-2">
                  {student.relationshipStatus === 'None' && (
                    <button
                      type="button"
                      onClick={() => void onSendRequest(student)}
                      disabled={isBusy}
                      className="btn btn-primary btn-sm"
                    >
                      <UserPlusIcon className="h-4 w-4" />
                      {isSending ? 'Enviando…' : 'Agregar amigo'}
                    </button>
                  )}

                  {student.relationshipStatus === 'OutgoingPending' && (
                    <>
                      <span className="badge bg-warning-soft text-warning">
                        <ClockIcon className="h-3.5 w-3.5" />
                        Solicitud enviada
                      </span>
                      <button
                        type="button"
                        onClick={() => onCancel(student)}
                        disabled={isBusy}
                        className="btn btn-secondary btn-sm"
                      >
                        {isCanceling ? 'Cancelando…' : 'Cancelar'}
                      </button>
                    </>
                  )}

                  {student.relationshipStatus === 'IncomingPending' && (
                    <>
                      <span className="badge bg-accent-soft text-accent-text">
                        Te envió solicitud
                      </span>
                      <button
                        type="button"
                        onClick={() => onAccept(student)}
                        disabled={isBusy}
                        className="btn btn-primary btn-sm"
                      >
                        <CheckIcon className="h-4 w-4" />
                        {isAccepting ? 'Aceptando…' : 'Aceptar'}
                      </button>
                      <button
                        type="button"
                        onClick={() => onReject(student)}
                        disabled={isBusy}
                        className="btn btn-secondary btn-sm"
                      >
                        Rechazar
                      </button>
                    </>
                  )}

                  {student.relationshipStatus === 'Friends' && (
                    <>
                      <span className="badge bg-success-soft text-success">
                        <UserCheckIcon className="h-3.5 w-3.5" />
                        Amigos
                      </span>
                      <Link
                        to={`/amigos/${student.userId}`}
                        className="btn btn-secondary btn-sm"
                      >
                        Ver progreso
                        <ArrowRightIcon className="h-3.5 w-3.5" />
                      </Link>
                    </>
                  )}
                </div>
              </article>
            )
          })}
        </section>
      )}
    </div>
  )
}
