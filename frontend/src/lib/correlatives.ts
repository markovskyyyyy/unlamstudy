import type { SubjectOverview } from '../types/api'

export type SubjectEligibility = 'approved' | 'eligible' | 'blocked'

export interface SubjectEligibilitySummary {
  status: SubjectEligibility
  approvedPrerequisitesCount: number
  totalPrerequisitesCount: number
  missingPrerequisitesCount: number
}

/**
 * Calcula si el usuario ya aprobó la materia, está habilitado para cursarla
 * (cumple todas las correlativas previas) o aún tiene correlativas pendientes.
 */
export function getSubjectEligibility(
  subject: Pick<SubjectOverview, 'isApproved' | 'prerequisites'>,
): SubjectEligibilitySummary {
  const totalPrerequisitesCount = subject.prerequisites.length
  const approvedPrerequisitesCount = subject.prerequisites.filter((item) => item.isApproved).length
  const missingPrerequisitesCount = totalPrerequisitesCount - approvedPrerequisitesCount

  let status: SubjectEligibility
  if (subject.isApproved) {
    status = 'approved'
  } else if (missingPrerequisitesCount === 0) {
    status = 'eligible'
  } else {
    status = 'blocked'
  }

  return {
    status,
    approvedPrerequisitesCount,
    totalPrerequisitesCount,
    missingPrerequisitesCount,
  }
}
