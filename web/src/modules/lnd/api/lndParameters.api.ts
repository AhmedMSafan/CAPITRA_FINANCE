import { http } from '@/shared/api/http'

/** A value waiting for a second user's approval. */
export type LndPendingValue = {
  parameterValueId: number
  value: string
  valueLabel: string
  effectiveFromDate: string
  decisionReference: string | null
  reason: string
  requestedBy: string
  requestedAt: string
  canApprove: boolean
  approveBlockedReason: string | null
}

/** One Retail Lending parameter for one licence: the value in force today, the next one if set, and a request if one waits. */
export type LndParameter = {
  code: string
  group: string
  label: string
  help: string
  type: 'BOOL' | 'INT' | 'DECIMAL' | 'CHOICE' | 'TEXT'
  isLegal: boolean
  min: number | null
  max: number | null
  unit: string | null
  suggestedValue: string | null
  suggestedLabel: string | null
  source: string | null
  value: string | null
  valueLabel: string | null
  effectiveFromDate: string | null
  decisionReference: string | null
  approvedBy: string | null
  approvedAt: string | null
  nextValueLabel: string | null
  nextEffectiveFromDate: string | null
  pending: LndPendingValue | null
}

export type LndScope = {
  code: 'CF'
  title: string
  description: string
  icon: string
  pendingCount: number
  /** The go-live check: empty means the licence can lend. */
  problems: string[]
  parameters: LndParameter[]
}

export type LndParameterHistory = {
  parameterValueId: number; code: string; label: string; scopeCode: string; valueLabel: string; effectiveFromDate: string
  decisionReference: string | null; statusCode: 'PENDING' | 'APPROVED' | 'REJECTED' | 'WITHDRAWN'; reason: string
  requestedBy: string; requestedAt: string; decidedBy: string | null; decidedAt: string | null; decisionNotes: string | null
}

export type LndParametersPage = { today: string; canEdit: boolean; canApprove: boolean; scopes: LndScope[]; history: LndParameterHistory[] }

export type LndValueRequest = { value: string; effectiveFromDate: string | null; decisionReference: string | null; reason: string; pickedApprover?: string | null }

const API = '/api/lnd/parameters'

export const lndParametersApi = {
  get: () => http.get<LndParametersPage>(API),
  /** several values changed together, approved as one Inbox task (23 Dec 2026) */
  requestGroup: (scope: string, body: { title: string; values: { code: string; value: string }[]; effectiveFromDate: string | null; decisionReference: string | null; reason: string; pickedApprover: string | null }) =>
    http.post<LndParametersPage>(`${API}/${encodeURIComponent(scope)}/group`, body),
  request: (code: string, scope: string, body: LndValueRequest) =>
    http.post<LndParametersPage>(`${API}/${encodeURIComponent(code)}/${encodeURIComponent(scope)}/request`, body),
  // a value that needs a second user is approved in the Inbox (21 Dec 2026)
  /** the banned goods, for information: the Goods Categories page flags a category that holds one */
  bannedGoods: () => http.get<string[]>(`${API}/banned-goods`),
}
