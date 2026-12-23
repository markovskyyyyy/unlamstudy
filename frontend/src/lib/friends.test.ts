import { describe, expect, it } from 'vitest'
import type { FriendSummary } from '../types/api'
import {
  careerCompletionPercentage,
  filterFriends,
  formatAverageGrade,
  formatRelativeTime,
  formatRoleLabel,
  getInitials,
} from './friends'

describe('friends helpers', () => {
  it('generates initials from full names', () => {
    expect(getInitials('Ana María Gómez')).toBe('AM')
    expect(getInitials('Juan')).toBe('J')
    expect(getInitials('   ')).toBe('')
  })

  it('formats role labels in Spanish', () => {
    expect(formatRoleLabel('Student')).toBe('Estudiante')
    expect(formatRoleLabel('Moderator')).toBe('Moderador')
    expect(formatRoleLabel('Admin')).toBe('Administrador')
  })

  it('formats average grades and handles null', () => {
    expect(formatAverageGrade(null)).toBe('—')
    expect(formatAverageGrade(8.5)).toMatch(/8[.,]50/)
  })

  it('calculates bounded career completion percentages', () => {
    expect(careerCompletionPercentage(0, 49)).toBe(0)
    expect(careerCompletionPercentage(10, 40)).toBe(25)
    expect(careerCompletionPercentage(55, 49)).toBe(100)
    expect(careerCompletionPercentage(5, 0)).toBe(0)
  })

  it('formats relative timestamps cleanly', () => {
    const now = new Date('2026-12-23T12:00:00Z')
    expect(formatRelativeTime('2026-12-23T11:59:40Z', now)).toBe('Hace unos segundos')
    expect(formatRelativeTime('2026-12-23T11:45:00Z', now)).toBe('Hace 15 min')
    expect(formatRelativeTime('2026-12-23T09:00:00Z', now)).toBe('Hace 3 h')
    expect(formatRelativeTime('2026-12-22T12:00:00Z', now)).toBe('Ayer')
    expect(formatRelativeTime('2026-12-19T12:00:00Z', now)).toBe('Hace 4 días')
  })

  it('filters accepted friends by name, subject name, or subject code ignoring accents', () => {
    const friends: FriendSummary[] = [
      {
        friendshipId: 'f-1',
        userId: 'u-1',
        fullName: 'Ana Gómez',
        emailHint: 'an***z@alumno.unlam.edu.ar',
        role: 'Student',
        reputationPoints: 30,
        friendsSince: '2026-12-20T10:00:00Z',
        currentSubjectsCount: 1,
        approvedSubjectsCount: 4,
        commonCurrentSubjectsCount: 1,
        currentSubjects: [
          {
            subjectId: 's-1',
            name: 'Álgebra y Geometría Analítica I',
            code: '03627',
            year: 1,
            isSharedWithMe: true,
          },
        ],
      },
      {
        friendshipId: 'f-2',
        userId: 'u-2',
        fullName: 'Lucas Fernández',
        emailHint: 'lu***z@alumno.unlam.edu.ar',
        role: 'Student',
        reputationPoints: 10,
        friendsSince: '2026-12-21T10:00:00Z',
        currentSubjectsCount: 1,
        approvedSubjectsCount: 2,
        commonCurrentSubjectsCount: 0,
        currentSubjects: [
          {
            subjectId: 's-2',
            name: 'Física I',
            code: '03628',
            year: 1,
            isSharedWithMe: false,
          },
        ],
      },
    ]

    expect(filterFriends(friends, '')).toHaveLength(2)
    expect(filterFriends(friends, 'gomez').map((item) => item.userId)).toEqual(['u-1'])
    expect(filterFriends(friends, 'algebra').map((item) => item.userId)).toEqual(['u-1'])
    expect(filterFriends(friends, '03628').map((item) => item.userId)).toEqual(['u-2'])
    expect(filterFriends(friends, 'inexistente')).toEqual([])
  })
})
