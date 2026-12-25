import { Link } from 'react-router-dom'
import { getSubjectEligibility } from '../../lib/correlatives'
import type { RelatedSubject, SubjectOverview } from '../../types/api'
import { ArrowRightIcon, GitBranchIcon } from '../ui/Icons'

interface SubjectCorrelativesCardProps {
  subject: SubjectOverview
  isAuthenticated: boolean
}

export function SubjectCorrelativesCard({
  subject,
  isAuthenticated,
}: SubjectCorrelativesCardProps) {
  const eligibility = getSubjectEligibility(subject)

  return (
    <section className="card p-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="section-title flex items-center gap-2">
            <GitBranchIcon className="h-4 w-4 text-accent-text" />
            Correlatividades
          </h2>
          <p className="mt-1 max-w-2xl text-sm text-muted">
            Correlativas previas requeridas para cursar/aprobar y materias posteriores que desbloquea.
          </p>
        </div>

        {isAuthenticated ? (
          eligibility.status === 'approved' ? (
            <span className="badge bg-info-soft text-info">Materia aprobada</span>
          ) : eligibility.status === 'eligible' ? (
            <span className="badge bg-success-soft text-success">
              {subject.prerequisites.length === 0
                ? 'Sin correlativas previas · Habilitada'
                : 'Habilitada para cursar'}
            </span>
          ) : (
            <span className="badge bg-warning-soft text-warning">
              Faltan {eligibility.missingPrerequisitesCount} de {eligibility.totalPrerequisitesCount}{' '}
              {eligibility.totalPrerequisitesCount === 1 ? 'correlativa' : 'correlativas'}
            </span>
          )
        ) : (
          <span className="badge bg-inset text-secondary">
            {subject.prerequisites.length}{' '}
            {subject.prerequisites.length === 1 ? 'previa' : 'previas'} · {subject.unlocks.length}{' '}
            {subject.unlocks.length === 1 ? 'posterior' : 'posteriores'}
          </span>
        )}
      </div>

      <div className="mt-5 grid gap-5 lg:grid-cols-2">
        <div className="space-y-2.5">
          <div className="flex items-center justify-between gap-2">
            <h3 className="text-xs font-semibold uppercase tracking-wide text-muted">
              Requiere para cursar / aprobar
            </h3>
            <span className="badge bg-inset text-secondary">{subject.prerequisites.length}</span>
          </div>

          {subject.prerequisites.length === 0 ? (
            <div className="rounded-xl border border-dashed border-line-strong bg-subtle/50 p-4 text-sm text-muted">
              No requiere materias correlativas previas. Podés cursarla directamente.
            </div>
          ) : (
            <ul className="space-y-2">
              {subject.prerequisites.map((item) => (
                <li key={item.id}>
                  <RelatedSubjectLink
                    item={item}
                    isAuthenticated={isAuthenticated}
                    showPendingBadge
                  />
                </li>
              ))}
            </ul>
          )}
        </div>

        <div className="space-y-2.5">
          <div className="flex items-center justify-between gap-2">
            <h3 className="text-xs font-semibold uppercase tracking-wide text-muted">
              Desbloquea hacia adelante
            </h3>
            <span className="badge bg-inset text-secondary">{subject.unlocks.length}</span>
          </div>

          {subject.unlocks.length === 0 ? (
            <div className="rounded-xl border border-dashed border-line-strong bg-subtle/50 p-4 text-sm text-muted">
              Es una materia terminal del plan: no desbloquea otras materias directamente.
            </div>
          ) : (
            <ul className="space-y-2">
              {subject.unlocks.map((item) => (
                <li key={item.id}>
                  <RelatedSubjectLink
                    item={item}
                    isAuthenticated={isAuthenticated}
                    showPendingBadge={false}
                  />
                </li>
              ))}
            </ul>
          )}
        </div>
      </div>

      {subject.electiveOptions.length > 0 && (
        <div className="mt-6 border-t border-line-faint pt-5">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div>
              <h3 className="text-sm font-semibold text-primary">
                Opciones de electivas posibles
              </h3>
              <p className="mt-0.5 text-xs text-muted">
                Cualquiera de estas materias cubre este espacio curricular y comparte las mismas
                correlativas requeridas (03652, 03653 y 03661).
              </p>
            </div>
            <span className="badge bg-accent-soft text-accent-text">
              {subject.electiveOptions.length}{' '}
              {subject.electiveOptions.length === 1 ? 'opción' : 'opciones'}
            </span>
          </div>

          <ul className="mt-3 grid gap-2.5 sm:grid-cols-2 lg:grid-cols-3">
            {subject.electiveOptions.map((option) => (
              <li
                key={`${option.code}-${option.name}`}
                className="rounded-xl border border-line bg-subtle/60 p-3.5"
              >
                <div className="flex items-center justify-between gap-2">
                  <span className="badge bg-inset text-secondary">{option.code}</span>
                  <span className="text-[11px] font-medium text-faint">
                    {option.weeklyHours} hs semanales
                  </span>
                </div>
                <p className="mt-2 text-sm font-semibold text-primary">{option.name}</p>
              </li>
            ))}
          </ul>
        </div>
      )}
    </section>
  )
}

function RelatedSubjectLink({
  item,
  isAuthenticated,
  showPendingBadge,
}: {
  item: RelatedSubject
  isAuthenticated: boolean
  showPendingBadge: boolean
}) {
  return (
    <Link
      to={`/subjects/${item.id}`}
      className="group flex items-center justify-between gap-3 rounded-xl border border-line bg-subtle/60 px-3.5 py-2.5 transition-colors hover:border-accent-border hover:bg-accent-soft/40"
    >
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-center gap-1.5">
          <span className="badge bg-inset text-secondary">{item.code}</span>
          <span className="text-xs text-faint">Año {item.year}</span>
        </div>
        <p className="mt-1 truncate text-sm font-semibold text-primary group-hover:text-accent-text">
          {item.name}
        </p>
      </div>

      <div className="flex shrink-0 items-center gap-2">
        {isAuthenticated && item.isApproved && (
          <span className="badge bg-success-soft text-success">Aprobada</span>
        )}
        {isAuthenticated && !item.isApproved && item.isMine && (
          <span className="badge bg-warning-soft text-warning">Cursando</span>
        )}
        {isAuthenticated && !item.isApproved && !item.isMine && showPendingBadge && (
          <span className="badge bg-inset text-muted">Pendiente</span>
        )}
        <ArrowRightIcon className="h-4 w-4 text-faint transition-transform group-hover:translate-x-0.5 group-hover:text-accent-text" />
      </div>
    </Link>
  )
}
