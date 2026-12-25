import { useCallback, useEffect, useState } from 'react'
import type { ComponentType } from 'react'
import { Link, useParams } from 'react-router-dom'
import { getSubjectOverview } from '../api/discovery'
import { getExamsBySubject } from '../api/exams'
import { getGuidesBySubject } from '../api/guides'
import { getApprovedResourcesByUnit } from '../api/resources'
import { clearSubjectApproval, markSubjectApproved } from '../api/subjects'
import {
  cancelUnitProposal,
  createUnitProposal,
  getMyUnitProposals,
  updateUnitProposal,
} from '../api/unitProposals'
import { useAuth } from '../auth/authContext'
import { Alert } from '../components/Alert'
import { MarkdownView } from '../components/markdown/MarkdownView'
import { SubjectCorrelativesCard } from '../components/subjects/SubjectCorrelativesCard'
import { SubjectVotesCard } from '../components/subjects/SubjectVotesCard'
import { EmptyState, ListSkeleton, Skeleton } from '../components/ui/Feedback'
import {
  BoltIcon,
  BookOpenIcon,
  ClipboardCheckIcon,
  FileTextIcon,
  LayersIcon,
  PencilIcon,
  PlusIcon,
  ShuffleIcon,
} from '../components/ui/Icons'
import { useToast } from '../components/ui/toastContext'
import {
  examTypeLabels,
  formatDate,
  resourceTypeLabels,
  unitProposalStatusLabels,
} from '../lib/format'
import { parseGradeInput, SUBJECT_GRADES } from '../lib/subjects'
import {
  buildDraftsFromProposal,
  buildDraftsFromUnits,
  buildUnitProposalRequest,
  createUnitDraft,
  findPreservedNumberConflict,
  nextDraftNumber,
  validateUnitDrafts,
} from '../lib/unitProposals'
import type { UnitProposalDraft } from '../lib/unitProposals'
import type {
  ExamSummary,
  GuideSummary,
  Resource,
  SubjectOverview,
  SubjectUnitOverview,
  UnitProposal,
} from '../types/api'

type Tab = 'resources' | 'guides' | 'exams'

const tabs: {
  id: Tab
  label: string
  icon: ComponentType<{ className?: string }>
}[] = [
  { id: 'resources', label: 'Apuntes', icon: FileTextIcon },
  { id: 'guides', label: 'Guías', icon: BookOpenIcon },
  { id: 'exams', label: 'Exámenes', icon: ClipboardCheckIcon },
]

export function SubjectDetailPage() {
  const { subjectId } = useParams<{ subjectId: string }>()

  return <SubjectDetail key={subjectId} subjectId={subjectId} />
}

