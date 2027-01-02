// Purchased Portfolio › Real Estate Developers in CAPITRA's own screens (31 Dec 2026): the list, a developer's page and its limit.
import { http } from '@/shared/api/http'
import type { CfFunding } from '@/modules/lnd/api/loans.api'

export interface MtgDeveloperRow {
  developerId: number; developerCode: string; name: string; nameAr: string | null; riskLevel: string | null; projects: number; portfolios: number
  limit: number | null; used: number; left: number | null; isPending: boolean; isActive: boolean; clientId: number | null
}
export interface MtgDeveloperLimit {
  limit: number | null; basis: 'OUTSTANDING' | 'TOTAL'; basisName: string; paidOutstanding: number; paidTotal: number; approvedNotPaid: number; used: number
  left: number | null; pendingLimit: number | null; pendingReason: string | null; pendingBy: string | null; pendingAt: string | null
}
export interface MtgDeveloper {
  developerId: number; developerCode: string; legalNameAr: string; legalNameEn: string | null; commercialRegNo: string | null; taxRegNo: string | null
  incorporationDate: string | null; addressText: string | null; phoneNo: string | null; emailAddress: string | null; riskLevelCode: string | null; isActive: boolean; clientId: number | null
  limit: MtgDeveloperLimit
  projects: { projectId: number; projectCode: string; name: string; location: string | null; status: string | null; isActive: boolean; nameEn: string | null; nameAr: string | null }[]
  portfolios: { portfolioId: number; portfolioNo: string; project: string; status: string; statusCode: string; amount: number; paidOn: string | null; outstanding: number; workflowStarted: boolean }[]
  signatories: { signatoryId: number; name: string; nationalId: string | null; jobTitle: string | null; validFrom: string | null; validTo: string | null; isActive: boolean }[]
  riskLevels: { value: string; label: string }[]
  canRecall: boolean
}
export interface MtgDeveloperSave {
  developerCode: string; legalNameAr: string; legalNameEn: string | null; commercialRegNo: string | null; taxRegNo: string | null; incorporationDate: string | null
  addressText: string | null; phoneNo: string | null; emailAddress: string | null; riskLevelCode: string | null; isActive: boolean
}

export const developersApi = {
  list: () => http.get<MtgDeveloperRow[]>('/api/mtg/developers'),
  get: (id: number) => http.get<MtgDeveloper>(`/api/mtg/developers/${id}`),
  byClient: (clientId: number) => http.get<MtgDeveloper | null>(`/api/mtg/developers/by-client/${clientId}`),
  update: (id: number, dto: MtgDeveloperSave) => http.put<number>(`/api/mtg/developers/${id}`, dto),
  requestLimit: (id: number, amount: number, reason: string) => http.post<void>(`/api/mtg/developers/${id}/limit`, { amount, reason })
}

// the Disbursement step in CAPITRA's own screen (31 Dec 2026): the package's calculation, the source of funds and Complete

export interface MtgDisbPreview {
  mode: string
  portfolio: { id: number; no: string; currency: string; status: string }
  totals: { disbDate: string; cheques: number; contracts: number; investors: number; face: number; pv: number; funding: number; margin: number; admin: number
    legal: number; valuation: number; fees: number; payable: number }
  done?: { tranSetId: string; paymentRef: string; comments: string; by: string; on: string } | null
  blockers: string[]
  warnings: string[]
  contracts: { acc: number; code: string; name: string; n: number; face: number; pv: number; margin: number; fees: number; clientNo: string | null; clientNew: string }[]
  gl: { j: number; account: string; name: string; dr: number; cr: number; description: string }[]
  charges: { code: string; name: string; calc: number; amount: number; mode: string; problem: string | null }[]
}
export interface MtgDisbScreen { preview: MtgDisbPreview; funding: CfFunding; payable: number }
export interface MtgDisbComplete {
  disbDate: string; marginMode: string | null; source: unknown; paymentRef: string; comment: string; taskId: number | null
}

