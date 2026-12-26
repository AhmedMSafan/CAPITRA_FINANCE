// GL > Journal sources (api/gl/journal-sources, agreed with Ahmed 11 Dec 2026): where each GL entry comes from and whether it posts at once
// or waits for approval.
import { http } from '@/shared/api/http'

export type GlJournalSourceForm = {
  sourceCode: string; sourceNameEn: string; sourceNameAr: string | null; sourceGroupCode: string; description: string | null; isSystemSource: boolean
  isManualAllowed: boolean; isImportAllowed: boolean; isApprovalRequired: boolean; isAutoPostAllowed: boolean; isReversalAllowed: boolean
  isDuplicateCheck: boolean; isActive: boolean
}
export type GlJournalSource = GlJournalSourceForm & { sourceId: number }

const base = '/api/gl/journal-sources'

export const glSourcesApi = {
  list: () => http.get<GlJournalSource[]>(base),
  save: (id: number | null, body: GlJournalSourceForm) => (id ? http.put<number>(`${base}/${id}`, body) : http.post<number>(base, body))
}

/** How a source's entries post, in words: POST (at once), WAIT (approval), HOLD (approved, posted by hand) or MANUAL (typed by users). */
export function postingKind(s: Pick<GlJournalSource, 'sourceCode' | 'isApprovalRequired' | 'isAutoPostAllowed'>): 'POST' | 'WAIT' | 'HOLD' | 'MANUAL' {
  if (s.sourceCode === 'MANUAL') return 'MANUAL'
  if (s.isApprovalRequired) return 'WAIT'
  return s.isAutoPostAllowed ? 'POST' : 'HOLD'
}
