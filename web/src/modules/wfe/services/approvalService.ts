// The generic approval (Ahmed, 19 Dec 2026): the approval screen, and the approval types of a module's settings.
import { http } from '@/shared/api/http'

export type ApprovalFact = { label: string; value: string }
export type ApprovalDetail = {
  facts: ApprovalFact[]; changes: string[]; linkLabel: string | null; linkRoute: string | null; linkParams: Record<string, string> | null; linkQuery: string | null
}
export type ApprovalScreen = {
  inboxId: number; typeCode: string; typeName: string; moduleCode: string; title: string; entityRef: string; amount: number | null; clientName: string | null
  maker: string; askedAt: string; assignedRole: string | null; assignedUser: string | null; status: string; claimedBy: string | null; claimedAt: string | null
  isMaker: boolean; isClaimedByMe: boolean; isClaimedByOther: boolean; canDecide: boolean; isDocumentNeeded: boolean; outcome: string | null
  decidedBy: string | null; decidedAt: string | null; detail: ApprovalDetail; documentName: string | null
}
/** A change the signed-in user made that still waits for approval (21 Dec 2026): Cancel change shows on its screen. */
export type MyRequest = { inboxId: number; entityId: number; typeCode: string; typeName: string; moduleCode: string; title: string; entityRef: string; with: string; askedAt: string }
export type ApprovalType = {
  typeCode: string; moduleCode: string; name: string; description: string | null; isRequired: boolean; isAlways: boolean; approverRole: string
  isMakerPicks: boolean; isDocumentNeeded: boolean; pendingIsRequired: boolean | null; pendingApproverRole: string | null; pendingIsMakerPicks: boolean | null
  pendingReason: string | null; pendingBy: string | null; pendingAt: string | null; canApprovePending: boolean
}
export type PickableUser = { userId: string; userName: string; fullName: string | null; roles: string[] }

const base = '/api/wfe/approvals'
export const approvalApi = {
  screen: (inboxId: number) => http.get<ApprovalScreen>(`${base}/${inboxId}`),
  /** Cancel change by the user who made it, while it waits; cancelled false when it was already decided (21 Dec 2026) */
  cancel: (typeCode: string, entityId: number) => http.post<{ cancelled: boolean }>(`${base}/cancel`, { typeCode, entityId }),
  mine: () => http.get<MyRequest[]>(`${base}/mine`),
  decide: (inboxId: number, approve: boolean, comment: string | null) => http.post<{ message: string }>(`${base}/${inboxId}/decide`, { approve, comment }),
  claim: (inboxId: number) => http.post<unknown>(`/api/wfe/inbox/${inboxId}/claim`, {}),
  attach: (inboxId: number, file: File) => { const f = new FormData(); f.append('file', file); return http.upload<void>(`${base}/${inboxId}/document`, f) },
  document: (inboxId: number) => http.blob(`${base}/${inboxId}/document`),
  release: (inboxId: number) => http.post<void>(`/api/wfe/inbox/${inboxId}/release`, {}),
  pickable: (typeCode: string) => http.get<PickableUser[]>(`${base}/types/${typeCode}/pickable`),
  types: (module: string) => http.get<ApprovalType[]>(`${base}/types?module=${encodeURIComponent(module)}`),
  roles: () => http.get<string[]>(`${base}/roles`),
  changeType: (typeCode: string, body: { isRequired: boolean; approverRole: string; isMakerPicks: boolean; reason: string | null }) => http.post<void>(`${base}/types/${typeCode}`, body),
  decideType: (typeCode: string, approve: boolean) => http.post<void>(`${base}/types/${typeCode}/${approve ? 'approve' : 'reject'}`, {}),
}

/** A role shown in words (22 Dec 2026): a code such as TREASURY_OFFICER reads "Treasury officer"; a role named in words stays as it is. */
export function roleName(role: string | null | undefined): string {
  if (!role) return ''
  if (!/^[A-Z0-9_]+$/.test(role)) return role
  const words = role.toLowerCase().replace(/_/g, ' ')
  return words.charAt(0).toUpperCase() + words.slice(1)
}
