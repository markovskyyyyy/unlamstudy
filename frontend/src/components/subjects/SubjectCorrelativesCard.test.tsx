// @vitest-environment jsdom
import { cleanup, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it } from 'vitest'
import type { SubjectOverview } from '../../types/api'
import { SubjectCorrelativesCard } from './SubjectCorrelativesCard'

afterEach(cleanup)

function buildSubject(overrides: Partial<SubjectOverview> = {}): SubjectOverview {
  return {
    id: 'sub-main',
    name: 'Tópicos de Programación',
    code: '03635',
    year: 2,
    isMine: false,
    isApproved: false,
    grade: null,
    resourceCount: 0,
    examCount: 0,
    guideCount: 0,
    myCompletedGuides: 0,
    myExamAttempts: 0,
    units: [],
    prerequisites: [],
    unlocks: [],
    electiveOptions: [],
    ...overrides,
  }
}

function renderCard(subject: SubjectOverview, isAuthenticated: boolean) {
  return render(
    <MemoryRouter>
      <SubjectCorrelativesCard subject={subject} isAuthenticated={isAuthenticated} />
    </MemoryRouter>,
  )
}

describe('SubjectCorrelativesCard', () => {
  it('renders prerequisite and unlocked subject links with missing count when authenticated', () => {
    renderCard(
      buildSubject({
        prerequisites: [
          {
            id: 'sub-3621',
            name: 'Matemática Discreta',
            code: '03621',
            year: 1,
            isApproved: true,
            isMine: false,
          },
          {
            id: 'sub-3629',
            name: 'Programación Estructurada Básica',
            code: '03629',
            year: 1,
            isApproved: false,
            isMine: true,
          },
        ],
        unlocks: [
          {
            id: 'sub-3640',
            name: 'Algoritmos y Estructuras de Datos',
            code: '03640',
            year: 2,
            isApproved: false,
            isMine: false,
          },
        ],
      }),
      true,
    )

    expect(screen.getByText('Faltan 1 de 2 correlativas')).toBeTruthy()
    expect(screen.getByText('Aprobada')).toBeTruthy()
    expect(screen.getByText('Cursando')).toBeTruthy()

    const prereqLink = screen.getByRole('link', { name: /matemática discreta/i })
    expect(prereqLink.getAttribute('href')).toBe('/subjects/sub-3621')

    const unlockLink = screen.getByRole('link', { name: /algoritmos y estructuras de datos/i })
    expect(unlockLink.getAttribute('href')).toBe('/subjects/sub-3640')
  })

  it('shows summary counts without user status badges when anonymous', () => {
    renderCard(
      buildSubject({
        prerequisites: [
          {
            id: 'sub-3621',
            name: 'Matemática Discreta',
            code: '03621',
            year: 1,
            isApproved: false,
            isMine: false,
          },
        ],
        unlocks: [
          {
            id: 'sub-3640',
            name: 'Algoritmos y Estructuras de Datos',
            code: '03640',
            year: 2,
            isApproved: false,
            isMine: false,
          },
          {
            id: 'sub-3641',
            name: 'Bases de Datos Aplicadas',
            code: '03641',
            year: 2,
            isApproved: false,
            isMine: false,
          },
        ],
      }),
      false,
    )

    expect(screen.getByText('1 previa · 2 posteriores')).toBeTruthy()
    expect(screen.queryByText('Pendiente')).toBeNull()
    expect(screen.queryByText('Habilitada para cursar')).toBeNull()
  })

  it('shows empty states for entry subjects and terminal subjects', () => {
    renderCard(buildSubject({ prerequisites: [], unlocks: [] }), true)

    expect(screen.getByText('Sin correlativas previas · Habilitada')).toBeTruthy()
    expect(
      screen.getByText(/No requiere materias correlativas previas/i),
    ).toBeTruthy()
    expect(
      screen.getByText(/Es una materia terminal del plan/i),
    ).toBeTruthy()
  })

  it('renders elective options when provided', () => {
    renderCard(
      buildSubject({
        code: '03672',
        name: 'Electiva I',
        year: 5,
        electiveOptions: [
          { key: 'lenguaje-orientado-a-negocios', code: '03677', name: 'Lenguaje Orientado a Negocios', weeklyHours: 4 },
          { key: 'tecnologias-en-seguridad', code: '03678', name: 'Tecnologías en Seguridad', weeklyHours: 4 },
          { key: 'redes-moviles-e-iot', code: '03599', name: 'Redes Móviles e IoT', weeklyHours: 4 },
          { key: 'informatica-biomedica', code: '03679', name: 'Informática Biomédica y Tecnologías de la Salud', weeklyHours: 4 },
          { key: 'vision-artificial', code: '03679', name: 'Visión Artificial', weeklyHours: 4 },
        ],
      }),
      true,
    )

    expect(screen.getByText('Opciones de electivas posibles')).toBeTruthy()
    expect(screen.getByText('5 opciones')).toBeTruthy()
    expect(screen.getByText('Lenguaje Orientado a Negocios')).toBeTruthy()
    expect(screen.getByText('Tecnologías en Seguridad')).toBeTruthy()
    expect(screen.getByText('Redes Móviles e IoT')).toBeTruthy()
    expect(screen.getByText('Informática Biomédica y Tecnologías de la Salud')).toBeTruthy()
    expect(screen.getByText('Visión Artificial')).toBeTruthy()
  })
})
