<template>
  <!-- Consumer Finance › Line parameters (Ahmed, 15 Dec 2026, Preview 6b): one page opened straight from the business line, the lending
       parameters (by effective date) and the consumer finance settings together, in four sections each with its own colour and icon.
       A lending parameter waits for another user's approval; a setting changes at once (19 Dec 2026). -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'adm-home' }">{{ tr('Administration') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'adm-products' }">{{ tr('Business Lines') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'adm-products-line', params: { line: 'CONSUMER_FINANCE' } }">{{ tr('Consumer Finance') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr('Line parameters') }}</b>
        </nav>
        <h1>{{ tr('Consumer Finance') }} · {{ tr('Line parameters') }}</h1>
      </div>
      <div class="fx-actions">
        <button type="button" class="fx-btn" @click="historyOpen = true"><span class="fa fa-history lpx-navy" aria-hidden="true"></span>{{ tr('History') }}</button>
        <RouterLink :to="{ name: 'adm-products-line', params: { line: 'CONSUMER_FINANCE' } }" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back') }}</RouterLink>
      </div>
    </div>

    <p class="lpx-note"><span class="fa fa-shield" aria-hidden="true"></span>{{ tr('A setting changes at once; a lending parameter goes to the Inbox when its approval is on (Consumer finance settings › Approvals).') }}</p>

    <div v-if="loading && !ready" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading parameters...') }}</div>
    <div v-else class="lpx-grid">
      <section v-for="sec in SECTIONS" :key="sec.title" class="lpx-card" :class="sec.tone">
        <header class="lpx-ch"><span class="lpx-ic fa" :class="sec.icon" aria-hidden="true"></span><h2>{{ tr(sec.title) }}</h2><small>{{ tr(sec.sub) }}</small></header>
        <article v-for="r in sec.rows" :key="r.key" class="lpx-row" :class="{ 'lpx-row--list': r.list }">
          <div class="lpx-text">
            <!-- the explanation, the source and the date in force are behind the ? (21 Dec 2026) -->
            <b><span class="fa lpx-ri" :class="r.icon" aria-hidden="true"></span>{{ tr(r.label) }}<span v-if="r.legal" class="lpx-fra">{{ tr('FRA rule') }}</span>
              <HelpTip :title="tr(r.label)">
                <p v-if="r.help">{{ tr(r.help) }}</p>
                <p v-if="sourceOf(r)"><b>{{ tr('Source') }}:</b> {{ tr(sourceOf(r)!) }}</p>
                <p v-if="since(r)"><b>{{ tr('In force from') }}:</b> {{ formatDate(since(r)) }}</p>
              </HelpTip></b>
          </div>
          <div class="lpx-val">
            <span v-if="r.list" class="lpx-chips"><span v-for="w in words(r.codes[0]!)" :key="w" class="lpx-chip">{{ w }}</span></span>
            <template v-else-if="r.codes.length > 1">
              <span class="lpx-scale">
                <span v-for="(c, i) in r.codes" :key="c" :class="`s${i}`">{{ short(c) }}</span>
              </span>
            </template>
            <span v-else class="lpx-v" :class="yesNo(r)">{{ label(r.codes[0]!) }}</span>
          </div>
          <button v-if="canEdit && !pendingOf(r).length" type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="openChange(r)">
            {{ tr(r.kind === 'S' ? 'Change' : 'New value') }}</button>
          <span v-else class="lpx-gap"></span>
          <div v-if="pendingOf(r).length" class="lpx-pend">
            <span class="fa fa-clock-o" aria-hidden="true"></span>
            <div class="lpx-pend-t">
              <b>{{ tr('Waiting for approval:') }} {{ pendingText(r) }}</b>
              <small>{{ pendingBy(r) }}</small>
            </div>
            <span class="lpx-why">{{ tr(blockedWhy(r)) }}</span>
            <button v-if="recallOf(r)" type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="recall(recallOf(r)!)"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Recall') }}</button>
          </div>
        </article>
      </section>
    </div>

    <!-- change / new value -->
    <Crm360Dialog v-model:visible="changing" :title="tr(current?.kind === 'S' ? 'Change' : 'New Value')" :subtitle="current ? tr(current.label) : ''" icon="fa-sliders" :busy="busy" :width="620">
      <template v-if="current">
        <p v-if="current.kind === 'P'" class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span><span>{{ tr('When Consumer finance settings › Approvals ask for it, the change goes to the Inbox for another user.') }}</span></p>
        <div class="c3-grid c3-grid--2">
          <label v-for="(c, i) in current.codes" :key="c" class="fc-field" :class="[bad('value'), { 'c3-wide': current.list }]">
            <span>{{ current.codes.length > 1 ? `${tr(current.part ?? 'Value')} ${i + 1}` : tr('Value') }}<template v-if="unit(c)"> ({{ tr(unit(c)!) }})</template><b> *</b></span>
            <select v-if="type(c) === 'BOOL'" v-model="form.values[i]" class="fx-select"><option value="true">{{ tr('Yes') }}</option><option value="false">{{ tr('No') }}</option></select>
            <select v-else-if="type(c) === 'CHOICE'" v-model="form.values[i]" class="fx-select"><option v-for="o in set(c)?.choices ?? []" :key="o.value" :value="o.value">{{ tr(o.label) }}</option></select>
            <!-- a list (the banned goods): add and remove items -->
            <span v-else-if="type(c) === 'TEXT'" class="lpx-ed">
              <span class="lpx-chips"><span v-for="(w, j) in listItems" :key="w" class="lpx-chip">{{ w }}<button type="button" :aria-label="tr('Remove')" @click="listItems.splice(j, 1)"><span class="fa fa-times" aria-hidden="true"></span></button></span></span>
              <span class="lpx-add"><input v-model="newItem" class="fx-search" maxlength="60" :placeholder="tr('New item')" @keydown.enter.prevent="addItem"><button type="button" class="fx-btn fx-btn--sm" @click="addItem"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Add item') }}</button></span>
            </span>
            <input v-else v-model="form.values[i]" class="fx-search" inputmode="decimal">
          </label>
          <template v-if="current.kind === 'P'">
            <label class="fc-field" :class="bad('effectiveFromDate')"><span>{{ tr('In force from') }}<b> *</b></span><input v-model="form.from" type="date" class="fx-search" :min="today"></label>
            <label class="fc-field" :class="bad('decisionReference')"><span>{{ tr('FRA decision or policy') }}<b v-if="current.legal"> *</b></span><input v-model="form.ref" class="fx-search" maxlength="200"></label>
          </template>
          <label v-if="current.kind === 'P'" class="fc-field c3-wide" :class="bad('reason')"><span>{{ tr('Reason') }}<b> *</b></span><input v-model="form.reason" class="fx-search" maxlength="1000"></label>
          <ApproverPick v-if="current.kind === 'P'" v-model="form.approver" type-code="LND_PARAMETER_CHANGE" class="c3-wide" />
        </div>
      </template>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="changing = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="save"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : (current?.kind === 'S' ? 'fa-check' : 'fa-paper-plane')" aria-hidden="true"></span>{{ tr('Save') }}</button>
      </template>
    </Crm360Dialog>

    <!-- history: both kinds of change, newest first -->
    <Crm360Dialog v-model:visible="historyOpen" :title="tr('History')" :subtitle="tr('Consumer Finance') + ' · ' + tr('Line parameters')" icon="fa-history" :width="980">
      <div class="fx-table-wrap">
        <table class="fx-table">
          <thead><tr><th>{{ tr('When') }}</th><th>{{ tr('Parameter') }}</th><th>{{ tr('Value') }}</th><th>{{ tr('Status') }}</th><th>{{ tr('By') }}</th><th>{{ tr('Notes') }}</th></tr></thead>
          <tbody>
            <tr v-for="h in history" :key="h.key"><td>{{ formatDateTime(h.at) }}</td><td>{{ tr(h.label) }}</td><td>{{ h.value }}</td><td>{{ tr(h.status) }}</td><td>{{ h.by }}</td><td>{{ h.notes }}</td></tr>
          </tbody>
        </table>
        <div v-if="!history.length" class="fx-empty"><span class="fa fa-history" aria-hidden="true"></span>{{ tr('No changes yet.') }}</div>
      </div>
    </Crm360Dialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { computed, onMounted, reactive, ref } from 'vue'
