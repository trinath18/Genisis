import { describe, expect, it } from 'vitest'
import { addDays, age, day, firstName, money } from './format'
import { blankLetter, documentError, filterClaims, letterErrors, limitUsed, noFilter, splitBill } from './rules'
import type { Claim } from './types'

const today = '2026-12-27'
const good = { ...blankLetter('01'), hospitalCode: 'H1', admissionDate: '2027-01-08', reason: 'Knee arthroscopy', estimate: '4200.50' }

describe('letter request', () => {
  it('accepts a complete form and names every missing field', () => {
    expect(letterErrors(good, today)).toEqual({})
    expect(Object.keys(letterErrors(blankLetter(), today)).sort()).toEqual(['admissionDate', 'estimate', 'hospitalCode', 'reason'])
  })
  it('takes dates from today to 90 days ahead', () => {
    const wrong = (admissionDate: string) => 'admissionDate' in letterErrors({ ...good, admissionDate }, today)
    expect([addDays(today, -1), today, addDays(today, 90), addDays(today, 91)].map(wrong)).toEqual([true, false, false, true])
  })
  it('takes 0 to 60 whole nights and a positive estimate', () => {
    expect(['0', '60', '61', '-1', '1.5', ''].map((nights) => 'nights' in letterErrors({ ...good, nights }, today))).toEqual([false, false, true, true, true, true])
    expect(['1', '0', '', '1.2.3'].map((estimate) => 'estimate' in letterErrors({ ...good, estimate }, today))).toEqual([false, true, true, true])
  })
  it('refuses a document that is too large or of another type', () => {
    expect(documentError(new File(['x'], 'Quote.PDF'), 5)).toBeNull()
    expect(documentError(new File(['x'], 'quote.docx'), 5)).toContain('PDF')
    expect(documentError(new File([new Uint8Array(1024 * 1024 + 1)], 'a.pdf'), 1)).toContain('1 MB')
  })
})

describe('amounts', () => {
  it('splits a bill into three parts that add up', () => {
    expect(splitBill({ billed: 6850, approved: 6400, coPay: 300 })).toEqual({ billed: 6850, plan: 6400, coPay: 300, notCovered: 150 })
    expect(splitBill({ billed: 100, approved: 100, coPay: 20 })).toEqual({ billed: 100, plan: 100, coPay: 0, notCovered: 0 })
  })
  it('works out the limit used, within the limit', () => {
    expect(limitUsed({ annualLimit: 50000, limitLeft: 43600 })).toBe(6400)
    expect(limitUsed({ annualLimit: 50000, limitLeft: 60000 })).toBe(0)
    expect(limitUsed({ annualLimit: null, limitLeft: null })).toBeNull()
  })
  it('shows money in ringgit, with sen only when there are some', () => {
    expect([money(6400), money(76.8), money(null), money(4200, 2)].map((text) => text.replace(/\s/g, ' '))).toEqual(['RM 6,400', 'RM 76.80', '—', 'RM 4,200.00'])
  })
})

describe('claims filter', () => {
  const claims = [
    { claimNo: 'A1', coverId: '00', status: 'Paid', type: 'Inpatient', hospital: 'LAKEVIEW' },
    { claimNo: 'B2', coverId: '01', status: 'InReview', type: 'Outpatient', hospital: 'HARBOUR' },
  ] as Claim[]
  const found = (change: object) => filterClaims(claims, { ...noFilter, ...change }).map((claim) => claim.claimNo)
  it('narrows by person, status, type and text', () => {
    expect(found({})).toEqual(['A1', 'B2'])
    expect(found({ person: '01' })).toEqual(['B2'])
    expect(found({ status: 'Paid', type: 'Outpatient' })).toEqual([])
    expect([found({ text: ' harb ' }), found({ text: 'a1' })]).toEqual([['B2'], ['A1']])
  })
})

describe('dates and names', () => {
  it('keeps the calendar day whatever the time zone', () => expect([day('2026-04-01T00:00:00'), day(null)]).toEqual(['1 Apr 2026', '—']))
  it('counts full years', () => expect([age('1986-12-27', today), age('1986-12-28', today)]).toEqual([40, 39]))
  it('greets by first name', () => expect([firstName('ALEX MORGAN'), firstName(null)]).toEqual(['Alex', '']))
})
