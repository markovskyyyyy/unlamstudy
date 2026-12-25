import { describe, expect, it } from 'vitest'
import {
  formatAverageDifficulty,
  getDifficultyLabel,
  getModalityLabel,
  getModalityPercentage,
} from './subjectVotes'

describe('subjectVotes helpers', () => {
  it('maps difficulty levels with clamping', () => {
    expect(getDifficultyLabel(1)).toBe('Fácil')
    expect(getDifficultyLabel(3)).toBe('Moderada')
    expect(getDifficultyLabel(6)).toBe('Difícil')
    expect(getDifficultyLabel(0)).toBe('Fácil')
    expect(getDifficultyLabel(9)).toBe('Difícil')
  })

  it('formats average difficulty cleanly', () => {
    expect(formatAverageDifficulty(null)).toBe('—')
    expect(formatAverageDifficulty(4.2)).toMatch(/4[.,]2/)
  })

  it('returns modality labels and percentages', () => {
    expect(getModalityLabel('Cuatrimestre')).toBe('Cuatrimestre')
    expect(getModalityLabel('Verano')).toBe('Verano')
    expect(getModalityLabel('Libre')).toBe('Libre')
    expect(getModalityPercentage(0, 0)).toBe(0)
    expect(getModalityPercentage(1, 4)).toBe(25)
    expect(getModalityPercentage(2, 3)).toBe(67)
  })
})