import { ApiError } from '@/shared/api/http'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate, formatDateTime } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import ApproverPick from '@/modules/wfe/components/ApproverPick.vue'
import HelpTip from '@/shared/components/HelpTip.vue'
import { recallRequest } from '@/modules/wfe/recall'
import { lndParametersApi, type LndParameter, type LndParametersPage } from '@/modules/lnd/api/lndParameters.api'
import { moduleSettingsApi, type ModuleSetting, type ModuleSettingsPage } from '../api/moduleSettings.api'

/** A row: one module setting (S), or one or more lending parameters of the CF licence (P) changed together. */
type Row = { key: string; kind: 'S' | 'P'; codes: string[]; label: string; help: string; icon: string; legal?: boolean; part?: string; list?: boolean }
const S = (code: string, label: string, help: string, icon: string): Row => ({ key: code, kind: 'S', codes: [code], label, help, icon })
const P = (codes: string[], label: string, help: string, icon: string, legal = false, part?: string): Row =>
  ({ key: codes.join('|'), kind: 'P', codes, label, help, icon, legal, part })

const SECTIONS: { title: string; sub: string; icon: string; tone: string; rows: Row[] }[] = [
  { title: 'Eligibility', sub: 'who may take a finance', icon: 'fa-user', tone: 't-green', rows: [
    S('LND.CF_MIN_AGE', 'Minimum age', 'Younger than this today cannot take a finance.', 'fa-birthday-cake'),
    S('LND.CF_MAX_AGE_AT_END', 'Maximum age at the last instalment', 'Older than this on the last due date cannot take a finance.', 'fa-hourglass-end'),
    S('LND.CF_BLOCK_OVERDUE', 'No new finance while one is overdue', 'A customer with an overdue instalment cannot start a new finance.', 'fa-ban'),
    P(['LND.MAX_INSTALMENT_INCOME_PCT'], 'Maximum DBR', 'Debt burden ratio: all instalments with the new one, as a share of verified monthly income.', 'fa-balance-scale', true),
    S('LND.DBR_OVER_LIMIT', 'When DBR is over the limit', 'New Finance and Credit approval: stop, or warn and continue (the warning goes to the finance\'s history).', 'fa-hand-paper-o'),
    S('LND.INCOME_VERIFY_MONTHS', 'Verify the income again after', 'New Finance warns when the customer\'s income was verified longer ago than this.', 'fa-calendar-check-o')
  ] },
  { title: 'Controls', sub: 'approvals and checks', icon: 'fa-lock', tone: 't-navy', rows: [
    S('LND.CF_SEGREGATION', 'The person who entered a finance cannot approve or pay it', 'Segregation of duties for Credit approval and Supplier payment.', 'fa-user-times'),
    S('LND.CF_DOWN_PAYMENT_PROOF', 'Down payment taken by the supplier needs its receipt', 'Delivery needs the receipt before the finance is booked.', 'fa-file-text-o'),
    S('LND.CF_WAIT_FOR_CLAIM', 'Wait for the claim before the schedule', 'Yes: the workflow stops until the claim (charges, insurance, down payment) is paid.', 'fa-flag-o'),
    S('LND.CF_DEFAULT_SOURCE', 'Default source of funds', 'What the supplier payment starts with: a bank limit or our own funds. The user can change it on each payment.', 'fa-university')
  ] },
  // early payment and what can be financed (21 Dec 2026, Preview 61, A1-A3): FRA rules, each with its switch
  { title: 'Early payment', sub: 'pay off and pay and reschedule', icon: 'fa-fast-forward', tone: 't-navy', rows: [
    P(['LND.EARLY_PAY_CHECK'], 'Check the early payment rules', 'Yes: Pay off and Pay and reschedule are stopped before the instalment below, or until the written notice days have passed.', 'fa-toggle-on', true),
    P(['LND.EARLY_PAY_FROM_INSTALMENT'], 'Early payment allowed from instalment', 'Paying early is allowed once the finance has reached this instalment.', 'fa-list-ol', true),
    P(['LND.EARLY_PAY_NOTICE_DAYS'], 'Written notice before paying', 'The notice is recorded on the finance (Payments); paying early is allowed this many days after it. 0: no notice.', 'fa-envelope-o', true),
    P(['LND.EARLY_PAY_MAX_FEE_PCT'], 'Maximum early payment fee', 'A product\'s prepayment and early settlement fees cannot be above this.', 'fa-percent', true)
  ] },
  { title: 'What can be financed', sub: 'term and goods', icon: 'fa-ban', tone: 't-amber', rows: [
    P(['LND.MIN_TERM_CHECK'], 'Check the minimum term', 'Yes: New Finance and Credit approval stop a shorter term.', 'fa-toggle-on', true),
    P(['LND.MIN_TERM_MONTHS'], 'Minimum term', 'A consumer finance is at least this many months.', 'fa-calendar', true),
    { ...P(['LND.BANNED_GOODS'], 'Banned goods', 'For information: what can be financed is the Consumer Finance Goods Categories list. A category whose name holds one of these words is flagged there.', 'fa-diamond', true), list: true }
  ] },
  { title: 'Delinquency', sub: 'days late', icon: 'fa-clock-o', tone: 't-amber', rows: [
    P(['LND.NON_ACCRUAL_DAYS'], 'Stop accruing interest after', 'Days late before interest goes to suspense (non-accrual).', 'fa-pause-circle'),
    P(['LND.WRITE_OFF_DAYS'], 'Propose write-off after', 'Days late before the finance is proposed for write-off.', 'fa-eraser'),
    P(['LND.BUCKET_1_MAX_DAYS', 'LND.BUCKET_2_MAX_DAYS', 'LND.BUCKET_3_MAX_DAYS', 'LND.BUCKET_4_MAX_DAYS'], 'Buckets end at',
      'Used by the Finance summary and provisions; bucket 5 is everything later.', 'fa-bars', true, 'Bucket')
  ] },
  { title: 'Provisions', sub: 'by bucket', icon: 'fa-percent', tone: 't-brown', rows: [
    P(['LND.PROVISION_BUCKET_1_PCT', 'LND.PROVISION_BUCKET_2_PCT', 'LND.PROVISION_BUCKET_3_PCT', 'LND.PROVISION_BUCKET_4_PCT', 'LND.PROVISION_BUCKET_5_PCT'],
      'Provision rate by bucket', 'Bucket 1 · 2 · 3 · 4 · 5.', 'fa-pie-chart', true, 'Bucket')
  ] },
]

