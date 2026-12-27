import { http } from '@/shared/api/http'

/** iScore credit inquiry on a customer, for every module (27 Dec 2026, RFP 7.A.1). */
export type IscoreOtherLender = { lender: string; facilityType: string; balance: number; monthlyInstalment: number; daysLate: number; status: string }
export type LndIscoreInquiry = {
  inquiryId: number; sourceCode: string; inquiryRef: string | null; inquiryDate: string; score: number | null; riskGrade: string | null
  hasNegativeRecord: boolean; writtenOffFinances: number; otherLendersInstalmentsAmount: number; otherLenders: IscoreOtherLender[]
  notes: string | null; fileName: string | null; mimeType: string | null; createdBy: string; createdAt: string; isValid: boolean
  /** what it was asked for: LND and the finance number, or none from Customer 360 */
  moduleCode: string | null; referenceText: string | null
}
/** mode: MANUAL, TEST or LIVE (CRM Settings CRM.ISCORE_MODE) */
export type LndIscore = { mode: string; validDays: number; consentGiven: boolean; requiredBeforeCredit: boolean; hasValid: boolean; inquiries: LndIscoreInquiry[] }
export type LndIscoreManual = {
  inquiryDate: string; inquiryRef: string; score: number | null; riskGrade: string; hasNegativeRecord: boolean; writtenOffFinances: number
  otherLendersInstalmentsAmount: number; notes: string
}

/** The customer's iScore box (Customer 360), or a consumer finance's (the finance page): base is where its calls go. */
const base = (where: { clientId?: number; loanId?: number }) =>
  where.loanId ? `/api/lnd/loans/${where.loanId}/iscore` : `/api/crm/clients/${where.clientId}/iscore`

export const iscoreApi = {
  get: (where: { clientId?: number; loanId?: number }) => http.get<LndIscore>(base(where)),
  ask: (where: { clientId?: number; loanId?: number }) => http.post<LndIscoreInquiry>(`${base(where)}/ask`, {}),
  manual: (where: { clientId?: number; loanId?: number }, body: LndIscoreManual, file: File | null) => {
    const form = new FormData()
    form.append('inquiryDate', body.inquiryDate)
    if (body.inquiryRef.trim()) form.append('inquiryRef', body.inquiryRef.trim())
    if (body.score != null && String(body.score) !== '') form.append('score', String(body.score))
    if (body.riskGrade.trim()) form.append('riskGrade', body.riskGrade.trim())
    form.append('hasNegativeRecord', String(body.hasNegativeRecord))
    form.append('writtenOffFinances', String(body.writtenOffFinances || 0))
    form.append('otherLendersInstalmentsAmount', String(body.otherLendersInstalmentsAmount || 0))
    if (body.notes.trim()) form.append('notes', body.notes.trim())
    if (file) form.append('file', file)
    return http.upload<LndIscoreInquiry>(`${base(where)}/manual`, form)
  },
  report: (inquiryId: number) => http.blob(`/api/crm/iscore/${inquiryId}/report`),
}
