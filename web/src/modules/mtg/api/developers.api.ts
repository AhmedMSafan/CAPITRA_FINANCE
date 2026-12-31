// Purchased Portfolio › Real Estate Developers in CAPITRA's own screens (31 Dec 2026): the list, a developer's page and its limit.
import { http } from '@/shared/api/http'

export interface MtgDeveloperRow {
  developerId: number; developerCode: string; name: string; nameAr: string | null; riskLevel: string | null; projects: number; portfolios: number
  limit: number | null; used: number; left: number | null; isPending: boolean; isActive: boolean
}
export interface MtgDeveloperLimit {
  limit: number | null; basis: 'OUTSTANDING' | 'TOTAL'; basisName: string; paidOutstanding: number; paidTotal: number; approvedNotPaid: number; used: number
  left: number | null; pendingLimit: number | null; pendingReason: string | null; pendingBy: string | null; pendingAt: string | null
}
export interface MtgDeveloper {
  developerId: number; developerCode: string; legalNameAr: string; legalNameEn: string | null; commercialRegNo: string | null; taxRegNo: string | null
  incorporationDate: string | null; addressText: string | null; phoneNo: string | null; emailAddress: string | null; riskLevelCode: string | null; isActive: boolean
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
  create: (dto: MtgDeveloperSave) => http.post<number>('/api/mtg/developers', dto),
  update: (id: number, dto: MtgDeveloperSave) => http.put<number>(`/api/mtg/developers/${id}`, dto),
  requestLimit: (id: number, amount: number, reason: string) => http.post<void>(`/api/mtg/developers/${id}/limit`, { amount, reason })
}
