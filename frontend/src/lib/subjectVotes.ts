import type { RecommendedModality } from '../types/api'

export interface DifficultyLevelOption {
  value: number
  label: string
}

export const DIFFICULTY_LEVELS: DifficultyLevelOption[] = [
  { value: 1, label: 'Fácil' },
  { value: 2, label: 'Accesible' },
  { value: 3, label: 'Moderada' },
  { value: 4, label: 'Exigente' },
  { value: 5, label: 'Muy exigente' },
  { value: 6, label: 'Difícil' },
]

export const MODALITY_OPTIONS: { value: RecommendedModality; label: string }[] = [
  { value: 'Cuatrimestre', label: 'Cuatrimestre' },
  { value: 'Verano', label: 'Verano' },
  { value: 'Libre', label: 'Libre' },
]

export function getDifficultyLabel(level: number): string {
  const rounded = Math.max(1, Math.min(6, Math.round(level)))
  return DIFFICULTY_LEVELS.find((item) => item.value === rounded)?.label ?? 'Moderada'
}

export function formatAverageDifficulty(average: number | null): string {
  if (average === null) return '—'
  return average.toLocaleString('es-AR', {
    minimumFractionDigits: 1,
    maximumFractionDigits: 1,
  })
}

export function getModalityLabel(modality: RecommendedModality): string {
  return MODALITY_OPTIONS.find((item) => item.value === modality)?.label ?? modality
}

export function getModalityPercentage(count: number, totalVotes: number): number {
  if (totalVotes <= 0 || count <= 0) return 0
  return Math.round((count / totalVotes) * 100)
}
