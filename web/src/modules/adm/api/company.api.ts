// Administration > Company profile (21 Dec 2026, Preview 61): the primary legal entity's profile, owners, board, logo and checks.
import { http } from '@/shared/api/http'

export type CompanyProfile = {
  legalEntityId: number; legalEntityCode: string; nameEn: string; nameAr: string | null; shortName: string | null
  commercialRegisterNo: string | null; taxRegistrationNo: string | null; legalFormCode: string | null
  addressEn: string | null; addressAr: string | null; phoneNo: string | null; emailAddress: string | null; websiteUrl: string | null
  fraLicenceNo: string | null; fraLicenceDate: string | null; activityStartDate: string | null; licensedActivities: string | null
  issuedCapitalAmount: number | null; paidCapitalAmount: number | null
}
export type Shareholder = {
  shareholderId: number; shareholderName: string; holderTypeCode: string; sharePct: number; beneficialOwner: string | null
  fraStatusCode: string; fraReference: string | null; fraDate: string | null; screeningResultCode: string | null
  screenedBy: string | null; screenedAt: string | null; fraNeeded: 'APPROVAL' | 'NOTICE' | null
}
export type BoardMember = {
  boardMemberId: number; memberName: string; boardRoleCode: string; genderCode: string; isIndependent: boolean; isExecutive: boolean
  represents: string | null; startDate: string | null; endDate: string | null; screeningResultCode: string | null
  screenedBy: string | null; screenedAt: string | null
}
export type CompanyCheck = {
  code: string; switchCode: string; figureCode: string | null; label: string; source: string; isOn: boolean; actual: string; isMet: boolean | null
}
export type CompanyPage = {
  profile: CompanyProfile | null; shareholders: Shareholder[]; board: BoardMember[]
  logo: { fileName: string; fileSizeBytes: number; changedAt: string } | null
  checks: CompanyCheck[]; candidates: { legalEntityId: number; legalEntityCode: string; nameEn: string }[]
}
export type CompanyHistory = { historyId: number; areaCode: string; actionCode: string; details: string; by: string; at: string }
export type ProfileSave = Omit<CompanyProfile, 'legalEntityId' | 'legalEntityCode'>
export type ShareholderSave = Omit<Shareholder, 'shareholderId' | 'screenedBy' | 'screenedAt' | 'fraNeeded'>
export type BoardMemberSave = Omit<BoardMember, 'boardMemberId' | 'screenedBy' | 'screenedAt'>

const API = '/api/fin/company'

export const companyApi = {
  get: () => http.get<CompanyPage>(API),
  history: () => http.get<CompanyHistory[]>(`${API}/history`),
  makePrimary: (id: number) => http.post<CompanyPage>(`${API}/primary/${id}`),
  saveProfile: (p: ProfileSave) => http.put<CompanyPage>(`${API}/profile`, p),
  addShareholder: (s: ShareholderSave) => http.post<CompanyPage>(`${API}/shareholders`, s),
  saveShareholder: (id: number, s: ShareholderSave) => http.put<CompanyPage>(`${API}/shareholders/${id}`, s),
  removeShareholder: (id: number) => http.delete<CompanyPage>(`${API}/shareholders/${id}`),
  addBoardMember: (b: BoardMemberSave) => http.post<CompanyPage>(`${API}/board`, b),
  saveBoardMember: (id: number, b: BoardMemberSave) => http.put<CompanyPage>(`${API}/board/${id}`, b),
  removeBoardMember: (id: number) => http.delete<CompanyPage>(`${API}/board/${id}`),
  saveLogo: (file: File) => {
    const form = new FormData()
    form.append('file', file)
    return http.upload<CompanyPage>(`${API}/logo`, form)
  },
  removeLogo: () => http.delete<CompanyPage>(`${API}/logo`)
}
