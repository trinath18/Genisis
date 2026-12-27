/** The member API's answers (src/Genisis.MemberApi). Dates come as ISO text; money as numbers. */
export interface PortalConfig {
  brandName: string
  currency: string
  supportEmail: string | null
  supportPhone: string | null
  maxDocumentMegabytes: number
}

export type CoverState = 'Active' | 'NotStarted' | 'Suspended' | 'Ended'

export interface Policy {
  memberNo: string
  policyNo: string | null
  name: string | null
  state: CoverState
  startDate: string | null
  endDate: string | null
  planName: string | null
  planCode: string | null
  roomType: string | null
  groupCompany: string | null
  payor: string | null
  panelOnly: boolean
}

export interface Person {
  coverId: string
  name: string | null
  relationship: string | null
  dateOfBirth: string | null
  coveredSince: string | null
  coverEnds: string | null
  endedOn: string | null
  state: CoverState
  annualLimit: number | null
  limitLeft: number | null
  sharesLimit: boolean
}

export interface Overview {
  policy: Policy
  people: Person[]
  today: string
}

export interface Benefit {
  name: string | null
  days: number | null
  amount: string | null
  perDisability: string | null
}

export interface Hospital {
  code: string
  name: string | null
  town: string | null
  state: string | null
  phone: string | null
  address: string | null
}

export type ClaimStatus = 'InReview' | 'InfoNeeded' | 'Approved' | 'PartlyApproved' | 'Paid' | 'NotCovered' | 'Rejected' | 'Cancelled'
export type ClaimType = 'Inpatient' | 'Outpatient' | 'FollowUp' | 'PreHospitalisation'

export interface Claim {
  claimNo: string
  coverId: string
  patient: string | null
  type: ClaimType
  reimbursement: boolean
  hospital: string | null
  serviceDate: string | null
  discharged: string | null
  registered: string | null
  billed: number | null
  approved: number | null
  coPay: number | null
  decidedOn: string | null
  paidOn: string | null
  status: ClaimStatus
  note: string | null
  rejectedOn: string | null
  letterNo: string | null
}

export interface ClaimDetail {
  claim: Claim
  items: { item: string | null; billed: number; approved: number }[]
}

export type LetterStatus = 'Submitted' | 'UnderReview' | 'InfoNeeded' | 'Approved' | 'Rejected' | 'Closed'
export type AdmissionType = 'Planned' | 'DaySurgery' | 'Maternity'

export interface LetterRow {
  ref: string
  coverId: string
  patient: string | null
  hospital: string | null
  admissionDate: string | null
  sentOn: string | null
  letterNo: string | null
  issuedOn: string | null
  amount: number | null
  status: LetterStatus
  note: string | null
}

export interface Letter extends Omit<LetterRow, 'note'> {
  relationship: string | null
  dateOfBirth: string | null
  caseNo: string | null
  purpose: string | null
  admissionType: AdmissionType | null
  nights: number | null
  reason: string | null
  doctor: string | null
  estimate: number | null
  phone: string | null
}

export interface LetterDetail {
  letter: Letter
  events: { status: LetterStatus; note: string | null; at: string; byMember: boolean }[]
  documents: { fileName: string; bytes: number; uploadedAt: string }[]
  validUntil: string | null
}

export interface LetterRequest {
  coverId: string
  hospitalCode: string
  admissionType: AdmissionType
  admissionDate: string
  nights: number
  reason: string
  doctor: string
  estimate: number
  phone: string
}
