import { addDays } from './format'
import type { AdmissionType, Claim, ClaimStatus, ClaimType, CoverState, LetterStatus, Person } from './types'

export type Tone = 'good' | 'warn' | 'bad' | 'info'
type Labels<T extends string> = Record<T, [label: string, tone: Tone]>

export const coverStates: Labels<CoverState> = { Active: ['Active', 'good'], NotStarted: ['Not started', 'info'], Suspended: ['Suspended', 'warn'], Ended: ['Ended', 'bad'] }

export const claimStatuses: Labels<ClaimStatus> = {
  InfoNeeded: ['Info needed', 'warn'],
  InReview: ['In review', 'info'],
  Approved: ['Approved', 'good'],
  PartlyApproved: ['Partly approved', 'warn'],
  Paid: ['Paid', 'good'],
  NotCovered: ['Not covered', 'bad'],
  Rejected: ['Rejected', 'bad'],
  Cancelled: ['Cancelled', 'info'],
}

export const letterStatuses: Labels<LetterStatus> = {
  Submitted: ['Submitted', 'info'],
  UnderReview: ['Under review', 'info'],
  InfoNeeded: ['Info needed', 'warn'],
  Approved: ['Approved', 'good'],
  Rejected: ['Rejected', 'bad'],
  Closed: ['Closed', 'info'],
}

export const claimTypes: Record<ClaimType, string> = { Inpatient: 'Inpatient', Outpatient: 'Outpatient', FollowUp: 'Follow-up', PreHospitalisation: 'Pre-hospitalisation' }
export const admissionTypes: Record<AdmissionType, string> = { Planned: 'Planned', DaySurgery: 'Day surgery', Maternity: 'Maternity' }

export const isOpenClaim = (claim: Pick<Claim, 'status'>) => claim.status === 'InReview' || claim.status === 'InfoNeeded'
export const isOpenLetter = (status: LetterStatus) => status === 'Submitted' || status === 'UnderReview' || status === 'InfoNeeded'

/** Limit used so far, or null when the plan has no annual limit. */
export const limitUsed = (person: Pick<Person, 'annualLimit' | 'limitLeft'>) =>
  person.annualLimit == null || person.limitLeft == null ? null : Math.min(person.annualLimit, Math.max(0, person.annualLimit - person.limitLeft))

/** How a bill was split. What is neither paid by the plan nor co-payment was not covered, or was above a limit. */
export const splitBill = (claim: Pick<Claim, 'billed' | 'approved' | 'coPay'>) => {
  const billed = claim.billed ?? 0
  const plan = Math.min(claim.approved ?? 0, billed)
  const coPay = Math.min(claim.coPay ?? 0, billed - plan)
  return { billed, plan, coPay, notCovered: Math.round((billed - plan - coPay) * 100) / 100 }
}

export interface ClaimFilter {
  person: string
  status: string
  type: string
  text: string
}

export const noFilter: ClaimFilter = { person: '', status: '', type: '', text: '' }

export const filterClaims = (claims: Claim[], filter: ClaimFilter) => {
  const text = filter.text.trim().toLowerCase()
  return claims.filter(
    (claim) =>
      (!filter.person || claim.coverId === filter.person) &&
      (!filter.status || claim.status === filter.status) &&
      (!filter.type || claim.type === filter.type) &&
      (!text || `${claim.claimNo} ${claim.hospital ?? ''}`.toLowerCase().includes(text)),
  )
}

/** The letter form, as typed. */
export interface LetterForm {
  coverId: string
  hospitalCode: string
  admissionType: AdmissionType
  admissionDate: string
  nights: string
  reason: string
  doctor: string
  estimate: string
  phone: string
}

export const blankLetter = (coverId = ''): LetterForm => ({ coverId, hospitalCode: '', admissionType: 'Planned', admissionDate: '', nights: '1', reason: '', doctor: '', estimate: '', phone: '' })

/** The mistakes in the form, by field. The server checks the same rules again (LetterRequest.Errors). */
export const letterErrors = (form: LetterForm, today: string): Partial<Record<keyof LetterForm, string>> => {
  const errors: Partial<Record<keyof LetterForm, string>> = {}
  if (!form.hospitalCode) errors.hospitalCode = 'Choose a hospital.'
  if (!form.admissionDate) errors.admissionDate = 'Choose the admission date.'
  else if (form.admissionDate < today) errors.admissionDate = 'The date can’t be in the past. For an emergency, the hospital contacts us directly.'
  else if (form.admissionDate > addDays(today, 90)) errors.admissionDate = 'Requests open 90 days before admission.'
  if (!/^\d{1,2}$/.test(form.nights) || Number(form.nights) > 60) errors.nights = 'Enter 0 to 60 nights (0 for day surgery).'
  if (form.reason.trim().length < 5) errors.reason = 'Add a short reason, at least a few words.'
  else if (form.reason.trim().length > 500) errors.reason = 'Keep the reason under 500 characters.'
  const estimate = Number(form.estimate)
  if (!(estimate > 0 && estimate <= 9_999_999)) errors.estimate = 'Enter the hospital’s estimate.'
  return errors
}

export const DOCUMENT_TYPES = '.pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png'

export const documentError = (file: File, megabytes: number) =>
  file.size > megabytes * 1024 * 1024 ? `The file is over ${megabytes} MB.` : /\.(pdf|jpe?g|png)$/i.test(file.name) ? null : 'Use a PDF, JPG or PNG file.'
