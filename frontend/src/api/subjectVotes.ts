import type { SubjectVotes, UpsertSubjectVoteRequest } from '../types/api'
import { apiRequest } from './client'

/** Obtiene los agregados anónimos de votación de una materia (o por electiva). */
export function getSubjectVotes(subjectId: string): Promise<SubjectVotes> {
  return apiRequest<SubjectVotes>(`/api/subjects/${subjectId}/votes`, { auth: 'optional' })
}

/** Crea o actualiza el voto anónimo del usuario autenticado. */
export function upsertSubjectVote(
  subjectId: string,
  request: UpsertSubjectVoteRequest,
): Promise<SubjectVotes> {
  return apiRequest<SubjectVotes>(`/api/subjects/${subjectId}/votes`, {
    method: 'PUT',
    body: request,
    auth: true,
  })
}

/** Elimina el voto propio del usuario autenticado para la materia o electiva indicada. */
export function deleteSubjectVote(
  subjectId: string,
  electiveKey?: string | null,
): Promise<SubjectVotes> {
  const query = electiveKey ? `?electiveKey=${encodeURIComponent(electiveKey)}` : ''
  return apiRequest<SubjectVotes>(`/api/subjects/${subjectId}/votes${query}`, {
    method: 'DELETE',
    auth: true,
  })
}