export const disbursementApi = {
  get: (id: number, disbDate?: string) => http.get<MtgDisbScreen>(`/api/mtg/portfolios/${id}/disbursement${disbDate ? `?disbDate=${disbDate}` : ''}`),
  complete: (id: number, dto: MtgDisbComplete) => http.post<{ tranSetId: string | null; message: string | null }>(`/api/mtg/portfolios/${id}/disbursement/complete`, dto)
}

/** A developer's project (1 Jan 2027), as FINOVA's Projects Details (page 106). */
export type MtgProjectForm = {
  projectCode: string; projectNameAr: string; projectNameEn: string | null; locationText: string | null; landArea: number | null
  titleDeedNo: string | null; buildingLicenseNo: string | null; buildingLicenseDate: string | null; projectCompletionPct: number | null
  projectStatus: string | null; isActive: boolean; rowVersion: number
}
/** The project statuses (1 Jan 2027): a project takes new portfolios while planned, under construction or completed. */
export const PROJECT_STATUSES = [
  { value: 'PLANNED', label: 'Planned', active: true }, { value: 'UNDER_CONSTRUCTION', label: 'Under construction', active: true },
  { value: 'COMPLETED', label: 'Completed', active: true }, { value: 'ON_HOLD', label: 'On hold', active: false }, { value: 'CLOSED', label: 'Closed', active: false }
]
export const statusOf = (code: string | null) => PROJECT_STATUSES.find((s) => s.value === code) ?? { value: code ?? '', label: code ?? '—', active: false }
export const projectsApi = {
  get: (projectId: number) => http.get<MtgProjectForm>(`/api/mtg/projects/${projectId}`),
  create: (developerId: number, f: MtgProjectForm) => http.post<number>(`/api/mtg/developers/${developerId}/projects`, f),
  update: (projectId: number, f: MtgProjectForm) => http.put<void>(`/api/mtg/projects/${projectId}`, f),
  /** true when deleted; false when the project has portfolios or units and was made inactive */
  remove: (projectId: number) => http.delete<boolean>(`/api/mtg/projects/${projectId}`)
}

/** A purchased portfolio's details (1 Jan 2027), as FINOVA's Portfolio Details (page 202). */
export type MtgPortfolioForm = {
  portfolioNo: string; requestDate: string | null; projectId: number | null; currencyCode: string; termMonths: number | null; comments: string | null
  coveragePct: number | null; marginPct: number | null; reservedPct: number | null; pvRate: number | null; lateFeeRate: number | null
  adminExpensePct: number | null; legalFeePerUnit: number | null; valuationFeePerUnit: number | null; rowVersion: number
}
export const portfolioFormApi = {
  /** the figures a new portfolio starts from (Portfolio Purchasing Terms) */
  defaults: () => http.get<MtgPortfolioForm>('/api/mtg/portfolios/defaults'),
  get: (portfolioId: number) => http.get<{ portfolioId: number; developerId: number; statusCode: string; hasAccounts: boolean; form: MtgPortfolioForm }>(`/api/mtg/portfolios/${portfolioId}/form`),
  create: (developerId: number, f: MtgPortfolioForm) => http.post<number>(`/api/mtg/developers/${developerId}/portfolios`, f),
  update: (portfolioId: number, f: MtgPortfolioForm) => http.put<void>(`/api/mtg/portfolios/${portfolioId}/form`, f),
  remove: (portfolioId: number) => http.delete<void>(`/api/mtg/portfolios/${portfolioId}/form`),
  /** Start workflow: the first task, Loading Excel Data, waits in the Inbox */
  startWorkflow: (portfolioId: number) => http.post<number | null>(`/api/mtg/portfolios/${portfolioId}/start-workflow`, {})
}

