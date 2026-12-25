import { useContext, useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { deleteSubjectVote, getSubjectVotes, upsertSubjectVote } from '../../api/subjectVotes'
import {
  DIFFICULTY_LEVELS,
  formatAverageDifficulty,
  getDifficultyLabel,
  getModalityLabel,
  getModalityPercentage,
  MODALITY_OPTIONS,
} from '../../lib/subjectVotes'
import type {
  RecommendedModality,
  SubjectVotes,
  VoteSummary,
} from '../../types/api'
import { Alert } from '../Alert'
import { Skeleton } from '../ui/Feedback'
import { LockIcon } from '../ui/Icons'
import { ToastContext } from '../ui/toastContext'

interface SubjectVotesCardProps {
  subjectId: string
  isAuthenticated: boolean
}

export function SubjectVotesCard({ subjectId, isAuthenticated }: SubjectVotesCardProps) {
  const toast = useContext(ToastContext)
  const [votes, setVotes] = useState<SubjectVotes | null>(null)
  const [loadedSubjectId, setLoadedSubjectId] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [selectedElectiveKey, setSelectedElectiveKey] = useState<string | null>(null)

  const loading = loadedSubjectId !== subjectId

  useEffect(() => {
    let active = true

    getSubjectVotes(subjectId)
      .then((data) => {
        if (!active) return
        setVotes(data)
        setError(null)
        if (data.isElectiveSlot && data.electives.length > 0) {
          setSelectedElectiveKey((current) =>
            current && data.electives.some((item) => item.key === current)
              ? current
              : data.electives[0].key,
          )
        } else {
          setSelectedElectiveKey(null)
        }
      })
      .catch(() => {
        if (!active) return
        setVotes(null)
        setError('No se pudieron cargar los votos de esta materia.')
      })
      .finally(() => {
        if (active) setLoadedSubjectId(subjectId)
      })

    return () => {
      active = false
    }
  }, [subjectId])

  const activeElective =
    votes?.isElectiveSlot
      ? votes.electives.find((item) => item.key === selectedElectiveKey) ?? votes.electives[0] ?? null
      : null

  const activeSummary: VoteSummary | null = votes?.isElectiveSlot
    ? activeElective?.votes ?? null
    : votes?.summary ?? null

  const formKey = activeElective
    ? `${subjectId}:${activeElective.key}:${activeSummary?.myVote?.updatedAt ?? 'none'}`
    : `${subjectId}:${activeSummary?.myVote?.updatedAt ?? 'none'}`

  const handleUpdated = (next: SubjectVotes, message: string, kind: 'success' | 'info') => {
    setVotes(next)
    toast?.showToast(kind, message)
  }

  return (
    <section className="card p-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="section-title">Dificultad y modalidad recomendada</h2>
          <p className="mt-1 max-w-2xl text-sm text-muted">
            Consenso de estudiantes sobre la dificultad real (1 Fácil a 6 Difícil) y la modalidad
            sugerida para cursarla.
          </p>
        </div>
        <span className="badge bg-inset text-secondary">
          <LockIcon className="h-3.5 w-3.5" />
          Votación anónima
        </span>
      </div>

      {loading && (
        <div className="mt-4 space-y-3">
          <Skeleton className="h-16 w-full" />
          <Skeleton className="h-24 w-full" />
        </div>
      )}

      {!loading && error && (
        <div className="mt-4">
          <Alert variant="error">{error}</Alert>
        </div>
      )}

      {!loading && votes && (
        <div className="mt-5 space-y-5">
          {votes.isElectiveSlot && votes.electives.length > 0 && (
            <div className="space-y-2.5">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h3 className="text-xs font-semibold uppercase tracking-wide text-muted">
                  Elegí la electiva específica para ver o registrar tu voto
                </h3>
                <span className="text-xs text-faint">
                  Los votos se comparten entre Electiva I, II y III
                </span>
              </div>

              <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3" role="tablist" aria-label="Electivas">
                {votes.electives.map((elective) => {
                  const isSelected = activeElective?.key === elective.key
                  return (
                    <button
                      key={elective.key}
                      type="button"
                      role="tab"
                      aria-selected={isSelected}
                      onClick={() => setSelectedElectiveKey(elective.key)}
                      className={`rounded-xl border p-3 text-left transition-colors ${
                        isSelected
                          ? 'border-accent-border bg-accent-soft/70 ring-1 ring-accent'
                          : 'border-line bg-subtle/60 hover:border-accent-border hover:bg-accent-soft/30'
                      }`}
                    >
                      <div className="flex flex-wrap items-center justify-between gap-1.5">
                        <span className="badge bg-inset text-secondary">{elective.code}</span>
                        <div className="flex items-center gap-1.5">
                          {elective.votes.myVote && (
                            <span className="badge bg-success-soft text-success">Tu voto</span>
                          )}
                          <span className="text-[11px] font-medium text-faint">
                            {elective.votes.totalVotes > 0
                              ? `${formatAverageDifficulty(elective.votes.averageDifficulty)}/6`
                              : 'Sin votos'}
                          </span>
                        </div>
                      </div>
                      <p className="mt-1.5 text-sm font-semibold text-primary">{elective.name}</p>
                    </button>
                  )
                })}
              </div>
            </div>
          )}

          {activeSummary && (
            <div className="grid gap-5 lg:grid-cols-2">
              <VoteSummaryPanel
                summary={activeSummary}
                title={activeElective ? activeElective.name : undefined}
              />

              {isAuthenticated ? (
                <VoteFormPanel
                  key={formKey}
                  subjectId={subjectId}
                  electiveKey={activeElective?.key ?? null}
                  targetLabel={activeElective ? activeElective.name : 'esta materia'}
                  currentVote={activeSummary.myVote}
                  onUpdated={handleUpdated}
                />
              ) : (
                <div className="flex flex-col items-start justify-center rounded-2xl border border-dashed border-line-strong bg-subtle/50 p-5">
                  <p className="text-sm font-semibold text-primary">
                    ¿Ya cursaste {activeElective ? activeElective.name : 'esta materia'}?
                  </p>
                  <p className="mt-1 text-sm text-muted">
                    Iniciá sesión con tu correo institucional <code>@alumno.unlam.edu.ar</code> para
                    sumar tu voto anónimo y ayudar a otros estudiantes.
                  </p>
                  <Link to="/login" className="btn btn-primary btn-sm mt-4">
                    Ingresar para votar
                  </Link>
                </div>
              )}
            </div>
          )}
        </div>
      )}
    </section>
  )
}

function VoteSummaryPanel({
  summary,
  title,
}: {
  summary: VoteSummary
  title?: string
}) {
  return (
    <div className="space-y-4 rounded-2xl border border-line bg-subtle/50 p-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          {title && <p className="text-xs font-semibold uppercase tracking-wide text-accent-text">{title}</p>}
          <p className="mt-0.5 text-sm font-semibold text-primary">Consenso de la comunidad</p>
          <p className="text-xs text-muted">
            {summary.totalVotes === 0
              ? 'Todavía no hay votos registrados.'
              : `${summary.totalVotes} ${summary.totalVotes === 1 ? 'voto anónimo' : 'votos anónimos'}`}
          </p>
        </div>

        <div className="flex gap-2">
          <div className="rounded-xl bg-surface px-3 py-1.5 text-center ring-1 ring-line">
            <p className="text-lg font-bold text-primary">
              {formatAverageDifficulty(summary.averageDifficulty)}
            </p>
            <p className="text-[10px] font-semibold uppercase tracking-wide text-faint">
              {summary.averageDifficulty === null
                ? 'Sin datos'
                : getDifficultyLabel(summary.averageDifficulty)}
            </p>
          </div>
          {summary.recommendedModality && (
            <div className="rounded-xl bg-accent-soft px-3 py-1.5 text-center">
              <p className="text-sm font-bold text-accent-text">
                {getModalityLabel(summary.recommendedModality)}
              </p>
              <p className="text-[10px] font-semibold uppercase tracking-wide text-accent-text">
                Recomendada
              </p>
            </div>
          )}
        </div>
      </div>

      <div className="space-y-1.5">
        <p className="text-xs font-semibold uppercase tracking-wide text-muted">
          Distribución de dificultad
        </p>
        {summary.difficultyDistribution.map((item) => {
          const pct = getModalityPercentage(item.count, summary.totalVotes)
          return (
            <div key={item.level} className="flex items-center gap-2 text-xs">
              <span className="w-24 shrink-0 text-secondary">
                {item.level} · {getDifficultyLabel(item.level)}
              </span>
              <div className="h-2 flex-1 overflow-hidden rounded-full bg-inset">
                <div
                  className="h-full rounded-full bg-accent transition-all duration-300"
                  style={{ width: `${pct}%` }}
                />
              </div>
              <span className="w-8 shrink-0 text-right font-medium text-muted">{item.count}</span>
            </div>
          )
        })}
      </div>

      <div className="space-y-1.5 border-t border-line-faint pt-3">
        <p className="text-xs font-semibold uppercase tracking-wide text-muted">
          Modalidad recomendada
        </p>
        <div className="grid grid-cols-3 gap-2">
          {summary.modalityDistribution.map((item) => {
            const pct = getModalityPercentage(item.count, summary.totalVotes)
            const isTop =
              summary.totalVotes > 0 && summary.recommendedModality === item.modality

            return (
              <div
                key={item.modality}
                className={`rounded-xl border px-2.5 py-2 text-center ${
                  isTop
                    ? 'border-accent-border bg-accent-soft/60'
                    : 'border-line bg-surface'
                }`}
              >
                <p className="text-xs font-semibold text-primary">
                  {getModalityLabel(item.modality)}
                </p>
                <p className={`text-sm font-bold ${isTop ? 'text-accent-text' : 'text-secondary'}`}>
                  {pct}%
                </p>
                <p className="text-[10px] text-faint">
                  {item.count} {item.count === 1 ? 'voto' : 'votos'}
                </p>
              </div>
            )
          })}
        </div>
      </div>
    </div>
  )
}

function VoteFormPanel({
  subjectId,
  electiveKey,
  targetLabel,
  currentVote,
  onUpdated,
}: {
  subjectId: string
  electiveKey: string | null
  targetLabel: string
  currentVote: VoteSummary['myVote']
  onUpdated: (next: SubjectVotes, message: string, kind: 'success' | 'info') => void
}) {
  const [difficulty, setDifficulty] = useState<number>(currentVote?.difficulty ?? 3)
  const [modality, setModality] = useState<RecommendedModality>(
    currentVote?.recommendedModality ?? 'Cuatrimestre',
  )
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const handleSave = async () => {
    setError(null)
    setSaving(true)
    try {
      const updated = await upsertSubjectVote(subjectId, {
        difficulty,
        recommendedModality: modality,
        electiveKey,
      })
      onUpdated(
        updated,
        currentVote
          ? `Actualizaste tu voto anónimo para ${targetLabel}.`
          : `Registramos tu voto anónimo para ${targetLabel}.`,
        'success',
      )
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'No se pudo guardar tu voto.')
    } finally {
      setSaving(false)
    }
  }

  const handleDelete = async () => {
    setError(null)
    setSaving(true)
    try {
      const updated = await deleteSubjectVote(subjectId, electiveKey)
      onUpdated(updated, `Quitaste tu voto de ${targetLabel}.`, 'info')
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'No se pudo quitar tu voto.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="space-y-4 rounded-2xl border border-line bg-surface p-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <h3 className="text-sm font-semibold text-primary">
            {currentVote ? 'Actualizar mi voto' : 'Registrar mi voto'}
          </h3>
          <p className="text-xs text-muted">
            Tu identidad nunca se muestra; podés cambiar o quitar tu voto cuando quieras.
          </p>
        </div>
        {currentVote && (
          <span className="badge bg-success-soft text-success">
            {currentVote.difficulty}/6 · {getModalityLabel(currentVote.recommendedModality)}
          </span>
        )}
      </div>

      {error && <Alert variant="error">{error}</Alert>}

      <div className="space-y-2">
        <p className="text-xs font-semibold uppercase tracking-wide text-muted">
          Dificultad (1 Fácil → 6 Difícil)
        </p>
        <div className="grid grid-cols-2 gap-1.5 sm:grid-cols-3">
          {DIFFICULTY_LEVELS.map((level) => {
            const selected = difficulty === level.value
            return (
              <button
                key={level.value}
                type="button"
                onClick={() => setDifficulty(level.value)}
                disabled={saving}
                aria-pressed={selected}
                className={`rounded-lg border px-2.5 py-2 text-left text-xs font-medium transition-colors ${
                  selected
                    ? 'border-accent bg-accent text-white'
                    : 'border-line bg-subtle/60 text-secondary hover:border-accent-border hover:bg-accent-soft/40'
                }`}
              >
                <span className="font-bold">{level.value}</span> · {level.label}
              </button>
            )
          })}
        </div>
      </div>

      <div className="space-y-2">
        <p className="text-xs font-semibold uppercase tracking-wide text-muted">
          Modalidad recomendada
        </p>
        <div className="grid grid-cols-3 gap-2">
          {MODALITY_OPTIONS.map((option) => {
            const selected = modality === option.value
            return (
              <button
                key={option.value}
                type="button"
                onClick={() => setModality(option.value)}
                disabled={saving}
                aria-pressed={selected}
                className={`rounded-lg border px-2.5 py-2 text-xs font-semibold transition-colors ${
                  selected
                    ? 'border-accent bg-accent text-white'
                    : 'border-line bg-subtle/60 text-secondary hover:border-accent-border hover:bg-accent-soft/40'
                }`}
              >
                {option.label}
              </button>
            )
          })}
        </div>
      </div>

      <div className="flex flex-wrap gap-2 pt-1">
        <button
          type="button"
          onClick={() => void handleSave()}
          disabled={saving}
          className="btn btn-primary btn-sm"
        >
          {saving ? 'Guardando…' : currentVote ? 'Actualizar voto' : 'Guardar voto'}
        </button>
        {currentVote && (
          <button
            type="button"
            onClick={() => void handleDelete()}
            disabled={saving}
            className="btn btn-secondary btn-sm text-danger"
          >
            Quitar voto
          </button>
        )}
      </div>
    </div>
  )
}