const params = ref<LndParametersPage | null>(null)
const settings = ref<ModuleSettingsPage | null>(null)
const loading = ref(false)
const busy = ref(false)
const ready = computed(() => !!params.value && !!settings.value)
const today = computed(() => params.value?.today ?? '')
const canEdit = computed(() => !!params.value?.canEdit)

const cf = computed(() => params.value?.scopes.find((s) => s.code === 'CF')?.parameters ?? [])
const lnd = computed(() => settings.value?.modules.find((m) => m.code === 'LND')?.settings ?? [])
const par = (c: string): LndParameter | undefined => cf.value.find((p) => p.code === c)
/** The law or decree behind a parameter row (21 Dec 2026), shown behind a "?". */
const sourceOf = (r: Row) => (r.kind === 'P' ? par(r.codes[0]!)?.source ?? null : null)
const set = (c: string): ModuleSetting | undefined => lnd.value.find((s) => s.code === c)

const unit = (c: string) => (par(c) ?? set(c))?.unit ?? null
const type = (c: string) => (par(c) ?? set(c))?.type ?? 'INT'
function fmt(c: string, v: string | null | undefined): string {
  if (v == null || v === '') return '—'
  if (type(c) === 'BOOL') return tr(v === 'true' ? 'Yes' : 'No')
  if (type(c) === 'CHOICE') return tr(set(c)?.choices.find((o) => o.value === v)?.label ?? v)
  const u = unit(c)
  if (u === '%') return `${v}%`
  if (u && /day/.test(u)) return `${v} ${tr('days')}`
  return u ? `${v} ${tr(u)}` : v
}
const raw = (c: string) => (par(c)?.value ?? set(c)?.value ?? null)
const label = (c: string) => fmt(c, raw(c))
const short = (c: string) => (raw(c) == null ? '—' : unit(c) === '%' ? `${raw(c)}%` : String(raw(c)))
const yesNo = (r: Row) => (type(r.codes[0]!) === 'BOOL' ? (raw(r.codes[0]!) === 'true' ? 'yes' : 'no') : '')
const since = (r: Row) => (r.kind === 'P' ? par(r.codes[0]!)?.effectiveFromDate ?? null : null)