/** One step of the Purchased Portfolio workflow: DONE (opens view only), OPEN (waiting now, done from the Inbox), LATER (not reached). */
export interface MtgPortfolioStep {
  stepCode: string; stepName: string; role: string | null; route: string | null; status: 'DONE' | 'OPEN' | 'LATER'; outcome: string | null
  doneBy: string | null; doneAt: string | null; since: string | null
}
export interface MtgPortfolioSummary {
  portfolioId: number; developerId: number; portfolioNo: string; statusCode: string; statusName: string; developer: string; project: string
  projectAr: string | null; projectCode: string; currencyCode: string; requestDate: string; workflowStarted: boolean
  value: {
    faceValue: number; outstanding: number; proposedPurchase: number; expectedReturn: number; arrears: number; accounts: number; investors: number
    excluded: number; selectedAccounts: number; selectedFaceValue: number; selectedOutstanding: number; selectedPaid: number
  }
  terms: {
    termMonths: number | null; coveragePct: number | null; marginPct: number | null; reservedPct: number; pvRate: number; lateFeeRate: number
    adminExpensePct: number | null; legalFeePerUnit: number | null; valuationFeePerUnit: number | null
  }
  decision: {
    boardDecision: string | null; boardDecisionNo: string | null; boardDecisionDate: string | null; submittedAt: string | null; approvedAt: string | null
    rejectionReason: string | null; comments: string | null
  }
  steps: MtgPortfolioStep[]
  investors: { code: string; name: string; nameAr: string | null; nationalId: string | null; contracts: number; contractValue: number; paid: number; outstanding: number; decision: string; aml: string }[]
  accounts: {
    investorCode: string; investor: string; unitCode: string; unitType: string | null; contractNo: string | null; contractDate: string | null; contractValue: number
    paid: number; outstanding: number; installment: number | null; regularMonths: number; arrears: number; status: string | null; decision: string
  }[]
  history: { from: string | null; to: string; at: string; by: string; comments: string | null }[]
  developerLimit: MtgDeveloperLimit
}
export interface MtgImportScreen {
  portfolioId: number; developerId: number; portfolioNo: string; developer: string; project: string; projectCode: string; statusCode: string; statusName: string
  workflowStarted: boolean; taskId: number | null; canImport: boolean; approves: boolean; lastStatus: string | null; lastFile: string | null
  kpis: { accounts: number; investors: number; units: number; contractValue: number; paid: number; outstanding: number; arrears: number }
}
export interface MtgImportRow { sheet: string; row: number; code: string | null; name: string | null; valid: boolean; message: string }
export interface MtgImportValidation {
  status: 'VALIDATED' | 'ERROR'; total: number; valid: number; errors: number
  sheets: { sheet: string; total: number; valid: number; errors: number }[]; rows: MtgImportRow[]
}
const workbook = (file: File) => {
  const form = new FormData()
  form.append('file', file)
  return form
}
/** The Portfolio screen and Load portfolio data (1 Jan 2027). */
export const portfolioApi = {
  summary: (portfolioId: number) => http.get<MtgPortfolioSummary>(`/api/mtg/portfolios/${portfolioId}/summary`),
  importScreen: (portfolioId: number) => http.get<MtgImportScreen>(`/api/mtg/portfolios/${portfolioId}/import`),
  validate: (portfolioId: number, file: File) => http.upload<MtgImportValidation>(`/api/mtg/portfolios/${portfolioId}/import/validate`, workbook(file)),
  importWorkbook: (portfolioId: number, file: File) => http.upload<{ imported: number; nextTaskId: number | null }>(`/api/mtg/portfolios/${portfolioId}/import`, workbook(file))
}

