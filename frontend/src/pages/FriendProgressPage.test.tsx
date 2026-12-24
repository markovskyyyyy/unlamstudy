// @vitest-environment jsdom
import { cleanup, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api/client'
import * as friendsApi from '../api/friends'
import { ToastContext } from '../components/ui/toastContext'
import { FriendProgressPage } from './FriendProgressPage'

vi.mock('../api/friends', () => ({
  getFriendProgress: vi.fn(),
  removeFriend: vi.fn(),
}))

afterEach(() => {
  cleanup()
  vi.clearAllMocks()
})

function renderProgressPage(friendUserId = 'u-friend') {
  return render(
    <MemoryRouter initialEntries={[`/amigos/${friendUserId}`]}>
      <ToastContext.Provider value={{ showToast: vi.fn() }}>
        <Routes>
          <Route path="/amigos/:friendUserId" element={<FriendProgressPage />} />
          <Route path="/amigos" element={<div>Lista de amigos</div>} />
        </Routes>
      </ToastContext.Provider>
    </MemoryRouter>,
  )
}

describe('FriendProgressPage', () => {
  it('shows privacy notice when the backend rejects with 403 Forbidden', async () => {
    vi.mocked(friendsApi.getFriendProgress).mockRejectedValue(
      new ApiError(403, 'Solo podés ver el progreso compartido de amigos aceptados.'),
    )

    renderProgressPage('u-stranger')

    await waitFor(() => {
      expect(screen.getByText('Progreso compartido privado')).toBeTruthy()
    })
    expect(screen.getByText(/amistad aceptada/i)).toBeTruthy()
  })

  it('renders current subjects, shared subjects badge and approved subjects for an accepted friend', async () => {
    vi.mocked(friendsApi.getFriendProgress).mockResolvedValue({
      friendshipId: 'f-1',
      userId: 'u-friend',
      fullName: 'Ana Gómez',
      emailHint: 'an***z@alumno.unlam.edu.ar',
      role: 'Student',
      reputationPoints: 50,
      friendsSince: '2026-12-01T10:00:00Z',
      totalCurriculumSubjects: 49,
      approvedSubjectsCount: 8,
      currentSubjectsCount: 2,
      averageSubjectGrade: 8.5,
      commonCurrentSubjectsCount: 1,
      examAttempts: 4,
      guidesCompleted: 3,
      averageExamGrade: 8,
      averageGuidePercentage: 85,
      currentSubjects: [
        {
          subjectId: 'sub-1',
          name: 'Álgebra y Geometría Analítica I',
          code: '03627',
          year: 1,
          isSharedWithMe: true,
        },
        {
          subjectId: 'sub-2',
          name: 'Física I',
          code: '03628',
          year: 1,
          isSharedWithMe: false,
        },
      ],
      approvedSubjects: [
        {
          subjectId: 'sub-3',
          name: 'Matemática Discreta',
          code: '03621',
          year: 1,
          grade: 9,
          approvedAt: '2026-07-20T10:00:00Z',
          isApprovedByMe: true,
        },
      ],
      subjectActivity: [
        {
          subjectId: 'sub-1',
          subjectName: 'Álgebra y Geometría Analítica I',
          subjectCode: '03627',
          guidesCompleted: 2,
          examsTaken: 3,
          averageGrade: 8,
        },
      ],
      comparison: {
        myCurrentSubjectsCount: 2,
        myApprovedSubjectsCount: 6,
        myExamAttempts: 2,
        myGuidesCompleted: 1,
        sharedApprovedSubjectsCount: 1,
        sharedCurrentSubjects: [
          {
            subjectId: 'sub-1',
            name: 'Álgebra y Geometría Analítica I',
            code: '03627',
            year: 1,
            isSharedWithMe: true,
          },
        ],
      },
    })

    renderProgressPage('u-friend')

    await waitFor(() => {
      expect(screen.getByText('Ana Gómez')).toBeTruthy()
    })

    expect(screen.getByText('Cursan juntos')).toBeTruthy()
    expect(screen.getByText('Matemática Discreta')).toBeTruthy()
    expect(screen.getByText('Nota 9')).toBeTruthy()
    expect(screen.getByText('También la aprobaste')).toBeTruthy()
  })
})