// ---- what waits for approval
type Pend = { code: string; value: string; by: string; at: string; canApprove: boolean; why: string | null; id: number | null; recall?: number | null }
function pendingOf(r: Row): Pend[] {
  const out: Pend[] = []
  for (const c of r.codes) {
    const p = par(c)
    if (p?.pending) out.push({ code: c, value: p.pending.value, by: p.pending.requestedBy, at: p.pending.requestedAt, canApprove: p.pending.canApprove,
      why: p.pending.approveBlockedReason, id: p.pending.parameterValueId, recall: p.pending.recallInboxId })
    const s = set(c)
    if (s?.pendingValue != null) out.push({ code: c, value: s.pendingValue, by: s.requestedBy ?? '', at: s.requestedAt ?? '', canApprove: s.canApprove,
      why: s.approveBlockedReason, id: null })
  }
  return out
}
const pendingText = (r: Row) => pendingOf(r).map((p) => fmt(p.code, p.value)).join(' · ')
const pendingBy = (r: Row) => { const p = pendingOf(r)[0]; return p ? `${p.by} · ${formatDateTime(p.at)}` : '' }
const recallOf = (r: Row) => pendingOf(r).find((p) => p.recall)?.recall ?? null
const blockedWhy = (r: Row) => pendingOf(r).find((p) => !p.canApprove)?.why ?? ''