export interface MtgAmlRow {
  accountId: number; investorId: number; investorCode: string; investor: string; investorAr: string | null; contractNo: string | null; unitCode: string | null
  contractValue: number; paid: number; outstanding: number; decision: string | null; aml: string
}
export interface MtgAmlCheck {
  subjectType: 'DEVELOPER' | 'INVESTOR'; subjectId: number; subjectName: string; checkType: string; result: string; risk: string | null; matchScore: number | null
  screeningDate: string; referenceNo: string | null; details: string | null
}
export interface MtgAmlScreen {
  portfolioId: number; developerId: number; portfolioNo: string; developer: string; project: string; statusCode: string; statusName: string
  taskId: number | null; canAccept: boolean; canReject: boolean; developerClientId: number | null
  developerCompliance: { code: string; label: string; reasons: string[] }; rows: MtgAmlRow[]; checks: MtgAmlCheck[]
}
export interface MtgAmlCheckRequest {
  subjectId: number; checkType: string; result: string; risk: string; matchScore: number | null
  screeningDate: string; referenceNo: string | null; details: string | null
}
/** The AML Review step (1 Jan 2027). */
export const amlApi = {
  get: (portfolioId: number) => http.get<MtgAmlScreen>(`/api/mtg/portfolios/${portfolioId}/aml`),
  addCheck: (portfolioId: number, body: MtgAmlCheckRequest) => http.post<void>(`/api/mtg/portfolios/${portfolioId}/aml/checks`, body),
  decide: (portfolioId: number, accountIds: number[], decision: 'SELECTED' | 'EXCLUDED') =>
    http.put<void>(`/api/mtg/portfolios/${portfolioId}/aml/decisions`, { accountIds, decision }),
  complete: (portfolioId: number, action: 'ACCEPT' | 'REJECT', comment: string) =>
    http.post<number | null>(`/api/mtg/portfolios/${portfolioId}/aml/complete`, { action, comment })
}

export interface MtgInquiry {
  inquiryId: number; inquiryTypeCode: string; inquiryType: string; subjectType: string; subjectId: number | null; subjectName: string | null
  inquiryDate: string | null; referenceNo: string | null; result: string | null; risk: string | null; details: string | null
}
export interface MtgInquiryRow {
  accountId: number; investorId: number; investorCode: string; investor: string; investorAr: string | null; contractNo: string | null; unitCode: string | null
  contractValue: number; paid: number; outstanding: number; decision: string; inquiries: number; lastRisk: string | null
}
export interface MtgInquiryScreen {
  portfolioId: number; developerId: number; projectId: number; portfolioNo: string; developer: string; project: string; statusCode: string; statusName: string
  taskId: number | null; canApprove: boolean; canReject: boolean; types: { code: string; name: string; nameAr: string | null }[]
  inquiries: MtgInquiry[]; rows: MtgInquiryRow[]
}
export interface MtgInquiryRequest {
  inquiryTypeCode: string; subjectType: string; subjectId: number | null; inquiryDate: string | null; referenceNo: string | null; result: string | null
  risk: string | null; details: string | null
}
/** The Portfolio Inquiry step (2 Jan 2027). */
export const inquiryApi = {
  get: (portfolioId: number) => http.get<MtgInquiryScreen>(`/api/mtg/portfolios/${portfolioId}/inquiries`),
  save: (portfolioId: number, inquiryId: number | null, body: MtgInquiryRequest) => inquiryId
    ? http.put<void>(`/api/mtg/portfolios/${portfolioId}/inquiries/${inquiryId}`, body)
    : http.post<void>(`/api/mtg/portfolios/${portfolioId}/inquiries`, body),
  remove: (portfolioId: number, inquiryId: number) => http.delete<void>(`/api/mtg/portfolios/${portfolioId}/inquiries/${inquiryId}`),
  exclude: (portfolioId: number, accountId: number) => http.post<void>(`/api/mtg/portfolios/${portfolioId}/inquiries/exclude/${accountId}`, {}),
  complete: (portfolioId: number, action: 'APPROVE' | 'REJECT', comment: string | null) =>
    http.post<number | null>(`/api/mtg/portfolios/${portfolioId}/inquiries/complete`, { action, comment })
}

