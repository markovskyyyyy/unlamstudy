import { useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { ApiError } from '../api/client'
import { getFriendProgress, removeFriend } from '../api/friends'
import { Alert } from '../components/Alert'
import { ListSkeleton, Skeleton } from '../components/ui/Feedback'
import {
  BookOpenIcon,
  CheckIcon,
  ClipboardCheckIcon,
  LockIcon,
  TargetIcon,
  UserCheckIcon,
  UsersIcon,
} from '../components/ui/Icons'
import { ProgressBar, StatCard } from '../components/ui/StatCard'
import { useToast } from '../components/ui/toastContext'
import { formatDate } from '../lib/format'
import {
  careerCompletionPercentage,
  formatAverageGrade,
  formatRoleLabel,
  getInitials,
  notifySocialUpdated,
} from '../lib/friends'
import type { FriendSharedProgress } from '../types/api'

export function FriendProgressPage() {
  const { friendUserId } = useParams<{ friendUserId: string }>()
  const navigate = useNavigate()
  const { showToast } = useToast()

  const [progress, setProgress] = useState<FriendSharedProgress | null>(null)
  const [loadedFriendId, setLoadedFriendId] = useState<string | null>(null)
  const [forbidden, setForbidden] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [confirmRemove, setConfirmRemove] = useState(false)
  const [removing, setRemoving] = useState(false)

  const loading = Boolean(friendUserId) && loadedFriendId !== friendUserId

  useEffect(() => {
    if (!friendUserId) return

    let active = true

    getFriendProgress(friendUserId)
      .then((data) => {
        if (!active) return
        setProgress(data)
        setForbidden(false)
        setError(null)
      })
      .catch((cause) => {
        if (!active) return
        setProgress(null)
        if (cause instanceof ApiError && cause.status === 403) {
          setForbidden(true)
          setError(null)
        } else {
          setForbidden(false)
          setError(
            cause instanceof Error
              ? cause.message
              : 'No se pudo cargar el progreso compartido de este compañero.',
          )
        }
      })
      .finally(() => {
        if (active) setLoadedFriendId(friendUserId)
      })

    return () => {
      active = false
    }
  }, [friendUserId])

  const handleRemoveFriend = async () => {
    if (!progress) return
    setRemoving(true)
    try {
      await removeFriend(progress.userId)
      showToast('info', `Eliminaste a ${progress.fullName} de tu lista de amigos.`)
      notifySocialUpdated()
      navigate('/amigos')
    } catch (cause) {
      showToast(
        'error',
        cause instanceof Error ? cause.message : 'No se pudo eliminar la amistad.',
      )
      setRemoving(false)
    }
  }

  if (loading) {
    return (
      <div className="space-y-5">
        <Skeleton className="h-5 w-36" />
        <div className="card flex items-center gap-4 p-6">
          <Skeleton className="h-16 w-16 rounded-2xl" />
          <div className="flex-1 space-y-2">
            <Skeleton className="h-6 w-1/3" />
            <Skeleton className="h-4 w-1/2" />
          </div>
        </div>
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          {Array.from({ length: 4 }).map((_, index) => (
            <Skeleton key={index} className="h-24" />
          ))}
        </div>
        <ListSkeleton rows={3} />
      </div>
    )
  }

  if (forbidden) {
    return (
      <div className="space-y-4">
        <Link
          to="/amigos"
          className="inline-flex items-center gap-1.5 text-sm font-medium text-muted transition-colors hover:text-accent-text"
        >
          ← Volver a Amigos
        </Link>
        <div className="card flex flex-col items-center px-6 py-14 text-center">
          <span className="flex h-14 w-14 items-center justify-center rounded-2xl bg-warning-soft text-warning">
            <LockIcon className="h-7 w-7" />
          </span>
          <h1 className="mt-4 text-xl font-bold text-primary">Progreso compartido privado</h1>
          <p className="mt-2 max-w-md text-sm text-muted">
            Solo podés ver las materias en curso, materias aprobadas y el avance de estudio de
            compañeros con los que tengas una amistad aceptada.
          </p>
          <div className="mt-6 flex flex-wrap justify-center gap-2">
            <Link to="/amigos?tab=search" className="btn btn-primary btn-sm">
              Buscar compañeros
            </Link>
            <Link to="/amigos" className="btn btn-secondary btn-sm">
              Ir a Mis amigos
            </Link>
          </div>
        </div>
      </div>
    )
  }

  if (error || !progress) {
    return (
      <div className="space-y-4">
        <Link
          to="/amigos"
          className="inline-flex items-center gap-1.5 text-sm font-medium text-muted transition-colors hover:text-accent-text"
        >
          ← Volver a Amigos
        </Link>
        <Alert variant="error">{error ?? 'No se encontró el progreso del compañero.'}</Alert>
      </div>
    )
  }

  const friendCareerPct = careerCompletionPercentage(
    progress.approvedSubjectsCount,
    progress.totalCurriculumSubjects,
  )
  const myCareerPct = careerCompletionPercentage(
    progress.comparison.myApprovedSubjectsCount,
    progress.totalCurriculumSubjects,
  )

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <Link
          to="/amigos"
          className="inline-flex items-center gap-1.5 text-sm font-medium text-muted transition-colors hover:text-accent-text"
        >
          ← Volver a Amigos
        </Link>

        {confirmRemove ? (
          <div className="flex items-center gap-2">
            <span className="text-xs text-muted">¿Dejar de compartir progreso?</span>
            <button
              type="button"
              onClick={() => void handleRemoveFriend()}
              disabled={removing}
              className="btn btn-danger btn-sm"
            >
              {removing ? 'Eliminando…' : 'Sí, eliminar amigo'}
            </button>
            <button
              type="button"
              onClick={() => setConfirmRemove(false)}
              disabled={removing}
              className="btn btn-secondary btn-sm"
            >
              Cancelar
            </button>
          </div>
        ) : (
          <button
            type="button"
            onClick={() => setConfirmRemove(true)}
            className="btn btn-ghost btn-sm text-muted hover:text-danger"
          >
            Eliminar amigo
          </button>
        )}
      </div>

      <header className="card relative overflow-hidden p-6 sm:p-7">
        <div className="pointer-events-none absolute -right-16 -top-16 h-48 w-48 rounded-full bg-accent-soft blur-2xl" />
        <div className="relative flex flex-wrap items-center gap-5">
          <span className="flex h-16 w-16 items-center justify-center rounded-2xl bg-gradient-to-br from-emerald-600 to-emerald-900 text-xl font-bold text-white shadow-card">
            {getInitials(progress.fullName)}
          </span>
          <div className="min-w-0 flex-1">
            <div className="flex flex-wrap items-center gap-2">
              <h1 className="text-2xl font-bold tracking-tight text-primary">{progress.fullName}</h1>
              <span className="badge bg-success-soft text-success">
                <UserCheckIcon className="h-3.5 w-3.5" />
                Amigo aceptado
              </span>
              {progress.role !== 'Student' && (
                <span className="badge bg-inset text-secondary">
                  {formatRoleLabel(progress.role)}
                </span>
              )}
            </div>
            <p className="mt-0.5 truncate text-sm text-muted">{progress.emailHint}</p>
            <p className="mt-1 text-xs text-faint">
              Amigos desde {formatDate(progress.friendsSince)}
            </p>
          </div>

          <div className="flex flex-wrap gap-2">
            <div className="rounded-xl bg-warning-soft px-4 py-2 text-center">
              <p className="text-xl font-bold text-warning">{progress.reputationPoints}</p>
              <p className="text-[10px] font-semibold uppercase tracking-wide text-warning">
                Reputación
              </p>
            </div>
            <div className="rounded-xl bg-info-soft px-4 py-2 text-center">
              <p className="text-xl font-bold text-info">
                {formatAverageGrade(progress.averageSubjectGrade)}
              </p>
              <p className="text-[10px] font-semibold uppercase tracking-wide text-info">
                Promedio · {progress.approvedSubjectsCount}{' '}
                {progress.approvedSubjectsCount === 1 ? 'materia' : 'materias'}
              </p>
            </div>
          </div>
        </div>
      </header>

      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <StatCard
          label="En curso"
          value={progress.currentSubjectsCount}
          hint={
            progress.commonCurrentSubjectsCount > 0
              ? `${progress.commonCurrentSubjectsCount} en común con vos`
              : 'materias actuales'
          }
          icon={<BookOpenIcon className="h-5 w-5" />}
          tone="brand"
        />
        <StatCard
          label="Aprobadas"
          value={`${progress.approvedSubjectsCount}/${progress.totalCurriculumSubjects}`}
          hint={`${friendCareerPct}% del plan`}
          icon={<CheckIcon className="h-5 w-5" />}
          tone="emerald"
        />
        <StatCard
          label="Exámenes"
          value={progress.examAttempts}
          hint={progress.examAttempts > 0 ? `promedio ${progress.averageExamGrade}/10` : 'sin intentos'}
          icon={<ClipboardCheckIcon className="h-5 w-5" />}
          tone="sky"
        />
        <StatCard
          label="Guías"
          value={progress.guidesCompleted}
          hint={
            progress.guidesCompleted > 0
              ? `${progress.averageGuidePercentage}% de aciertos`
              : 'sin completar'
          }
          icon={<TargetIcon className="h-5 w-5" />}
          tone="amber"
        />
      </div>

      <section className="card p-5">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div>
            <h2 className="section-title">Progreso compartido</h2>
            <p className="mt-0.5 text-sm text-muted">
              Comparativa rápida de avance en la carrera y materias que cursan juntos.
            </p>
          </div>
          <div className="flex flex-wrap gap-2">
            <span className="badge bg-accent-soft text-accent-text">
              <UsersIcon className="h-3.5 w-3.5" />
              {progress.comparison.sharedCurrentSubjects.length} cursando juntos
            </span>
            <span className="badge bg-info-soft text-info">
              {progress.comparison.sharedApprovedSubjectsCount} aprobadas en común
            </span>
          </div>
        </div>

        <div className="mt-4 grid gap-4 sm:grid-cols-2">
          <div className="rounded-xl border border-line-faint bg-subtle/60 p-4">
            <ProgressBar
              value={friendCareerPct}
              label={`${progress.fullName} · ${progress.approvedSubjectsCount} de ${progress.totalCurriculumSubjects} aprobadas`}
              tone="emerald"
            />
          </div>
          <div className="rounded-xl border border-line-faint bg-subtle/60 p-4">
            <ProgressBar
              value={myCareerPct}
              label={`Vos · ${progress.comparison.myApprovedSubjectsCount} de ${progress.totalCurriculumSubjects} aprobadas`}
              tone="brand"
            />
          </div>
        </div>

        {progress.comparison.sharedCurrentSubjects.length > 0 && (
          <div className="mt-4 border-t border-line-faint pt-4">
            <p className="text-xs font-semibold uppercase tracking-wide text-accent-text">
              Materias que están cursando juntos ahora
            </p>
            <div className="mt-2 flex flex-wrap gap-2">
              {progress.comparison.sharedCurrentSubjects.map((subject) => (
                <Link
                  key={subject.subjectId}
                  to={`/subjects/${subject.subjectId}`}
                  className="inline-flex items-center gap-1.5 rounded-xl border border-accent-border bg-accent-soft px-3 py-1.5 text-xs font-semibold text-accent-text transition-colors hover:bg-accent-soft-strong"
                >
                  <span>{subject.code}</span>
                  <span>·</span>
                  <span>{subject.name}</span>
                </Link>
              ))}
            </div>
          </div>
        )}
      </section>

      <section className="card p-5">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div>
            <h2 className="section-title">Materias en curso</h2>
            <p className="mt-0.5 text-sm text-muted">
              Materias que {progress.fullName} marcó como cursando actualmente.
            </p>
          </div>
          <span className="badge bg-inset text-secondary">{progress.currentSubjects.length}</span>
        </div>

        {progress.currentSubjects.length === 0 ? (
          <div className="mt-4 rounded-xl border border-dashed border-line-strong p-6 text-center text-sm text-muted">
            {progress.fullName} todavía no marcó materias en curso.
          </div>
        ) : (
          <div className="mt-4 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {progress.currentSubjects.map((subject) => (
              <Link
                key={subject.subjectId}
                to={`/subjects/${subject.subjectId}`}
                className={`group rounded-xl border p-4 transition-all hover:-translate-y-0.5 ${
                  subject.isSharedWithMe
                    ? 'border-accent-border bg-accent-soft/40 hover:border-accent-border-strong'
                    : 'border-line-faint bg-subtle/40 hover:border-accent-border'
                }`}
              >
                <div className="flex flex-wrap items-center justify-between gap-1.5">
                  <span className="badge bg-inset text-secondary">{subject.code}</span>
                  <div className="flex items-center gap-1.5">
                    {subject.isSharedWithMe && (
                      <span className="badge bg-accent-soft-strong text-accent-text">
                        Cursan juntos
                      </span>
                    )}
                    <span className="text-xs text-faint">Año {subject.year}</span>
                  </div>
                </div>
                <p className="mt-2 font-semibold text-primary group-hover:text-accent-text">
                  {subject.name}
                </p>
              </Link>
            ))}
          </div>
        )}
      </section>

      <div className="grid gap-6 lg:grid-cols-2">
        <section className="card p-5">
          <div className="flex items-center justify-between gap-2">
            <div>
              <h2 className="section-title">Materias aprobadas</h2>
              <p className="mt-0.5 text-sm text-muted">
                Historial académico compartido con notas finales registradas.
              </p>
            </div>
            <span className="badge bg-info-soft text-info">{progress.approvedSubjects.length}</span>
          </div>

          {progress.approvedSubjects.length === 0 ? (
            <div className="mt-4 rounded-xl border border-dashed border-line-strong p-6 text-center text-sm text-muted">
              Todavía no registró materias aprobadas.
            </div>
          ) : (
            <ul className="mt-4 divide-y divide-line-faint">
              {progress.approvedSubjects.map((subject) => (
                <li key={subject.subjectId} className="flex items-center justify-between gap-3 py-3">
                  <div className="min-w-0">
                    <div className="flex flex-wrap items-center gap-1.5">
                      <span className="badge bg-inset text-secondary">{subject.code}</span>
                      <span className="text-xs text-faint">Año {subject.year}</span>
                      {subject.isApprovedByMe && (
                        <span className="badge bg-success-soft text-success">También la aprobaste</span>
                      )}
                    </div>
                    <Link
                      to={`/subjects/${subject.subjectId}`}
                      className="mt-1 block truncate text-sm font-semibold text-primary hover:text-accent-text"
                    >
                      {subject.name}
                    </Link>
                    <p className="text-xs text-faint">Aprobada el {formatDate(subject.approvedAt)}</p>
                  </div>
                  <span
                    className={`badge shrink-0 ${
                      subject.grade === null
                        ? 'bg-warning-soft text-warning'
                        : 'bg-info-soft text-info'
                    }`}
                  >
                    {subject.grade === null ? 'Sin nota' : `Nota ${subject.grade}`}
                  </span>
                </li>
              ))}
            </ul>
          )}
        </section>

        <section className="card p-5">
          <div className="flex items-center justify-between gap-2">
            <div>
              <h2 className="section-title">Práctica por materia</h2>
              <p className="mt-0.5 text-sm text-muted">
                Guías completadas y parciales practicados en la plataforma.
              </p>
            </div>
            <span className="badge bg-inset text-secondary">{progress.subjectActivity.length}</span>
          </div>

          {progress.subjectActivity.length === 0 ? (
            <div className="mt-4 rounded-xl border border-dashed border-line-strong p-6 text-center text-sm text-muted">
              Todavía no tiene guías completadas ni exámenes practicados.
            </div>
          ) : (
            <div className="mt-4 space-y-3.5">
              {progress.subjectActivity.map((item) => (
                <Link
                  key={item.subjectId}
                  to={`/subjects/${item.subjectId}`}
                  className="block rounded-xl border border-line-faint p-3.5 transition-colors hover:border-accent-border hover:bg-accent-soft/30"
                >
                  <div className="mb-2 flex items-center justify-between gap-2">
                    <p className="truncate text-sm font-semibold text-primary">
                      {item.subjectName}
                    </p>
                    <span className="badge bg-inset text-secondary">{item.subjectCode}</span>
                  </div>
                  <ProgressBar
                    value={item.averageGrade * 10}
                    label={`${item.guidesCompleted} ${item.guidesCompleted === 1 ? 'guía' : 'guías'} · ${item.examsTaken} ${item.examsTaken === 1 ? 'examen' : 'exámenes'}`}
                    tone={
                      item.averageGrade >= 7
                        ? 'emerald'
                        : item.averageGrade >= 4
                          ? 'amber'
                          : 'brand'
                    }
                  />
                </Link>
              ))}
            </div>
          )}
        </section>
      </div>
    </div>
  )
}