// ---- history: both sources
const history = computed(() => {
  const codes = new Set(SECTIONS.flatMap((s) => s.rows.flatMap((r) => r.codes)))
  const a = (params.value?.history ?? []).filter((h) => h.scopeCode === 'CF' && codes.has(h.code)).map((h) => ({
    key: `p${h.parameterValueId}`, at: h.decidedAt ?? h.requestedAt, label: h.label, value: `${h.valueLabel} · ${tr('from')} ${formatDate(h.effectiveFromDate)}`,
    status: { PENDING: 'Waiting', APPROVED: 'Approved', REJECTED: 'Rejected', WITHDRAWN: 'Withdrawn' }[h.statusCode], by: h.decidedBy ?? h.requestedBy,
    notes: h.decisionNotes ?? h.reason }))
  const b = (settings.value?.history ?? []).filter((h) => codes.has(h.code)).map((h) => ({
    key: `s${h.historyId}`, at: h.at, label: h.label, value: `${h.oldValue ?? '—'} → ${h.newValue ?? '—'}`,
    status: { CHANGE: 'Changed', REQUEST: 'Asked', APPROVE: 'Approved', REJECT: 'Rejected', CANCEL: 'Withdrawn' }[h.actionCode], by: h.by, notes: h.notes ?? '' }))
  return [...a, ...b].sort((x, y) => (y.at ?? '').localeCompare(x.at ?? ''))
})