export interface MtgLegalReview {
  ownership: boolean; buildingLicense: boolean; registration: boolean; mortgage: boolean; encumbranceFree: boolean; titleDeed: boolean
  findings: string | null; recommendation: string | null; reviewedBy: string | null; reviewDate: string | null; approvedBy: string | null; approvedDate: string | null
}
export interface MtgLegalRow {
  accountId: number; investorCode: string; investor: string; investorAr: string | null; contractNo: string | null; unitCode: string | null
  contractValue: number; outstanding: number; decision: string | null
}
export interface MtgLegalScreen {
  portfolioId: number; developerId: number; portfolioNo: string; developer: string; project: string; statusCode: string; statusName: string
  taskId: number | null; canAccept: boolean; canReject: boolean; userName: string | null; review: MtgLegalReview | null; rows: MtgLegalRow[]
}
/** The Legal Review step (2 Jan 2027). */
export const legalApi = {
  get: (portfolioId: number) => http.get<MtgLegalScreen>(`/api/mtg/portfolios/${portfolioId}/legal`),
  save: (portfolioId: number, body: MtgLegalReview) => http.put<void>(`/api/mtg/portfolios/${portfolioId}/legal`, body),
  decide: (portfolioId: number, accountId: number, decision: 'SELECTED' | 'EXCLUDED') => http.put<void>(`/api/mtg/portfolios/${portfolioId}/legal/decision`, { accountId, decision }),
  complete: (portfolioId: number, action: 'ACCEPT' | 'REJECT', comment: string | null) =>
    http.post<number | null>(`/api/mtg/portfolios/${portfolioId}/legal/complete`, { action, comment })
}

export interface MtgValuation {
  valuationId: number; typeCode: string; typeName: string; unitId: number | null; unitCode: string | null; valuerName: string | null; valuerRegistrationNo: string | null
  valuationDate: string | null; marketValue: number | null; recommendedValue: number | null; completionPct: number | null; facilitiesStatus: string | null
  reportDocumentId: number | null; reportName: string | null; approvedBy: string | null; approvedDate: string | null
}
export interface MtgValuationScreen {
  portfolioId: number; developerId: number; portfolioNo: string; developer: string; project: string; statusCode: string; statusName: string; currencyCode: string
  faceValue: number; outstanding: number; taskId: number | null; canComplete: boolean; types: { value: string; name: string }[]; units: { value: string; name: string }[]
  valuations: MtgValuation[]
}
export interface MtgValuationRequest {
  typeCode: string; unitId: number | null; valuerName: string | null; valuerRegistrationNo: string | null; valuationDate: string | null; marketValue: number | null
  recommendedValue: number | null; completionPct: number | null; facilitiesStatus: string | null; approvedBy: string | null; approvedDate: string | null
}
/** The Portfolio Valuation step (2 Jan 2027). */
export const valuationApi = {
  get: (portfolioId: number) => http.get<MtgValuationScreen>(`/api/mtg/portfolios/${portfolioId}/valuations`),
  save: (portfolioId: number, valuationId: number | null, body: MtgValuationRequest) => valuationId
    ? http.put<number>(`/api/mtg/portfolios/${portfolioId}/valuations/${valuationId}`, body)
    : http.post<number>(`/api/mtg/portfolios/${portfolioId}/valuations`, body),
  remove: (portfolioId: number, valuationId: number) => http.delete<void>(`/api/mtg/portfolios/${portfolioId}/valuations/${valuationId}`),
  upload: (portfolioId: number, valuationId: number, file: File) => {
    const form = new FormData()
    form.append('file', file)
    return http.upload<void>(`/api/mtg/portfolios/${portfolioId}/valuations/${valuationId}/report`, form)
  },
  report: (portfolioId: number, valuationId: number) => http.blob(`/api/mtg/portfolios/${portfolioId}/valuations/${valuationId}/report`),
  complete: (portfolioId: number, comment: string | null) => http.post<number | null>(`/api/mtg/portfolios/${portfolioId}/valuations/complete`, { comment })
}
