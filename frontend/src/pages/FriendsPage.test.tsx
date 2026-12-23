// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import * as friendsApi from '../api/friends'
import { ToastContext } from '../components/ui/toastContext'
import { FriendsPage } from './FriendsPage'

vi.mock('../api/friends', () => ({
  getFriends: vi.fn(),
  getFriendRequests: vi.fn(),
  searchStudents: vi.fn(),
  sendFriendRequest: vi.fn(),
  acceptFriendRequest: vi.fn(),
  rejectFriendRequest: vi.fn(),
  cancelFriendRequest: vi.fn(),
  removeFriend: vi.fn(),
}))

afterEach(() => {
  cleanup()
  vi.clearAllMocks()
})

beforeEach(() => {
  vi.mocked(friendsApi.getFriends).mockResolvedValue([
    {
      friendshipId: 'f-1',
      userId: 'u-friend',
      fullName: 'Carla Ruiz',
      emailHint: 'ca***z@alumno.unlam.edu.ar',
      role: 'Student',
      reputationPoints: 40,
      friendsSince: '2026-12-10T10:00:00Z',
      currentSubjectsCount: 1,
      approvedSubjectsCount: 6,
      commonCurrentSubjectsCount: 1,
      currentSubjects: [
        {
          subjectId: 'sub-1',
          name: 'Álgebra y Geometría Analítica I',
          code: '03627',
          year: 1,
          isSharedWithMe: true,
        },
      ],
    },
  ])
  vi.mocked(friendsApi.getFriendRequests).mockResolvedValue({
    incoming: [
      {
        friendshipId: 'req-in-1',
        userId: 'u-in',
        fullName: 'Bruno Díaz',
        emailHint: 'br***z@alumno.unlam.edu.ar',
        role: 'Student',
        reputationPoints: 10,
        direction: 'Incoming',
        status: 'Pending',
        createdAt: new Date().toISOString(),
      },
    ],
    outgoing: [],
  })
})

function renderFriendsPage(initialEntry = '/amigos') {
  const showToast = vi.fn()
  return {
    showToast,
    ...render(
      <MemoryRouter initialEntries={[initialEntry]}>
        <ToastContext.Provider value={{ showToast }}>
          <Routes>
            <Route path="/amigos" element={<FriendsPage />} />
          </Routes>
        </ToastContext.Provider>
      </MemoryRouter>,
    ),
  }
}

describe('FriendsPage', () => {
  it('renders accepted friends with shared subjects highlight', async () => {
    renderFriendsPage('/amigos')

    await waitFor(() => {
      expect(screen.getByText('Carla Ruiz')).toBeTruthy()
    })

    expect(screen.getByText('Cursan 1 materia juntos')).toBeTruthy()
    expect(screen.getByRole('link', { name: /ver progreso compartido/i })).toBeTruthy()
  })

  it('lets the user search classmates and send a friend request', async () => {
    vi.mocked(friendsApi.searchStudents).mockResolvedValue([
      {
        userId: 'u-new',
        fullName: 'Sofía Méndez',
        emailHint: 'so***z@alumno.unlam.edu.ar',
        role: 'Student',
        reputationPoints: 25,
        relationshipStatus: 'None',
        friendshipId: null,
      },
    ])
    vi.mocked(friendsApi.sendFriendRequest).mockResolvedValue({
      friendshipId: 'req-new-1',
      userId: 'u-new',
      fullName: 'Sofía Méndez',
      emailHint: 'so***z@alumno.unlam.edu.ar',
      role: 'Student',
      reputationPoints: 25,
      direction: 'Outgoing',
      status: 'Pending',
      createdAt: new Date().toISOString(),
    })

    renderFriendsPage('/amigos?tab=search')

    const input = await screen.findByLabelText(/buscá por nombre/i)
    fireEvent.change(input, { target: { value: 'Sofía' } })

    await waitFor(
      () => {
        expect(screen.getByText('Sofía Méndez')).toBeTruthy()
      },
      { timeout: 2000 },
    )

    fireEvent.click(screen.getByRole('button', { name: /agregar amigo/i }))

    await waitFor(() => {
      expect(friendsApi.sendFriendRequest).toHaveBeenCalledWith('u-new')
    })
    await waitFor(() => {
      expect(screen.getByText('Solicitud enviada')).toBeTruthy()
    })
  })

  it('accepts an incoming pending friend request from the requests tab', async () => {
    vi.mocked(friendsApi.acceptFriendRequest).mockResolvedValue({
      friendshipId: 'req-in-1',
      userId: 'u-in',
      fullName: 'Bruno Díaz',
      emailHint: 'br***z@alumno.unlam.edu.ar',
      role: 'Student',
      reputationPoints: 10,
      direction: 'Incoming',
      status: 'Accepted',
      createdAt: new Date().toISOString(),
    })

    const { showToast } = renderFriendsPage('/amigos?tab=requests')

    await waitFor(() => {
      expect(screen.getByText('Bruno Díaz')).toBeTruthy()
    })

    fireEvent.click(screen.getByRole('button', { name: 'Aceptar' }))

    await waitFor(() => {
      expect(friendsApi.acceptFriendRequest).toHaveBeenCalledWith('req-in-1')
    })
    expect(showToast).toHaveBeenCalledWith('success', expect.stringContaining('Bruno Díaz'))
  })
})