// ---- dialogs
const changing = ref(false)
const historyOpen = ref(false)
const current = ref<Row | null>(null)
const form = reactive({ values: [] as string[], from: '', ref: '', reason: '', approver: null as string | null })
const errors = ref<Record<string, string[]>>({})
const bad = (f: string) => ({ 'c3-bad': !!errors.value[f] })

// the banned goods list, edited as items (21 Dec 2026)
const words = (c: string) => (raw(c) ?? '').split(',').map((w) => w.trim()).filter(Boolean)
const listItems = ref<string[]>([])
const newItem = ref('')
function addItem() {
  const w = newItem.value.trim()
  if (w && !listItems.value.some((x) => x.toLowerCase() === w.toLowerCase())) listItems.value.push(w)
  newItem.value = ''
}

function openChange(r: Row) {
  current.value = r
  form.values = r.codes.map((c) => raw(c) ?? (type(c) === 'BOOL' ? 'true' : ''))
  listItems.value = r.list ? words(r.codes[0]!) : []
  newItem.value = ''
  form.from = today.value
  form.ref = ''
  form.reason = ''
  form.approver = null
  errors.value = {}
  changing.value = true
}

async function run(action: () => Promise<void>, done: string | (() => string), close: () => void) {
  busy.value = true
  try {
    await action()
    close()
    showSuccess(tr(typeof done === 'string' ? done : done()))
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) {
      errors.value = err.problem.errors
      showError(Object.values(err.problem.errors).flat().map((m) => tr(m)).join('\n'))
    } else showError(err instanceof Error ? err.message : String(err))
    await load()
  } finally {
    busy.value = false
  }
}

const save = () => run(async () => {
  const r = current.value!
  for (const [i, c] of r.codes.entries()) {
    const v = r.list ? listItems.value.join(', ') : String(form.values[i] ?? '').trim()
    if (v === (raw(c) ?? '') && r.codes.length > 1) continue // a bucket left as it is
    if (r.kind === 'S') settings.value = await moduleSettingsApi.request(c, v, null)
    else params.value = await lndParametersApi.request(c, 'CF', { value: v, effectiveFromDate: form.from || null, decisionReference: form.ref.trim() || null, reason: form.reason, pickedApprover: form.approver })
  }
}, () => (current.value?.kind === 'S' ? 'Saved. The new value is in force.'
  : current.value && pendingOf(current.value).length ? 'Sent for approval: it waits in the Inbox.' : 'Saved. The new value is in force from its date.'), () => (changing.value = false))


