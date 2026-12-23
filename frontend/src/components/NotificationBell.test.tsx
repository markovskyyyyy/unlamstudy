// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import * as friendsApi from '../api/friends'
import * as notificationsApi from '../api/notifications'
import { NotificationBell } from './NotificationBell'
import { ToastContext } from './ui/toastContext'

vi.mock('../api/friends', () => ({
  acceptFriendRequest: vi.fn(),
  rejectFriendRequest: vi.fn(),
}))

vi.mock('../api/notifications', () => ({
  getNotificationSummary: vi.fn(),
  getNotifications: vi.fn(),
  markNotificationRead: vi.fn(),
  markAllNotificationsRead: vi.fn(),
}))

afterEach(() => {
  cleanup()
  vi.clearAllMocks()
})

beforeEach(() => {
  vi.mocked(notificationsApi.getNotificationSummary).mockResolvedValue({
    unreadCount: 1,
    pendingFriendRequestsCount: 1,
  })
  vi.mocked(notificationsApi.getNotifications).mockResolvedValue([
    {
      id: 'notif-1',
      type: 'FriendRequestReceived',
      actorUserId: 'user-2',
      actorFullName: 'Ana Gómez',
      referenceId: 'friendship-1',
      title: 'Nueva solicitud de amistad',
      message: 'Ana Gómez te envió una solicitud de amistad.',
      isRead: false,
      readAt: null,
      createdAt: new Date().toISOString(),
      friendRequestStatus: 'Pending',
    },
  ])
})

function renderBell(onSummaryChange = vi.fn()) {
  const showToast = vi.fn()
  return {
    showToast,
    onSummaryChange,
    ...render(
      <MemoryRouter>
        <ToastContext.Provider value={{ showToast }}>
          <NotificationBell onSummaryChange={onSummaryChange} />
        </ToastContext.Provider>
      </MemoryRouter>,
    ),
  }
}

describe('NotificationBell', () => {
  it('shows unread count badge and allows accepting a friend request inline', async () => {
    vi.mocked(friendsApi.acceptFriendRequest).mockResolvedValue({
      friendshipId: 'friendship-1',
      userId: 'user-2',
      fullName: 'Ana Gómez',
      emailHint: 'an***z@alumno.unlam.edu.ar',
      role: 'Student',
      reputationPoints: 15,
      direction: 'Incoming',
      status: 'Accepted',
      createdAt: new Date().toISOString(),
    })

    const { showToast, onSummaryChange } = renderBell()

    await waitFor(() => {
      expect(screen.getByRole('button', { name: /notificaciones \(1 sin leer\)/i })).toBeTruthy()
    })
    expect(onSummaryChange).toHaveBeenCalledWith({
      unreadCount: 1,
      pendingFriendRequestsCount: 1,
    })

    fireEvent.click(screen.getByRole('button', { name: /notificaciones/i }))

    await waitFor(() => {
      expect(screen.getByText('Ana Gómez te envió una solicitud de amistad.')).toBeTruthy()
    })

    vi.mocked(notificationsApi.getNotificationSummary).mockResolvedValue({
      unreadCount: 0,
      pendingFriendRequestsCount: 0,
    })

    fireEvent.click(screen.getByRole('button', { name: 'Aceptar' }))

    await waitFor(() => {
      expect(friendsApi.acceptFriendRequest).toHaveBeenCalledWith('friendship-1')
    })
    await waitFor(() => {
      expect(screen.getByText('Aceptada')).toBeTruthy()
    })
    expect(showToast).toHaveBeenCalledWith(
      'success',
      expect.stringContaining('Ana Gómez'),
    )
  })

  it('allows rejecting a pending invitation from the dropdown', async () => {
    vi.mocked(friendsApi.rejectFriendRequest).mockResolvedValue(undefined)

    renderBell()

    fireEvent.click(screen.getByRole('button', { name: /notificaciones/i }))

    await waitFor(() => {
      expect(screen.getByRole('button', { name: 'Rechazar' })).toBeTruthy()
    })

    fireEvent.click(screen.getByRole('button', { name: 'Rechazar' }))

    await waitFor(() => {
      expect(friendsApi.rejectFriendRequest).toHaveBeenCalledWith('friendship-1')
    })
    await waitFor(() => {
      expect(screen.getByText('Rechazada')).toBeTruthy()
    })
  })
})
