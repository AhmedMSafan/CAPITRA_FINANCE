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
  projects: { projectId: number; projectCode: string; name: string; location: string | null; status: string | null; isActive: boolean }[]
  portfolios: { portfolioId: number; portfolioNo: string; project: string; status: string; statusCode: string; amount: number; paidOn: string | null; outstanding: number }[]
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