// the user who asked recalls it while it waits (21 Dec 2026)
async function recall(inboxId: number) {
  busy.value = true
  try { if (await recallRequest(inboxId)) await load() } finally { busy.value = false }
}
async function load() {
  loading.value = true
  try {
    const [p, s] = await Promise.all([lndParametersApi.get(), moduleSettingsApi.get()])
    params.value = p
    settings.value = s
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}
onMounted(load)
</script>

<style scoped>
@import '@/modules/crm/components/crm360.css';
.lpx-navy { color: #2b4c7e; }
.lpx-note { display: flex; gap: 10px; align-items: center; margin: 0 0 14px; padding: 10px 14px; border-radius: 10px; background: #eef2f8; border: 1px solid #cdd8ea; color: #10223a; font-size: 13.5px; }
.lpx-note .fa { color: #2b4c7e; }
.lpx-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 16px; align-items: start; }
.lpx-card { --c: #0f6e6e; --bg: #eef7f6; --bd: #c6e3df; background: #fff; border: 1px solid #e1e7ec; border-top: 4px solid var(--c); border-radius: 12px; overflow: hidden; }
.lpx-card.t-navy { --c: #2b4c7e; --bg: #eef2f8; --bd: #cdd8ea; }
.lpx-card.t-amber { --c: #c27a12; --bg: #fdf6ea; --bd: #efdcb7; }
.lpx-card.t-brown { --c: #9a5b13; --bg: #faf3ea; --bd: #e8d6bd; }
.lpx-ch { display: flex; align-items: center; gap: 10px; padding: 11px 16px; background: var(--bg); border-bottom: 1px solid #e9eef2; }
.lpx-ch h2 { margin: 0; font-size: 16px; color: #10223a; }
.lpx-ch small { margin-inline-start: auto; font-size: 12px; color: #2b3d4f; }
.lpx-ic { width: 32px; height: 32px; border-radius: 9px; background: var(--c); color: #fff; display: grid; place-items: center; font-size: 15px; }
.lpx-row { display: grid; grid-template-columns: minmax(0, 1fr) auto auto; gap: 8px 12px; align-items: center; padding: 11px 16px; border-bottom: 1px solid #eef2f4; }
.lpx-row:last-child { border-bottom: 0; }
.lpx-text b { display: block; font-size: 14px; color: #10223a; }
.lpx-row--list { grid-template-columns: minmax(0, 1fr) auto; }
.lpx-row--list .lpx-val { grid-column: 1 / -1; grid-row: 2; justify-content: flex-start; }
.lpx-row--list > .fx-btn, .lpx-row--list > .lpx-gap { grid-column: 2; grid-row: 1; }
.lpx-chips { display: flex; flex-wrap: wrap; gap: 6px; }
.lpx-chip { display: inline-flex; align-items: center; gap: 6px; padding: 3px 10px; border-radius: 999px; background: #f7f9fb; border: 1px solid #9fb0c3; color: #10223a; font-size: 13px; }
.lpx-chip button { border: 0; background: none; color: #5b6b7b; cursor: pointer; padding: 0; }
.lpx-chip button:hover { color: #c0392b; }
.lpx-ed { display: flex; flex-direction: column; gap: 10px; }
.lpx-add { display: flex; gap: 8px; }
.lpx-add .fx-search { flex: 1; }
.lpx-ri { color: var(--c); width: 18px; text-align: center; margin-inline-end: 6px; }
.lpx-fra { margin-inline-start: 6px; padding: 1px 6px; border-radius: 4px; background: #eef2f8; border: 1px solid #cdd8ea; color: #2b4c7e; font-size: 10.5px; font-weight: 800; vertical-align: 2px; }
.lpx-v { font-weight: 800; font-size: 13px; padding: 5px 11px; border-radius: 999px; background: var(--bg); border: 1px solid var(--bd); color: #10223a; white-space: nowrap; }
.lpx-v.yes { background: #e1f0f0; border-color: #9ccaca; color: #0f6e6e; }
.lpx-v.no { background: #eef1f4; border-color: #cfd8e3; color: #5b6b7b; }
.lpx-scale { display: flex; gap: 5px; }
.lpx-scale span { font-weight: 800; font-size: 12px; padding: 4px 9px; border-radius: 7px; color: #fff; }
.lpx-scale .s0 { background: #e8c98f; color: #4a2f06; }
.lpx-scale .s1 { background: #d9a650; }
.lpx-scale .s2 { background: #c27a12; }
.lpx-scale .s3 { background: #9a5b13; }
.lpx-scale .s4 { background: #6b3d0c; }
.lpx-gap { width: 0; }
.lpx-pend { grid-column: 1 / -1; display: flex; align-items: center; gap: 10px; flex-wrap: wrap; padding: 9px 12px; border-radius: 8px; background: #fdf6ea; border: 1px solid #efdcb7; font-size: 13px; }
.lpx-pend > .fa { color: #c27a12; }
.lpx-pend-t { flex: 1; min-width: 200px; display: flex; flex-direction: column; gap: 2px; }
.lpx-pend-t small, .lpx-why { color: #2b3d4f; }
.c3-grid--2 { grid-template-columns: repeat(2, minmax(0, 1fr)); }
@media (max-width: 1000px) {
  .lpx-grid { grid-template-columns: 1fr; }
}
</style>
