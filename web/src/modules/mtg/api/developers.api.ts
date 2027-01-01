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
