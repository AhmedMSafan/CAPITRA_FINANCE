// Collections Phase 1 (agreed with Ahmed, 16 Dec 2026, Previews 8 and 9): worklist, customer collection page, contacts, promises to pay,
// assigning collectors and the dashboard (api/collection/collections).
import { http } from '@/shared/api/http'
import { tr } from '@/shared/layout/language'

export type ColOption = { code: string; name: string }
/** an outcome of one channel; promise: the customer promised to pay */
export type ColOutcome = { channel: string; code: string; name: string; promise: boolean }
export type ColCollector = { userName: string; name: string }

export type ColWorkRow = {
  loanId: number
  loanNumber: string
  goods: string | null
  supplier: string | null
  clientId: number
  clientName: string
  mobile: string | null
  daysLate: number
  bucket: string
  overdueAmount: number
  overdueBills: number
  lastContactAt: string | null
  lastContactChannel: string | null
  lastContactOutcome: string | null
  promiseAmount: number | null
  promiseDate: string | null
  promiseStatus: string | null
  collector: string | null
  collectorName: string | null
  nextActionCode: string | null
  nextActionDate: string | null
  /** set when the finance is not overdue but has a bill falling due within the reminder days: days until it */
  dueInDays?: number | null
  /** a legal case not closed (Phase 2): still on the worklist */
  inLegal?: boolean
  /** no open legal case, the last one closed: its closing reason */
  legalClosedReason?: string | null
  /** a repossession in progress: PENDING, APPROVED or TAKEN (18 Dec 2026) */
  repossessionStatus?: string | null
  /** an open hardship case's end date (22 Dec 2026): reminders and legal steps wait */
  hardshipUntil?: string | null
}

export type ColBucketCount = { bucket: string; count: number; amount: number }

export type ColWorklist = {
  today: string
  rows: ColWorkRow[]
  buckets: ColBucketCount[]
  promisesDueToday: number
  brokenPromises: number
  notAssigned: number
  collectors: ColCollector[]
  canAssign: boolean
  me: string
}

export type ColBill = { installmentNo: number; dueDate: string; daysLate: number; amount: number; lateFee: number }
export type ColPromise = { promiseId: number; madeDate: string; madeBy: string; payByDate: string; amount: number; paidAmount: number; statusCode: string }
export type ColHistory = { at: string; kind: string; title: string; detail: string | null; by: string }
export type ColRules = { fromHour: number; toHour: number; maxCallsDay: number; callsToday: number; maxContactsWeek: number; contactsWeek: number }

export type ColCase = {
  loanId: number
  loanNumber: string
  goods: string | null
  supplier: string | null
  clientId: number
  clientNumber: string
  clientName: string
  mobile: string | null
  address: string | null
  email: string | null
  daysLate: number
  bucket: string
  overdueAmount: number
  payoffToday: number | null
  collector: string | null
  collectorName: string | null
  nextActionCode: string | null
  nextActionDate: string | null
  bills: ColBill[]
  promises: ColPromise[]
  history: ColHistory[]
  rules: ColRules
  canWork: boolean
  canAssign: boolean
  collectors: ColCollector[]
  channels: ColOption[]
  outcomes: ColOutcome[]
  actions: ColOption[]
  today: string
  /** the bill(s) falling due within the reminder days */
  dueSoonAmount: number
  dueInDays: number | null
  /** a closed (paid off) finance: the page is display only (18 Dec 2026) */
  isClosed: boolean
  closedDate: string | null
}

export type ColContactSave = {
  loanId: number
  channelCode: string
  outcomeCode: string
  note: string | null
  nextActionCode: string | null
  nextActionDate: string | null
  promiseAmount: number | null
  promiseDate: string | null
}

export type ColEmailSend = {
  loanId: number
  subject: string
  englishText: string
  arabicText: string
  note: string | null
  nextActionCode: string | null
  nextActionDate: string | null
}

export type ColCollectorStat = {
  collector: string | null
  name: string
  finances: number
  overdueAmount: number
  collectedThisMonth: number
  promisesKept: number
  promisesBroken: number
}

export type ColDashboard = {
  today: string
  buckets: ColBucketCount[]
  promisesMade: number
  promisesKept: number
  promisesBroken: number
  promisesOpen: number
  collectors: ColCollectorStat[]
}

// ---------------------------------------------------------------- Phase 2 (Previews 10 and 11, 17 Dec 2026)

/** the pay-off parts on the books; charges = charges and insurance */
export type ColPayoffParts = { principal: number; interest: number; lateFee: number; charges: number; total: number }

