// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import * as votesApi from '../../api/subjectVotes'
import type { SubjectVotes, VoteSummary } from '../../types/api'
import { ToastContext } from '../ui/toastContext'
import { SubjectVotesCard } from './SubjectVotesCard'

vi.mock('../../api/subjectVotes', () => ({
  getSubjectVotes: vi.fn(),
  upsertSubjectVote: vi.fn(),
  deleteSubjectVote: vi.fn(),
}))

afterEach(() => {
  cleanup()
  vi.clearAllMocks()
})

function buildSummary(overrides: Partial<VoteSummary> = {}): VoteSummary {
  return {
    totalVotes: 0,
    averageDifficulty: null,
    recommendedModality: null,
    difficultyDistribution: [1, 2, 3, 4, 5, 6].map((level) => ({ level, count: 0 })),
    modalityDistribution: [
      { modality: 'Cuatrimestre', count: 0 },
      { modality: 'Verano', count: 0 },
      { modality: 'Libre', count: 0 },
    ],
    myVote: null,
    ...overrides,
  }
}

function renderCard(subjectId: string, isAuthenticated: boolean) {
  const showToast = vi.fn()
  return {
    showToast,
    ...render(
      <MemoryRouter>
        <ToastContext.Provider value={{ showToast }}>
          <SubjectVotesCard subjectId={subjectId} isAuthenticated={isAuthenticated} />
        </ToastContext.Provider>
      </MemoryRouter>,
    ),
  }
}

describe('SubjectVotesCard', () => {
  it('renders consensus and lets authenticated users save a vote on a regular subject', async () => {
    const initial: SubjectVotes = {
      subjectId: 'sub-1',
      subjectCode: '03627',
      isElectiveSlot: false,
      summary: buildSummary({
        totalVotes: 2,
        averageDifficulty: 4.5,
        recommendedModality: 'Cuatrimestre',
        modalityDistribution: [
          { modality: 'Cuatrimestre', count: 2 },
          { modality: 'Verano', count: 0 },
          { modality: 'Libre', count: 0 },
        ],
      }),
      electives: [],
    }
    const updated: SubjectVotes = {
      ...initial,
      summary: buildSummary({
        totalVotes: 3,
        averageDifficulty: 5,
        recommendedModality: 'Cuatrimestre',
        myVote: {
          difficulty: 6,
          recommendedModality: 'Verano',
          updatedAt: '2026-12-25T14:00:00Z',
        },
      }),
    }

    vi.mocked(votesApi.getSubjectVotes).mockResolvedValue(initial)
    vi.mocked(votesApi.upsertSubjectVote).mockResolvedValue(updated)

    renderCard('sub-1', true)

    await waitFor(() => {
      expect(screen.getByText('2 votos anónimos')).toBeTruthy()
    })

    fireEvent.click(screen.getByRole('button', { name: /6.*difícil/i }))
    fireEvent.click(screen.getByRole('button', { name: 'Verano' }))
    fireEvent.click(screen.getByRole('button', { name: 'Guardar voto' }))

    await waitFor(() => {
      expect(votesApi.upsertSubjectVote).toHaveBeenCalledWith('sub-1', {
        difficulty: 6,
        recommendedModality: 'Verano',
        electiveKey: null,
      })
    })
    await waitFor(() => {
      expect(screen.getByRole('button', { name: 'Actualizar voto' })).toBeTruthy()
    })
  })

  it('shows login prompt instead of voting form for anonymous visitors', async () => {
    vi.mocked(votesApi.getSubjectVotes).mockResolvedValue({
      subjectId: 'sub-1',
      subjectCode: '03627',
      isElectiveSlot: false,
      summary: buildSummary(),
      electives: [],
    })

    renderCard('sub-1', false)

    await waitFor(() => {
      expect(screen.getByRole('link', { name: 'Ingresar para votar' })).toBeTruthy()
    })
    expect(screen.queryByRole('button', { name: 'Guardar voto' })).toBeNull()
  })

  it('differentiates both 03679 electives and submits the selected electiveKey', async () => {
    const electivesVotes: SubjectVotes = {
      subjectId: 'sub-3672',
      subjectCode: '03672',
      isElectiveSlot: true,
      summary: null,
      electives: [
        {
          key: 'informatica-biomedica',
          code: '03679',
          name: 'Informática Biomédica y Tecnologías de la Salud',
          weeklyHours: 4,
          votes: buildSummary({ totalVotes: 1, averageDifficulty: 3, recommendedModality: 'Cuatrimestre' }),
        },
        {
          key: 'vision-artificial',
          code: '03679',
          name: 'Visión Artificial',
          weeklyHours: 4,
          votes: buildSummary({ totalVotes: 2, averageDifficulty: 5.5, recommendedModality: 'Libre' }),
        },
      ],
    }

    vi.mocked(votesApi.getSubjectVotes).mockResolvedValue(electivesVotes)
    vi.mocked(votesApi.upsertSubjectVote).mockResolvedValue(electivesVotes)

    renderCard('sub-3672', true)

    await waitFor(() => {
      expect(screen.getByRole('tab', { name: /visión artificial/i })).toBeTruthy()
    })

    fireEvent.click(screen.getByRole('tab', { name: /visión artificial/i }))
    fireEvent.click(screen.getByRole('button', { name: /5.*muy exigente/i }))
    fireEvent.click(screen.getByRole('button', { name: 'Libre' }))
    fireEvent.click(screen.getByRole('button', { name: 'Guardar voto' }))

    await waitFor(() => {
      expect(votesApi.upsertSubjectVote).toHaveBeenCalledWith('sub-3672', {
        difficulty: 5,
        recommendedModality: 'Libre',
        electiveKey: 'vision-artificial',
      })
    })
  })
})
