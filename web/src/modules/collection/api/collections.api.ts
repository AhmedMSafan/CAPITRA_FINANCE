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

const base = '/api/collection/collections'

export const collectionsApi = {
  worklist: () => http.get<ColWorklist>(`${base}/worklist`),
  dashboard: () => http.get<ColDashboard>(`${base}/dashboard`),
  get: (loanId: number) => http.get<ColCase>(`${base}/${loanId}`),
  saveContact: (dto: ColContactSave) => http.post<ColCase>(`${base}/contacts`, dto),
  sendEmail: (dto: ColEmailSend) => http.post<ColCase>(`${base}/contacts/email`, dto),
  assign: (loanIds: number[], collectorUserName: string | null) =>
    http.post<{ message: string }>(`${base}/assign`, { loanIds, collectorUserName })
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
export const promiseClass: Record<string, string> = { OPEN: 'cl-po', KEPT: 'cl-pk', BROKEN: 'cl-pb' }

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