function SubjectDetail({ subjectId }: { subjectId?: string }) {
  const { isAuthenticated, isModerator } = useAuth()
  const [subject, setSubject] = useState<SubjectOverview | null>(null)
  const [exams, setExams] = useState<ExamSummary[]>([])
  const [guides, setGuides] = useState<GuideSummary[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [tab, setTab] = useState<Tab>('resources')

  useEffect(() => {
    if (!subjectId) return

    let active = true

    Promise.allSettled([
      getSubjectOverview(subjectId),
      getExamsBySubject(subjectId),
      getGuidesBySubject(subjectId),
    ])
      .then(([overviewResult, examsResult, guidesResult]) => {
        if (!active) return

        if (overviewResult.status === 'fulfilled') {
          setSubject(overviewResult.value)
          setError(null)
        } else {
          setError('No se pudo cargar la materia solicitada.')
        }

        if (examsResult.status === 'fulfilled') setExams(examsResult.value)
        if (guidesResult.status === 'fulfilled') setGuides(guidesResult.value)
      })
      .finally(() => {
        if (active) setLoading(false)
      })

    return () => {
      active = false
    }
  }, [subjectId])

  if (loading) {
    return (
      <div className="space-y-5">
        <Skeleton className="h-4 w-32" />
        <div className="card space-y-3 p-6">
          <Skeleton className="h-5 w-24" />
          <Skeleton className="h-8 w-1/2" />
          <Skeleton className="h-4 w-1/3" />
        </div>
        <ListSkeleton rows={3} />
      </div>
    )
  }

  if (error || !subject) {
    return (
      <div className="space-y-4">
        <Alert variant="error">{error ?? 'No encontramos la materia solicitada.'}</Alert>
        <Link to="/dashboard" className="btn btn-secondary">
          ← Volver a las materias
        </Link>
      </div>
    )
  }

  const totalContents = subject.resourceCount + subject.examCount + subject.guideCount

  return (
    <div className="space-y-6">
      <nav className="flex items-center gap-2 text-sm text-muted">
        <Link to="/dashboard" className="hover:text-accent-text">Materias</Link>
        <span>/</span>
        <span className="truncate text-secondary">{subject.name}</span>
      </nav>

      <header className="relative overflow-hidden rounded-3xl border border-line bg-gradient-to-br from-surface via-surface to-accent-soft p-6 shadow-card sm:p-8">
        <div className="pointer-events-none absolute -right-10 -top-10 h-44 w-44 rounded-full bg-accent-soft-strong/60 blur-2xl" />
        <div className="relative flex flex-wrap items-start justify-between gap-5">
          <div className="max-w-2xl">
            <div className="flex flex-wrap items-center gap-2">
              <span className="badge bg-accent text-white">{subject.code}</span>
              <span className="badge bg-surface text-secondary ring-1 ring-line">Año {subject.year}</span>
              {subject.isApproved ? (
                <span className="badge bg-info-soft text-info">
                  Aprobada{subject.grade !== null ? ` · Nota ${subject.grade}` : ' · Sin nota'}
                </span>
              ) : (
                subject.isMine && (
                  <span className="badge bg-success-soft text-success">
                    <span className="h-1.5 w-1.5 rounded-full bg-success-solid" /> Cursando
                  </span>
                )
              )}
            </div>
            <h1 className="mt-3 text-3xl font-bold tracking-tight text-primary">{subject.name}</h1>
            <p className="mt-2 text-sm text-muted">
              {totalContents > 0
                ? `${subject.resourceCount} apuntes · ${subject.guideCount} guías · ${subject.examCount} exámenes`
                : 'Todavía no hay contenido publicado para esta materia.'}
            </p>
          </div>

          <div className="flex flex-wrap gap-2">
            <Link to={`/subjects/${subject.id}/practice/quick`} className="btn btn-primary btn-sm">
              Práctica rápida
            </Link>
            <Link to={`/subjects/${subject.id}/practice/mixed`} className="btn btn-secondary btn-sm">
              Práctica mixta
            </Link>
          </div>
        </div>

        {isAuthenticated && (
          <div className="relative mt-6 grid max-w-xl grid-cols-2 gap-2 sm:grid-cols-4">
            {[
              { label: 'Apuntes', value: subject.resourceCount },
              { label: 'Guías', value: subject.guideCount },
              { label: 'Completadas', value: subject.myCompletedGuides },
              { label: 'Exámenes', value: subject.myExamAttempts },
            ].map((item) => (
              <div key={item.label} className="rounded-xl border border-line bg-surface/80 px-3 py-2 text-center">
                <p className="text-lg font-bold text-primary">{item.value}</p>
                <p className="text-[10px] font-medium uppercase tracking-wide text-faint">{item.label}</p>
              </div>
            ))}
          </div>
        )}
      </header>

      {isAuthenticated && (
        <ApprovalCard
          subject={subject}
          onChanged={(changes) =>
            setSubject((current) => (current ? { ...current, ...changes } : current))
          }
        />
      )}

      <SubjectCorrelativesCard subject={subject} isAuthenticated={isAuthenticated} />

      <SubjectVotesCard subjectId={subject.id} isAuthenticated={isAuthenticated} />

      {isAuthenticated && <UnitProposalsSection subject={subject} />}

      <div className="flex gap-1 overflow-x-auto rounded-xl border border-line bg-surface p-1 shadow-card">
        {tabs.map((item) => {
          const Icon = item.icon
          const count =
            item.id === 'resources'
              ? subject.resourceCount
              : item.id === 'guides'
                ? subject.guideCount
                : subject.examCount

          return (
            <button
              key={item.id}
              type="button"
              onClick={() => setTab(item.id)}
              className={`flex shrink-0 items-center gap-2 rounded-lg px-4 py-2.5 text-sm font-semibold transition-colors ${
                tab === item.id
                  ? 'bg-accent text-white shadow-sm'
                  : 'text-secondary hover:bg-inset hover:text-primary'
              }`}
            >
              <Icon className="h-4 w-4" />
              {item.label}
              <span
                className={`rounded-full px-1.5 py-0.5 text-[10px] font-bold ${
                  tab === item.id ? 'bg-white/20' : 'bg-inset text-muted'
                }`}
              >
                {count}
              </span>
            </button>
          )
        })}
      </div>

      <div className="animate-fade-in">
        {tab === 'resources' && <ResourcesTab units={subject.units} isAuthenticated={isAuthenticated} />}
        {tab === 'guides' && (
          <GuidesTab
            guides={guides}
            isAuthenticated={isAuthenticated}
            isModerator={isModerator}
          />
        )}
        {tab === 'exams' && (
          <ExamsTab subjectId={subject.id} exams={exams} isAuthenticated={isAuthenticated} />
        )}
      </div>
    </div>
  )
}

function ApprovalCard({
  subject,
  onChanged,
}: {
  subject: SubjectOverview
  onChanged: (changes: Partial<SubjectOverview>) => void
}) {
  const [grade, setGrade] = useState(subject.grade?.toString() ?? '')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const handleSave = async () => {
    const parsed = parseGradeInput(grade)
    if (!parsed.ok) {
      setError(parsed.error)
      return
    }

    setError(null)
    setSaving(true)
    try {
      await markSubjectApproved(subject.id, parsed.grade)
      onChanged({ isMine: false, isApproved: true, grade: parsed.grade })
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'No se pudo guardar la aprobación.')
    } finally {
      setSaving(false)
    }
  }

  const handleClear = async () => {
    setError(null)
    setSaving(true)
    try {
      await clearSubjectApproval(subject.id)
      setGrade('')
      onChanged({ isMine: false, isApproved: false, grade: null })
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'No se pudo quitar la aprobación.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <section className="card p-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="section-title">Estado de la materia</h2>
          <p className="mt-1 text-sm text-muted">
            Marcala como aprobada con o sin nota final. La nota es la del acta de la cursada:
            es independiente de los exámenes y prácticas de la plataforma.
          </p>
        </div>
        {subject.isApproved && (
          <span className="badge bg-info-soft text-info">
            Aprobada{subject.grade !== null ? ` · Nota ${subject.grade}` : ' · Sin nota'}
          </span>
        )}
      </div>

      {error && (
        <div className="mt-4">
          <Alert variant="error">{error}</Alert>
        </div>
      )}

      <div className="mt-4 flex flex-wrap items-end gap-3">
        <div>
          <label htmlFor="subject-grade" className="label">
            Nota final
          </label>
          <select
            id="subject-grade"
            value={grade}
            onChange={(event) => setGrade(event.target.value)}
            className="input w-36"
          >
            <option value="">Sin nota</option>
            {SUBJECT_GRADES.map((value) => (
              <option key={value} value={value}>
                {value}
              </option>
            ))}
          </select>
          <p className="mt-1 text-xs text-faint">Opcional, entera de 4 a 10.</p>
        </div>
        <button
          type="button"
          onClick={() => void handleSave()}
          disabled={saving}
          className="btn btn-primary"
        >
          {saving ? 'Guardando…' : subject.isApproved ? 'Actualizar nota' : 'Marcar como aprobada'}
        </button>
        {subject.isApproved && (
          <button
            type="button"
            onClick={() => void handleClear()}
            disabled={saving}
            className="btn btn-secondary"
          >
            Quitar aprobación
          </button>
        )}
      </div>
    </section>
  )
}

function UnitProposalsSection({ subject }: { subject: SubjectOverview }) {
  const { showToast } = useToast()
  const [proposals, setProposals] = useState<UnitProposal[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [editing, setEditing] = useState<'new' | UnitProposal | null>(null)
  const [cancelTarget, setCancelTarget] = useState<UnitProposal | null>(null)
  const [cancelling, setCancelling] = useState(false)

  const load = useCallback(() => {
    return getMyUnitProposals(subject.id)
      .then((data) => {
        setProposals(data)
        setError(null)
      })
      .catch(() => setError('No se pudieron cargar tus propuestas de unidades.'))
      .finally(() => setLoading(false))
  }, [subject.id])

  useEffect(() => {
    void load()
  }, [load])

  const pending = proposals.find((proposal) => proposal.status === 'Pending') ?? null
  const history = proposals.filter((proposal) => proposal.status !== 'Pending')

  const handleSaved = () => {
    setEditing(null)
    setCancelTarget(null)
    setLoading(true)
    void load()
    showToast('success', 'Propuesta de unidades guardada. Queda pendiente de revisión.')
  }

  const handleCancel = async () => {
    if (!cancelTarget) return

    setCancelling(true)
    setError(null)

    try {
      await cancelUnitProposal(subject.id, cancelTarget.id)
      setCancelTarget(null)
      setLoading(true)
      await load()
      showToast('info', 'Propuesta de unidades cancelada.')
    } catch (cause) {
      setError(
        cause instanceof Error ? cause.message : 'No se pudo cancelar la propuesta de unidades.',
      )
    } finally {
      setCancelling(false)
    }
  }

  const startEditing = (proposal: UnitProposal) => {
    setCancelTarget(null)
    setEditing(proposal)
  }

  return (
    <section className="card p-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="section-title flex items-center gap-2">
            <LayersIcon className="h-4 w-4 text-accent-text" />
            Estructura de unidades
          </h2>
          <p className="mt-1 max-w-2xl text-sm text-muted">
            Proponé el listado completo de unidades de la materia. Un moderador lo revisa y, al
            aprobarse, las unidades con apuntes se conservan y las que quites sin contenido se
            eliminan.
          </p>
        </div>
        {pending ? (
          <span className="badge bg-warning-soft text-warning">Propuesta pendiente</span>
        ) : (
          <span className="badge bg-inset text-secondary">
            {subject.units.length}{' '}
            {subject.units.length === 1 ? 'unidad publicada' : 'unidades publicadas'}
          </span>
        )}
      </div>

      {error && (
        <div className="mt-4">
          <Alert variant="error">{error}</Alert>
        </div>
      )}

      {loading && !editing && (
        <p className="mt-4 text-sm text-muted">Cargando tus propuestas…</p>
      )}

      {!loading && !editing && !pending && (
        <button
          type="button"
          onClick={() => setEditing('new')}
          className="btn btn-secondary mt-4"
        >
          <PencilIcon className="h-4 w-4" />
          Proponer estructura
        </button>
      )}

      {!loading && !editing && pending && (
        <div className="mt-4 rounded-2xl border border-warning-border bg-warning-soft p-4">
          <div className="flex flex-wrap items-start justify-between gap-3">
            <div>
              <p className="text-sm font-semibold text-warning">
                Esperando revisión de un moderador
              </p>
              <p className="text-xs text-warning/80">
                Enviada el {formatDate(pending.createdAt)}
                {pending.updatedAt ? ` · editada el ${formatDate(pending.updatedAt)}` : ''}
              </p>
            </div>
            <div className="flex flex-wrap gap-2">
              <button
                type="button"
                onClick={() => startEditing(pending)}
                className="btn btn-secondary btn-sm"
              >
                <PencilIcon className="h-3.5 w-3.5" />
                Editar
              </button>
              {cancelTarget?.id === pending.id ? (
                <>
                  <button
                    type="button"
                    onClick={() => void handleCancel()}
                    disabled={cancelling}
                    className="btn btn-danger btn-sm"
                  >
                    {cancelling ? 'Cancelando…' : 'Confirmar cancelación'}
                  </button>
                  <button
                    type="button"
                    onClick={() => setCancelTarget(null)}
                    disabled={cancelling}
                    className="btn btn-secondary btn-sm"
                  >
                    Volver
                  </button>
                </>
              ) : (
                <button
                  type="button"
                  onClick={() => setCancelTarget(pending)}
                  className="btn btn-danger btn-sm"
                >
                  Cancelar propuesta
                </button>
              )}
            </div>
          </div>

          {pending.changeSummary && (
            <p className="mt-3 rounded-lg bg-surface/80 px-3 py-2 text-sm text-secondary">
              <span className="font-semibold text-primary">Resumen: </span>
              {pending.changeSummary}
            </p>
          )}

          <ol className="mt-3 flex flex-wrap gap-2">
            {pending.units.map((unit) => (
              <li
                key={`${unit.unitNumber}-${unit.title}`}
                className="flex items-center gap-2 rounded-lg border border-warning-border bg-surface px-3 py-1.5 text-sm"
              >
                <span className="flex h-6 w-6 items-center justify-center rounded-md bg-warning-solid/15 text-xs font-bold text-warning">
                  {unit.unitNumber}
                </span>
                <span className="text-secondary">{unit.title}</span>
                <span className="text-[10px] font-semibold uppercase tracking-wide text-faint">
                  {unit.existingUnitId ? 'existente' : 'nueva'}
                </span>
              </li>
            ))}
          </ol>
        </div>
      )}

      {editing && (
        <UnitProposalForm
          key={editing === 'new' ? 'new' : editing.id}
          subject={subject}
          proposal={editing === 'new' ? null : editing}
          onSaved={handleSaved}
          onCancel={() => setEditing(null)}
        />
      )}

      {!editing && history.length > 0 && (
        <div className="mt-5 border-t border-line-faint pt-4">
          <h3 className="text-xs font-semibold uppercase tracking-wide text-faint">
            Historial de propuestas
          </h3>
          <ul className="mt-2 space-y-2">
            {history.slice(0, 5).map((proposal) => (
              <li
                key={proposal.id}
                className="rounded-xl border border-line px-4 py-3 text-sm"
              >
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span
                    className={`badge ${
                      proposal.status === 'Approved'
                        ? 'bg-success-soft text-success'
                        : 'bg-danger-soft text-danger'
                    }`}
                  >
                    {unitProposalStatusLabels[proposal.status]}
                  </span>
                  <span className="text-xs text-faint">
                    {formatDate(proposal.updatedAt ?? proposal.createdAt)}
                  </span>
                </div>
                <p className="mt-1 text-xs text-muted">
                  {proposal.units.length}{' '}
                  {proposal.units.length === 1 ? 'unidad propuesta' : 'unidades propuestas'}
                  {proposal.changeSummary ? ` · ${proposal.changeSummary}` : ''}
                </p>
                {proposal.status === 'Rejected' && proposal.reviewNote && (
                  <p className="mt-1 text-xs text-danger">Motivo: {proposal.reviewNote}</p>
                )}
              </li>
            ))}
          </ul>
        </div>
      )}
    </section>
  )
}

function UnitProposalForm({
  subject,
  proposal,
  onSaved,
  onCancel,
}: {
  subject: SubjectOverview
  proposal: UnitProposal | null
  onSaved: () => void
  onCancel: () => void
}) {
  const [drafts, setDrafts] = useState<UnitProposalDraft[]>(() => {
    if (proposal) return buildDraftsFromProposal(proposal)
    if (subject.units.length > 0) return buildDraftsFromUnits(subject.units)
    return [createUnitDraft(1)]
  })
  const [changeSummary, setChangeSummary] = useState(proposal?.changeSummary ?? '')
  const [error, setError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  const updateDraft = (key: string, changes: Partial<UnitProposalDraft>) => {
    setDrafts((current) =>
      current.map((draft) => (draft.key === key ? { ...draft, ...changes } : draft)),
    )
  }

  const removeDraft = (key: string) => {
    setDrafts((current) => current.filter((draft) => draft.key !== key))
  }

  const addDraft = () => {
    setDrafts((current) => [...current, createUnitDraft(nextDraftNumber(current))])
  }

  const handleSubmit = async () => {
    const validation = validateUnitDrafts(drafts)

    if (!validation.ok) {
      setError(validation.error)
      return
    }

    const conflict = findPreservedNumberConflict(drafts, subject.units)

    if (conflict) {
      setError(conflict)
      return
    }

    setError(null)
    setSaving(true)
    const request = buildUnitProposalRequest(validation.units, changeSummary)

    try {
      if (proposal) {
        await updateUnitProposal(subject.id, proposal.id, request)
      } else {
        await createUnitProposal(subject.id, request)
      }

      onSaved()
    } catch (cause) {
      setError(
        cause instanceof Error ? cause.message : 'No se pudo guardar la propuesta de unidades.',
      )
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="mt-4 space-y-4 rounded-2xl border border-accent-border bg-accent-soft/30 p-4">
      <Alert variant="info">
        La propuesta reemplaza el listado completo de la materia. Las unidades existentes
        conservan sus apuntes; las que quites se eliminan solo si no tienen contenido.
      </Alert>

      {error && <Alert variant="error">{error}</Alert>}

      <div className="space-y-2">
        {drafts.map((draft, index) => (
          <div
            key={draft.key}
            className="flex flex-wrap items-center gap-2 rounded-xl border border-line bg-surface p-3"
          >
            <label className="sr-only" htmlFor={`unit-number-${draft.key}`}>
              Número de la unidad {index + 1}
            </label>
            <input
              id={`unit-number-${draft.key}`}
              type="number"
              min={1}
              max={999}
              inputMode="numeric"
              className="input w-20"
              value={draft.unitNumber}
              onChange={(event) => updateDraft(draft.key, { unitNumber: event.target.value })}
            />
            <label className="sr-only" htmlFor={`unit-title-${draft.key}`}>
              Título de la unidad {index + 1}
            </label>
            <input
              id={`unit-title-${draft.key}`}
              className="input min-w-0 flex-1"
              value={draft.title}
              maxLength={200}
              placeholder="Título de la unidad"
              onChange={(event) => updateDraft(draft.key, { title: event.target.value })}
            />
            <span
              className={`badge ${
                draft.existingUnitId
                  ? 'bg-info-soft text-info'
                  : 'bg-success-soft text-success'
              }`}
            >
              {draft.existingUnitId ? 'Existente' : 'Nueva'}
            </span>
            <button
              type="button"
              onClick={() => removeDraft(draft.key)}
              className="btn btn-danger btn-sm"
            >
              Quitar
            </button>
          </div>
        ))}
      </div>

      <button type="button" onClick={addDraft} className="btn btn-secondary btn-sm">
        <PlusIcon className="h-3.5 w-3.5" />
        Agregar unidad
      </button>

      <div>
        <label htmlFor="unit-proposal-summary" className="label">
          Resumen del cambio (opcional)
        </label>
        <textarea
          id="unit-proposal-summary"
          rows={3}
          maxLength={300}
          className="input resize-none"
          value={changeSummary}
          placeholder="Ej.: agrego la unidad 5 y actualizo los títulos según el programa 2026."
          onChange={(event) => setChangeSummary(event.target.value)}
        />
        <p className="mt-1 text-xs text-faint">{changeSummary.length}/300 caracteres.</p>
      </div>

      <div className="flex flex-wrap gap-2">
        <button
          type="button"
          onClick={() => void handleSubmit()}
          disabled={saving}
          className="btn btn-primary"
        >
          {saving ? 'Guardando…' : proposal ? 'Guardar cambios' : 'Enviar propuesta'}
        </button>
        <button type="button" onClick={onCancel} disabled={saving} className="btn btn-secondary">
          Cancelar
        </button>
      </div>
    </div>
  )
}

function ResourcesTab({
  units,
  isAuthenticated,
}: {
  units: SubjectUnitOverview[]
  isAuthenticated: boolean
}) {
  if (units.length === 0) {
    return (
      <EmptyState
        icon={<BookOpenIcon className="h-7 w-7" />}
        title="Sin unidades cargadas"
        description="La materia todavía no tiene unidades definidas."
      />
    )
  }

  return (
    <div className="space-y-3">
      {!isAuthenticated && (
        <Alert variant="info">Ingresá para proponer mejoras y compartir tus propios apuntes.</Alert>
      )}
      <div className="space-y-3">
        {units.map((unit) => (
          <UnitCard key={unit.id} unit={unit} isAuthenticated={isAuthenticated} />
        ))}
      </div>
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-dashed border-line-strong bg-surface px-5 py-4">
        <div>
          <p className="text-sm font-semibold text-primary">¿Tenés material de esta materia?</p>
          <p className="text-xs text-muted">
            Escribí un apunte Markdown y ganá 10 puntos de reputación al aprobarse.
          </p>
        </div>
        <Link to="/resources/new" className="btn btn-secondary btn-sm">
          <PlusIcon className="h-4 w-4" />
          Escribir apunte
        </Link>
      </div>
    </div>
  )
}

function UnitCard({
  unit,
  isAuthenticated,
}: {
  unit: SubjectUnitOverview
  isAuthenticated: boolean
}) {
  const [open, setOpen] = useState(false)
  const [resources, setResources] = useState<Resource[]>([])
  const [loaded, setLoaded] = useState(false)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (!open || loaded) return

    let active = true
    getApprovedResourcesByUnit(unit.id)
      .then((data) => {
        if (active) setResources(data)
      })
      .catch(() => {
        if (active) setError('No se pudieron cargar los apuntes de esta unidad.')
      })
      .finally(() => {
        if (active) {
          setLoaded(true)
          setLoading(false)
        }
      })

    return () => {
      active = false
    }
  }, [open, loaded, unit.id])

  const handleToggle = () => {
    const next = !open
    setOpen(next)
    if (next && !loaded) setLoading(true)
  }

  const notes = resources.filter(
    (resource) => resource.resourceType === 'Note' && Boolean(resource.content),
  )
  const links = resources.filter((resource) => resource.resourceType !== 'Note' && resource.url)

  return (
    <article className="card overflow-hidden">
      <button
        type="button"
        onClick={handleToggle}
        className="flex w-full items-center justify-between gap-3 px-5 py-4 text-left transition-colors hover:bg-subtle"
      >
        <span className="flex min-w-0 items-center gap-3">
          <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-accent-soft text-sm font-bold text-accent-text">
            {unit.unitNumber}
          </span>
          <span className="min-w-0">
            <span className="block truncate font-medium text-primary">{unit.title}</span>
            <span className="block text-xs text-faint">
              {unit.resourceCount} {unit.resourceCount === 1 ? 'apunte disponible' : 'apuntes disponibles'}
            </span>
          </span>
        </span>
        <span className={`text-muted transition-transform ${open ? 'rotate-180' : ''}`}>⌄</span>
      </button>

      {open && (
        <div className="space-y-4 border-t border-line-faint px-4 py-4 sm:px-5">
          {loading && <ListSkeleton rows={2} />}
          {error && <Alert variant="error">{error}</Alert>}

          {!loading && !error && resources.length === 0 && (
            <div className="rounded-xl border border-dashed border-line-strong px-4 py-5 text-center">
              <p className="text-sm text-muted">
                Todavía no hay apuntes aprobados para esta unidad.
              </p>
              {isAuthenticated && (
                <Link
                  to={`/resources/new?unitId=${unit.id}`}
                  className="btn btn-primary btn-sm mt-3"
                >
                  <PlusIcon className="h-4 w-4" />
                  Escribir el primero
                </Link>
              )}
            </div>
          )}

          {!loading && !error && notes.length > 0 && (
            <div className="space-y-4">
              {notes.map((note) => (
                <article key={note.id} className="rounded-2xl border border-line bg-surface">
                  <header className="flex flex-wrap items-start justify-between gap-3 border-b border-line-faint px-4 py-3 sm:px-5">
                    <div className="min-w-0">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="badge bg-accent-soft text-accent-text">Apunte</span>
                        <span className="text-[11px] font-medium text-faint">
                          Versión {note.version ?? 1}
                        </span>
                      </div>
                      <h3 className="mt-1 text-base font-semibold text-primary">{note.title}</h3>
                      <p className="text-xs text-faint">
                        Actualizado el {formatDate(note.updatedAt ?? note.createdAt)}
                      </p>
                    </div>
                    {isAuthenticated && (
                      <Link
                        to={`/notes/${note.id}/propose`}
                        className="btn btn-secondary btn-sm shrink-0"
                      >
                        <PencilIcon className="h-3.5 w-3.5" />
                        Proponer mejora
                      </Link>
                    )}
                  </header>
                  <div className="px-4 py-4 sm:px-5">
                    <MarkdownView content={note.content ?? ''} />
                  </div>
                </article>
              ))}
            </div>
          )}

          {!loading && !error && links.length > 0 && (
            <div>
              <p className="mb-2 text-xs font-semibold uppercase tracking-wide text-faint">
                Enlaces externos
              </p>
              <ul className="space-y-2">
                {links.map((resource) => (
                  <li key={resource.id}>
                    <a
                      href={resource.url ?? '#'}
                      target="_blank"
                      rel="noreferrer noopener"
                      className="flex items-center justify-between gap-3 rounded-xl border border-line-faint px-4 py-3 transition-colors hover:border-accent-border hover:bg-accent-soft/40"
                    >
                      <span className="min-w-0">
                        <span className="block truncate text-sm font-medium text-primary">
                          {resource.title}
                        </span>
                        <span className="text-xs text-faint">
                          {resourceTypeLabels[resource.resourceType]} ·{' '}
                          {formatDate(resource.createdAt)}
                        </span>
                      </span>
                      <span className="shrink-0 text-sm font-semibold text-accent-text">Abrir ↗</span>
                    </a>
                  </li>
                ))}
              </ul>
            </div>
          )}

          {!loading && !error && isAuthenticated && resources.length > 0 && (
            <Link
              to={`/resources/new?unitId=${unit.id}`}
              className="inline-flex items-center gap-1.5 text-sm font-semibold text-accent-text hover:underline"
            >
              <PlusIcon className="h-4 w-4" />
              Escribir otro apunte para esta unidad
            </Link>
          )}
        </div>
      )}
    </article>
  )
}

function GuidesTab({
  guides,
  isAuthenticated,
  isModerator,
}: {
  guides: GuideSummary[]
  isAuthenticated: boolean
  isModerator: boolean
}) {
  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="text-sm text-muted">Guías interactivas con lectura y preguntas de autoevaluación.</p>
        {isAuthenticated && (
          <Link to="/guides/import" className="btn btn-secondary btn-sm">
            + Importar guía
          </Link>
        )}
      </div>

      {guides.length === 0 ? (
        <EmptyState
          icon={<BookOpenIcon className="h-7 w-7" />}
          title="Todavía no hay guías para esta materia"
          description={
            isAuthenticated
              ? 'Importá una guía desde su JSON y sumá material para toda la comunidad.'
              : 'Ingresá para importar la primera guía de esta materia.'
          }
          action={
            <Link to={isAuthenticated ? '/guides/import' : '/login'} className="btn btn-primary btn-sm">
              {isAuthenticated ? 'Importar guía' : 'Ingresar'}
            </Link>
          }
        />
      ) : (
        <div className="grid gap-3 md:grid-cols-2">
          {guides.map((guide) => (
            <article key={guide.id} className="card flex flex-col p-5">
              <div className="flex items-start justify-between gap-2">
                <span className="badge bg-accent-soft text-accent-text">Guía de estudio</span>
                {isModerator && (
                  <Link to={`/guides/${guide.id}/edit`} className="text-xs font-semibold text-muted hover:text-accent-text">
                    Editar
                  </Link>
                )}
              </div>
              <h3 className="mt-2 font-semibold text-primary">{guide.title}</h3>
              {guide.description && <p className="mt-1 line-clamp-2 text-sm text-muted">{guide.description}</p>}
              <div className="mt-3 flex flex-wrap gap-2 text-xs text-faint">
                <span>{guide.topicCount} temas</span>
                <span>·</span>
                <span>{guide.questionCount} preguntas</span>
                <span>·</span>
                <span>{formatDate(guide.updatedAt ?? guide.createdAt)}</span>
              </div>
              <Link to={`/guides/${guide.id}`} className="btn btn-primary btn-sm mt-4 self-start">
                Estudiar guía →
              </Link>
            </article>
          ))}
        </div>
      )}

      {!isAuthenticated && guides.length > 0 && (
        <Alert variant="info">Ingresá para guardar tu progreso al completar una guía.</Alert>
      )}
    </div>
  )
}

function ExamsTab({
  subjectId,
  exams,
  isAuthenticated,
}: {
  subjectId: string
  exams: ExamSummary[]
  isAuthenticated: boolean
}) {
  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="text-sm text-muted">
          Corregí tus respuestas al instante y guardá el resultado para seguir tu evolución.
        </p>
        {isAuthenticated && (
          <Link to="/exams/import" className="btn btn-secondary btn-sm">
            + Importar examen
          </Link>
        )}
      </div>

      {exams.length === 0 ? (
        <EmptyState
          icon={<ClipboardCheckIcon className="h-7 w-7" />}
          title="Todavía no hay exámenes para esta materia"
          description={
            isAuthenticated
              ? 'Importá un parcial o final desde su JSON para que puedas practicarlo.'
              : 'Ingresá para importar el primer examen de esta materia.'
          }
          action={
            <Link to={isAuthenticated ? '/exams/import' : '/login'} className="btn btn-primary btn-sm">
              {isAuthenticated ? 'Importar examen' : 'Ingresar'}
            </Link>
          }
        />
      ) : (
        <>
          <div className="grid gap-3 sm:grid-cols-2">
            <Link
              to={`/subjects/${subjectId}/practice/quick`}
              className="card group flex items-center gap-4 p-5 transition-all hover:-translate-y-0.5 hover:border-accent-border"
            >
              <span className="flex h-11 w-11 items-center justify-center rounded-xl bg-accent-soft text-accent-text">
                <BoltIcon className="h-5 w-5" />
              </span>
              <div>
                <p className="font-semibold text-primary group-hover:text-accent-text">Práctica rápida</p>
                <p className="text-xs text-muted">Una selección corta de ítems</p>
              </div>
            </Link>
            <Link
              to={`/subjects/${subjectId}/practice/mixed`}
              className="card group flex items-center gap-4 p-5 transition-all hover:-translate-y-0.5 hover:border-accent-border"
            >
              <span className="flex h-11 w-11 items-center justify-center rounded-xl bg-warning-soft text-warning">
                <ShuffleIcon className="h-5 w-5" />
              </span>
              <div>
                <p className="font-semibold text-primary group-hover:text-accent-text">Práctica mixta</p>
                <p className="text-xs text-muted">Mezcla ítems de varios exámenes</p>
              </div>
            </Link>
          </div>

          <div className="space-y-2">
            {exams.map((exam) => (
              <div key={exam.id} className="card flex flex-wrap items-center justify-between gap-3 p-4">
                <div className="min-w-0">
                  <p className="truncate font-medium text-primary">{exam.title}</p>
                  <p className="text-xs text-faint">
                    {examTypeLabels[exam.examType]}
                    {exam.model > 0 ? ` · Modelo ${exam.model}` : ''} · {exam.itemCount} ítems ·{' '}
                    {formatDate(exam.createdAt)}
                  </p>
                </div>
                <Link to={`/exams/${exam.id}`} className="btn btn-secondary btn-sm shrink-0">
                  Rendir
                </Link>
              </div>
            ))}
          </div>
        </>
      )}
    </div>
  )
}
