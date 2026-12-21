// The user who asked recalls a request still waiting in the Inbox (Ahmed, 21 Dec 2026): asks first, then reports.
import { askConfirm, showError, showSuccess } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { approvalApi } from './services/approvalService'

export async function recallRequest(inboxId: number): Promise<boolean> {
  if (!await askConfirm(tr('Recall this request? It is taken out of the Inbox and nothing changes.'), { ok: tr('Recall') })) return false
  try {
    showSuccess(tr((await approvalApi.recall(inboxId)).message))
    return true
  } catch (e) { showError(e instanceof Error ? e.message : String(e)); return false }
}
