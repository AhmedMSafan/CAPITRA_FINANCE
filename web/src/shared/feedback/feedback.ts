// App-wide feedback: one centred pop-up for every success, warning and error message, and one animated
// progress screen for long operations. Pages hand their message and busy refs to useFeedback().
import { reactive } from 'vue'
import { tr } from '@/shared/layout/language'

export type PopupKind = 'success' | 'warning' | 'error' | 'question'

/** A question (askConfirm): its two buttons, and the answer's resolver. */
export type PopupAsk = { ok: string; cancel: string; danger: boolean; resolve: (yes: boolean) => void }

export type Popup = { id: number; kind: PopupKind; title: string; message: string; onClose?: () => void; ask?: PopupAsk }

/** A long operation: a title, and the sub-steps the progress screen walks through while it runs. */
export type BusySpec = { title: string; steps?: string[]; kind?: 'excel' | 'calc' | 'save' }

type BusyEntry = BusySpec & { token: number; startedAt: number }

const TITLES: Record<PopupKind, string> = { success: 'Done', warning: 'Please check', error: 'Something went wrong', question: 'Please confirm' }

let nextId = 1

/** Messages of business rules that refused (the API's "Not allowed"): an error pop-up with one of them shows in amber, titled
 *  "Can't do this yet", since nothing broke (Ahmed, 23 Dec 2026: red is only for broken or overdue). */
const ruleMessages = new Set<string>()
export function noteRuleMessage(message: string): void {
  ruleMessages.add(message)
  ruleMessages.add(tr(message))
  if (ruleMessages.size > 200) ruleMessages.delete(ruleMessages.values().next().value as string)
}

export const feedback = reactive({
  popups: [] as Popup[],
  busy: [] as BusyEntry[]
})

export function showPopup(kind: PopupKind, message: string, onClose?: () => void, title?: string): void {
  if (!message) return
  if (kind === 'error' && [...ruleMessages].some((m) => m && message.includes(m))) { kind = 'warning'; title ??= tr("Can't do this yet") }
  // The same message already showing: do not stack a duplicate.
  if (feedback.popups.some(p => p.kind === kind && p.message === message)) return
  feedback.popups.push({ id: nextId++, kind, title: title ?? TITLES[kind], message, onClose })
}

export const showSuccess = (message: string, onClose?: () => void) => showPopup('success', message, onClose)
export const showWarning = (message: string, onClose?: () => void) => showPopup('warning', message, onClose)
export const showError = (message: string, onClose?: () => void) => showPopup('error', message, onClose)

export function closePopup(id: number, yes = false): void {
  const i = feedback.popups.findIndex(p => p.id === id)
  if (i < 0) return
  const [popup] = feedback.popups.splice(i, 1)
  popup?.ask?.resolve(yes)
  popup?.onClose?.()
}

/**
 * Asks the user to confirm, in the CAPITRA pop-up instead of the browser's box (18 Dec 2026). Resolves true for the OK button,
 * false for Cancel, Escape or a click outside. Texts are already translated by the caller.
 */
export function askConfirm(message: string, options: { title?: string; ok?: string; cancel?: string; danger?: boolean } = {}): Promise<boolean> {
  return new Promise(resolve => {
    feedback.popups.push({
      id: nextId++, kind: 'question', title: options.title ?? tr(TITLES.question), message,
      ask: { ok: options.ok ?? tr('OK'), cancel: options.cancel ?? tr('Cancel'), danger: options.danger ?? false, resolve }
    })
  })
}

export function startBusy(spec: BusySpec): number {
  const token = nextId++
  feedback.busy.push({ ...spec, token, startedAt: Date.now() })
  return token
}

export function stopBusy(token: number): void {
  const i = feedback.busy.findIndex(b => b.token === token)
  if (i >= 0) feedback.busy.splice(i, 1)
}
