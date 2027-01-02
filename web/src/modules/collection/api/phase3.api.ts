// Collections Phase 3 (agreed with Ahmed, 18 Dec 2026): A automatic assignment rules, B field visits, C repossession of consumer finance goods,
// D collector performance.
import { http } from '@/shared/api/http'

const base = '/api/collection/collections'

/** A: one assignment rule; the first active rule (by order) a finance matches decides its collector */
export type ColAssignRule = {
  ruleId: number; orderNo: number; name: string; daysFrom: number | null; daysTo: number | null; amountFrom: number | null; amountTo: number | null
  productCode: string | null; productName: string | null; governorates: string[]; collectors: string[]; collectorNames: string[]
  pickCode: 'FEWEST' | 'ROTATE'; maxPerCollector: number | null; isActive: boolean
  /** a new rule or a change waiting for a second user's approval: who made it, whether it is a new rule, whether I may decide it */
  pendingBy?: string | null; isNew?: boolean; canDecide?: boolean
}
export type ColAssignRules = {
  rules: ColAssignRule[]; collectors: { userName: string; name: string; finances: number }[]; products: { code: string; name: string }[]
  governorates: { code: string; name: string }[]; moveOnChange: boolean; canEdit: boolean
}
export type ColAssignRuleSave = Omit<ColAssignRule, 'ruleId' | 'productName' | 'collectorNames' | 'pendingBy' | 'isNew' | 'canDecide'> & { ruleId: number | null; pickedApprover: string | null }

/** B: a planned visit and its result */
export type ColVisit = {
  visitId: number; loanId: number; loanNumber: string; clientName: string; mobile: string | null; address: string | null; visitDate: string
  collector: string; collectorName: string; plannedByName: string; note: string | null; statusCode: 'PLANNED' | 'DONE' | 'CANCELLED'
  outcomeCode: string | null; resultNote: string | null; doneAt: string | null; daysLate: number; overdueAmount: number
}
export const VISIT_OUTCOMES: { code: string; name: string; promise?: boolean }[] = [
  { code: 'MET_PROMISED', name: 'Met · promised to pay', promise: true }, { code: 'MET_ASKED_TIME', name: 'Met · asked for time' },
  { code: 'MET_REFUSED', name: 'Met · refused' }, { code: 'NOT_HOME', name: 'Not at home' }, { code: 'RELATIVE', name: 'Spoke to a relative' },
  { code: 'WRONG_ADDRESS', name: 'Wrong address' },
]

/** C: a repossession of the goods of a consumer finance */
export type ColRepossession = {
  repossessionId: number; statusCode: 'PENDING' | 'APPROVED' | 'TAKEN' | 'SOLD' | 'REJECTED'; reason: string; openedDate: string; openedByName: string
  decidedByName: string | null; takenDate: string | null; storage: string | null; conditionCode: string | null; estimatedValue: number | null
  owedAtRepossession: number | null; saleDate: string | null; buyer: string | null; salePrice: number | null; bankAccount: string | null
  saleStatusCode: 'PENDING' | 'POSTED' | null; resaleLoss: number | null; surplus: number | null
  /** the product's default for a sale above what is owed (CUSTOMER unless the product says INCOME); the sale can change it */
  surplusRule: 'CUSTOMER' | 'INCOME'; glTranSetId: string | null
  /** the sale entered: its choice, who entered it, whether I may approve it */
  saleSurplusRule: 'CUSTOMER' | 'INCOME' | null; saleByName: string | null; canDecideSale: boolean
  /** a reversal after approval (22 Dec 2026): REPOSSESSION (not sold) or SALE; PENDING while it waits for approval */
  reversalStatusCode: 'PENDING' | 'REVERSED' | null; reversalKindCode: 'REPOSSESSION' | 'SALE' | null; reversalReason: string | null
  reversalRequestedBy: string | null; canReverse: boolean
}
export type ColRepossessionView = {
  repossession: ColRepossession | null; goods: string; supplier: string; payoffToday: number; canOpen: boolean; canDecide: boolean; canWork: boolean
  accounts: { accountId: number; label: string; glCode: string }[]
  goodsPrice: number | null; boughtOn: string; today: string
}

/** D: one collector's results in the period */
export type ColPerformanceRow = {
  collector: string; name: string; finances: number; overdueAmount: number; contacts: number; visits: number; promisesMade: number; promisesKept: number
  promisesBroken: number; collected: number; settlements: number; sentToLegal: number
}
export type ColPerformance = { from: string; to: string; rows: ColPerformanceRow[] }

export const phase3Api = {
  assignRules: () => http.get<ColAssignRules>(`${base}/assignment-rules`),
  saveAssignRule: (r: ColAssignRuleSave) => http.post<ColAssignRules>(`${base}/assignment-rules`, r),
  autoAssign: () => http.post<{ message: string }>(`${base}/auto-assign`, {}),
  myVisits: () => http.get<ColVisit[]>(`${base}/visits`),
  visitsOf: (loanId: number) => http.get<ColVisit[]>(`${base}/${loanId}/visits`),
  planVisit: (loanId: number, body: { visitDate: string; address: string; collector: string; note: string | null }) =>
    http.post<ColVisit>(`${base}/${loanId}/visits`, body),
  recordVisit: (visitId: number, body: { outcomeCode: string; note: string | null; promiseAmount: number | null; promiseDate: string | null }) =>
    http.post<ColVisit>(`${base}/visits/${visitId}/result`, body),
  repossession: (loanId: number) => http.get<ColRepossessionView>(`${base}/${loanId}/repossession`),
  openRepossession: (loanId: number, reason: string, pickedApprover: string | null) =>
    http.post<ColRepossessionView>(`${base}/${loanId}/repossession`, { reason, pickedApprover }),
  goodsTaken: (loanId: number, body: { takenDate: string; storage: string; conditionCode: string; estimatedValue: number }) =>
    http.post<ColRepossessionView>(`${base}/${loanId}/repossession/taken`, body),
  sale: (loanId: number, body: { saleDate: string; buyer: string; salePrice: number; accountId: number; surplusRule: 'CUSTOMER' | 'INCOME'; pickedApprover: string | null }) =>
    http.post<ColRepossessionView>(`${base}/${loanId}/repossession/sale`, body),
  /** reverse the repossession (not sold) or the sale (22 Dec 2026) */
  reverseRepossession: (loanId: number, reason: string, pickedApprover: string | null) =>
    http.post<ColRepossessionView>(`${base}/${loanId}/repossession/reverse`, { reason, pickedApprover }),
  performance: (from: string, to: string) => http.get<ColPerformance>(`${base}/performance${from && to ? `?from=${from}&to=${to}` : ''}`),
}
