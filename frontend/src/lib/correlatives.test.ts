import { describe, expect, it } from 'vitest'
import { getSubjectEligibility } from './correlatives'

describe('getSubjectEligibility', () => {
  it('returns approved when subject is already approved', () => {
    const result = getSubjectEligibility({
      isApproved: true,
      prerequisites: [
        { id: '1', name: 'A', code: '03621', year: 1, isApproved: false, isMine: false },
      ],
    })

    expect(result).toEqual({
      status: 'approved',
      approvedPrerequisitesCount: 0,
      totalPrerequisitesCount: 1,
      missingPrerequisitesCount: 1,
    })
  })

  it('returns eligible when there are no prerequisites', () => {
    const result = getSubjectEligibility({
      isApproved: false,
      prerequisites: [],
    })

    expect(result).toEqual({
      status: 'eligible',
      approvedPrerequisitesCount: 0,
      totalPrerequisitesCount: 0,
      missingPrerequisitesCount: 0,
    })
  })

  it('returns eligible when every prerequisite is approved', () => {
    const result = getSubjectEligibility({
      isApproved: false,
      prerequisites: [
        { id: '1', name: 'A', code: '03621', year: 1, isApproved: true, isMine: false },
        { id: '2', name: 'B', code: '03629', year: 1, isApproved: true, isMine: false },
      ],
    })

    expect(result).toEqual({
      status: 'eligible',
      approvedPrerequisitesCount: 2,
      totalPrerequisitesCount: 2,
      missingPrerequisitesCount: 0,
    })
  })

  it('returns blocked when at least one prerequisite is missing', () => {
    const result = getSubjectEligibility({
      isApproved: false,
      prerequisites: [
        { id: '1', name: 'A', code: '03621', year: 1, isApproved: true, isMine: false },
        { id: '2', name: 'B', code: '03629', year: 1, isApproved: false, isMine: true },
        { id: '3', name: 'C', code: '03630', year: 1, isApproved: false, isMine: false },
      ],
    })

    expect(result).toEqual({
      status: 'blocked',
      approvedPrerequisitesCount: 1,
      totalPrerequisitesCount: 3,
      missingPrerequisitesCount: 2,
    })
  })
})
