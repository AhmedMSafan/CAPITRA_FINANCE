import { http } from '@/shared/api/http'

export type Option = { value: string; label: string }

/** One changed field of the lending terms. */
export type TermChange = { field: string; oldValue: string; newValue: string }

/**
 * A set of a lending product's terms (LND_PRODUCT_VERSIONS), shown as the terms in force or a change to them (Ahmed, 27 Nov 2026:
 * one set of terms, no versions, no limits). changes: what it changes from the terms before it.
 */
export type LendingVersion = {
  productVersionId: number
  versionNo: number
  effectiveFromDate: string
  statusCode: 'DRAFT' | 'PENDING' | 'APPROVED' | 'REJECTED'
  isInForce: boolean
  repaymentFrequencyCode: string
  interestMethodCode: string
  annualRatePct: number
  dayCountCode: string
  lateFeeGraceDays: number
  lateFeeTypeCode: string
  lateFeeRatePct: number | null
  lateFeeFlatAmount: number | null
  lateFeeBaseCode: string
  paymentOrder: string[]
  isInsuranceRequired: boolean
  isPrepaymentAllowed: boolean
  prepaymentRecalcCode: string
  prepaymentFeePct: number
  earlySettlementFeePct: number
  earlyPaymentWindow: string | null
  /** repossessed goods sold for more than owed (18 Dec 2026): CUSTOMER (default) or INCOME */
  resaleSurplusCode?: string
  /** commercial papers (21 Dec 2026, Decree 869/2021 Cl 4.5) */
  isPapersRequired: boolean
  paperTypeCode: string
  paperCountCode: string
  papersCheckStepCode: string
  isPaperReturnOnPayment: boolean
  isPaperReturnAtClearance: boolean
  /** my waiting change's Inbox task, to recall it (21 Dec 2026) */
  recallInboxId: number | null
  changeReason: string | null
  createdBy: string
  requestedBy: string | null
  requestedAt: string | null
  decidedBy: string | null
  decidedAt: string | null
  decisionNotes: string | null
  canApprove: boolean
  approveBlockedReason: string | null
  rowVersion: number
  changes: TermChange[]
}

export type LendingProduct = {
  productId: number
  productCode: string
  productNameEn: string
  productNameAr: string | null
  businessLineCode: string
  licenceCode: 'CF'
  productTypeCode: string
  isActive: boolean
  versionInForce: number | null
  versions: LendingVersion[]
}

export type LendingProductsPage = {
  today: string
  canEdit: boolean
  canApprove: boolean
  products: LendingProduct[]
  options: {
    frequencies: Option[]; interestMethods: Option[]; dayCounts: Option[]; lateFeeTypes: Option[]; lateFeeBases: Option[]; paymentParts: Option[]; prepaymentRecalcs: Option[]; windowUnits: Option[]
    paperTypes: Option[]; paperCounts: Option[]; paperSteps: Option[]
  }
}

export type LendingVersionSave = {
  repaymentFrequencyCode: string
  interestMethodCode: string
  annualRatePct: number | null
  dayCountCode: string
  lateFeeGraceDays: number | null
  lateFeeTypeCode: string
  lateFeeRatePct: number | null
  lateFeeFlatAmount: number | null
  lateFeeBaseCode: string
  paymentOrder: string[]
  isInsuranceRequired: boolean
  isPrepaymentAllowed: boolean
  prepaymentRecalcCode: string
  prepaymentFeePct: number
  earlySettlementFeePct: number
  earlyPaymentWindow: string | null
  /** repossessed goods sold for more than owed (18 Dec 2026): CUSTOMER (default) or INCOME */
  resaleSurplusCode?: string
  /** commercial papers (21 Dec 2026, Decree 869/2021 Cl 4.5) */
  isPapersRequired: boolean
  paperTypeCode: string
  paperCountCode: string
  papersCheckStepCode: string
  isPaperReturnOnPayment: boolean
  isPaperReturnAtClearance: boolean
  changeReason: string | null
  rowVersion: number
}

const API = '/api/adm/lending-products'
const v = (id: number, action = '') => `${API}/versions/${id}${action ? '/' + action : ''}`

export const lendingProductsApi = {
  get: () => http.get<LendingProductsPage>(API),
  createDraft: (productId: number) => http.post<LendingProductsPage>(`${API}/${productId}/versions`, {}),
  save: (id: number, body: LendingVersionSave) => http.put<LendingProductsPage>(v(id), body),
  submit: (id: number, approver: string | null) => http.post<LendingProductsPage>(`${v(id, 'submit')}${approver ? `?approver=${encodeURIComponent(approver)}` : ''}`, {}),
  takeBack: (id: number) => http.post<LendingProductsPage>(v(id, 'take-back'), {}),
  discard: (id: number) => http.delete<LendingProductsPage>(v(id)),
  // a change that needs a second user is approved in the Inbox (21 Dec 2026)
}