export type ColSettlement = {
  settlementId: number
  proposedDate: string
  proposedBy: string
  proposedByName: string
  payByDate: string
  paidInCode: string
  reason: string
  due: ColPayoffParts
  waive: ColPayoffParts
  settlementAmount: number
  waiveAmount: number
  statusCode: string
  decidedByName: string | null
  decidedAt: string | null
  decisionComment: string | null
  paidAmount: number
  waivedAmount: number
  closedDate: string | null
  workflowInstanceId: number | null
}

export type ColSettlements = {
  payoff: ColPayoffParts
  canPropose: boolean
  proposeBlocked: string | null
  settlements: ColSettlement[]
  daysLate: number
  me: string
}

export type ColSettlementPropose = {
  /** the approver, when the approval type lets the maker pick (20 Dec 2026) */
  pickedApprover?: string | null
  payByDate: string | null
  paidInCode: string
  reason: string
  principalWaive: number
  interestWaive: number
  lateFeeWaive: number
  chargesWaive: number
}

export type ColLegalHearing = { hearingId: number; hearingDate: string; outcome: string; nextHearingDate: string | null }
export type ColLegalFee = { feeId: number; feeDate: string; feeName: string; amount: number; chargedToCode: string; paidAmount: number; glTranSetId: string | null
  /** what Treasury has paid the lawyer of this fee (18 Dec 2026) */
  lawyerPaidAmount?: number
  /** a reversal after approval (22 Dec 2026): PENDING while it waits, REVERSED once done */
  reversalStatusCode?: 'PENDING' | 'REVERSED' | null; reversalReason?: string | null }

export type ColLegalCase = {
  legalCaseId: number
  stageCode: string
  caseTypeCode: string
  caseTypeName: string
  lawyerCode: string
  lawyerName: string
  reason: string
  sentDate: string
  sentByName: string
  caseNumber: string | null
  courtName: string | null
  filedDate: string | null
  amountClaimed: number | null
  nextHearingDate: string | null
  closedDate: string | null
  hearings: ColLegalHearing[]
  fees: ColLegalFee[]
  judgmentDate: string | null
  judgmentResultCode: string | null
  amountAwarded: number | null
  enforcementDate: string | null
  amountRecovered: number | null
  closingReasonCode: string | null
}

export type ColLegal = {
  case: ColLegalCase | null
  inLegal: boolean
  canSend: boolean
  canEdit: boolean
  caseTypes: ColOption[]
  lawyers: ColOption[]
  stages: ColOption[]
  results: ColOption[]
  closingReasons: ColOption[]
  /** set when the fee waits for approval in the Inbox (20 Dec 2026) */
  notice?: string | null
}

export type ColLegalUpdate = {
  stageCode: string
  caseTypeCode: string
  lawyerCode: string
  caseNumber: string | null
  courtName: string | null
  filedDate: string | null
  amountClaimed: number | null
  nextHearingDate: string | null
  judgmentDate: string | null
  judgmentResultCode: string | null
  amountAwarded: number | null
  enforcementDate: string | null
  amountRecovered: number | null
  closingReasonCode: string | null
}

/** A line of the Settlements tab of the worklist (Preview 17) */
export type ColSettlementRow = {
  settlementId: number
  loanId: number
  loanNumber: string
  clientName: string
  proposedDate: string
  proposedByName: string
  settlementAmount: number
  waiveAmount: number
  payByDate: string
  statusCode: string
}

export const settlementNames: Record<string, string> = {
  PENDING: 'Waiting for approval', APPROVED: 'Approved', PAID: 'Paid', REJECTED: 'Rejected', EXPIRED: 'Expired'
}
/** the Settlements tab chips (no green): waiting navy, approved orange, paid brown, rejected and expired grey */
export const settlementRowClass: Record<string, string> = { PENDING: 'cl-po', APPROVED: 'cl-so', PAID: 'cl-sp', REJECTED: 'cl-sx', EXPIRED: 'cl-sx' }
export const paidInNames: Record<string, string> = { ONE: 'One payment', UP_TO_3: 'Up to 3 payments by the date' }

const base = '/api/collection/collections'

export const collectionsApi = {
  worklist: () => http.get<ColWorklist>(`${base}/worklist`),
  dashboard: () => http.get<ColDashboard>(`${base}/dashboard`),
  get: (loanId: number) => http.get<ColCase>(`${base}/${loanId}`),
  saveContact: (dto: ColContactSave) => http.post<ColCase>(`${base}/contacts`, dto),
  sendEmail: (dto: ColEmailSend) => http.post<ColCase>(`${base}/contacts/email`, dto),
  assign: (loanIds: number[], collectorUserName: string | null) =>
    http.post<{ message: string }>(`${base}/assign`, { loanIds, collectorUserName }),
  settlementList: () => http.get<ColSettlementRow[]>(`${base}/settlements`),
  settlements: (loanId: number) => http.get<ColSettlements>(`${base}/${loanId}/settlements`),
  propose: (loanId: number, dto: ColSettlementPropose) => http.post<ColSettlements>(`${base}/${loanId}/settlements`, dto),
  legal: (loanId: number) => http.get<ColLegal>(`${base}/${loanId}/legal`),
  sendToLegal: (loanId: number, caseTypeCode: string, lawyerCode: string, reason: string) =>
    http.post<ColLegal>(`${base}/${loanId}/legal`, { caseTypeCode, lawyerCode, reason }),
  updateLegal: (loanId: number, caseId: number, dto: ColLegalUpdate) => http.put<ColLegal>(`${base}/${loanId}/legal/${caseId}`, dto),
  addHearing: (loanId: number, caseId: number, hearingDate: string, outcome: string, nextHearingDate: string | null) =>
    http.post<ColLegal>(`${base}/${loanId}/legal/${caseId}/hearings`, { hearingDate, outcome, nextHearingDate }),
  addFee: (loanId: number, caseId: number, feeDate: string | null, feeName: string, amount: number, chargedToCode: string, pickedApprover: string | null = null) =>
    http.post<ColLegal>(`${base}/${loanId}/legal/${caseId}/fees`, { feeDate, feeName, amount, chargedToCode, pickedApprover }),
  /** reverse a legal fee (22 Dec 2026) */
  reverseFee: (loanId: number, feeId: number, reason: string, pickedApprover: string | null) =>
    http.post<ColLegal>(`${base}/${loanId}/legal/fees/${feeId}/reverse`, { reason, pickedApprover })
}

/** An Egyptian mobile (0100 123 4567) in the international form wa.me needs (201001234567). */
export function waNumber(mobile: string | null): string | null {
  const d = (mobile ?? '').replace(/\D/g, '')
  if (!d) return null
  if (d.startsWith('20')) return d
  return d.startsWith('0') ? `20${d.slice(1)}` : d
}

export const channelNames: Record<string, string> = { CALL: 'Call', SMS: 'SMS', WHATSAPP: 'WhatsApp', EMAIL: 'Email', VISIT: 'Visit', LETTER: 'Letter' }
export const channelIcons: Record<string, string> = {
  CALL: 'fa-phone', SMS: 'fa-commenting-o', WHATSAPP: 'fa-whatsapp', EMAIL: 'fa-at', VISIT: 'fa-home', LETTER: 'fa-envelope-o'
}
export const outcomeNames: Record<string, string> = {
  PROMISED: 'Promised to pay', REFUSED: 'Refused', ASKED_TIME: 'Asked for time', NO_ANSWER: 'No answer', PHONE_OFF: 'Phone off',
  WRONG_NUMBER: 'Wrong number', RELATIVE: 'Spoke to a relative', SENT: 'Sent', REPLIED_PROMISED: 'Replied · promised to pay',
  REPLIED_ASKED_TIME: 'Replied · asked for time', NOT_DELIVERED: 'Not delivered', BOUNCED: 'Bounced (wrong email)',
  MET_PROMISED: 'Met · promised to pay', MET_REFUSED: 'Met · refused', MET_ASKED_TIME: 'Met · asked for time', NOT_HOME: 'Not at home',
  WRONG_ADDRESS: 'Wrong address', POSTED: 'Sent by post', HAND_DELIVERED: 'Delivered by hand', RETURNED: 'Returned (wrong address)'
}
export const actionNames: Record<string, string> = { CALL: 'Call', VISIT: 'Visit', LETTER: 'Letter', CHECK_PAYMENT: 'Check payment', ESCALATE: 'Escalate' }
export const promiseNames: Record<string, string> = { OPEN: 'Open', KEPT: 'Kept', BROKEN: 'Broken' }
export const promiseClass: Record<string, string> = { OPEN: 'cl-po', KEPT: 'cl-sp', BROKEN: 'cl-pb' }

/** The bucket's badge colour by its first day: up to 30, 60, 90, after. */
export const DUE_SOON = 'Due soon'

export function bucketClass(bucket: string): string {
  if (bucket === DUE_SOON) return 'cl-po'
  if (bucket.endsWith('+')) return 'cl-b4'
  const from = Number(bucket.split('-')[0])
  return from <= 30 ? 'cl-b1' : from <= 60 ? 'cl-b2' : from <= 90 ? 'cl-b3' : 'cl-b4'
}

/** Due today, Due tomorrow, Due in 3 days */
export function dueIn(days: number): string {
  return days <= 0 ? tr('Due today') : days === 1 ? tr('Due tomorrow') : `${tr('Due in')} ${days} ${tr('days')}`
}

const dayMonth = new Intl.DateTimeFormat('en-GB', { timeZone: 'Africa/Cairo', day: '2-digit', month: 'short' })
/** 14 Dec */
export const dm = (v: string | null | undefined) => (v ? dayMonth.format(new Date(v)) : '')
