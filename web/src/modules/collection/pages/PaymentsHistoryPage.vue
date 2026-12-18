<template>
  <!-- Customer Payments History (agreed with Ahmed, 13 Dec 2026, hist-preview): every payment of a due by every customer, newest first,
       read only. One row per payment (one GL entry), with each payment source it used. Filter by customer, dates and a reference. -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-history"></span></span>
        <div><h1>{{ tr('Customer Payments History') }}</h1></div>
      </div>
      <RouterLink class="fx-btn" to="/collection-repayments"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Collection and Repayments') }}</RouterLink>
    </div>

    <section class="fx-card ph-bar">
      <label class="ph-f ph-cust"><small>{{ tr('Customer') }}</small>
        <select v-model="clientId" class="fx-select">
          <option :value="null">{{ tr('All customers') }}</option>
          <option v-for="c in customers" :key="c.id" :value="c.id">{{ c.label }}</option>
        </select></label>
      <label class="ph-f ph-date"><small>{{ tr('From') }}</small><input v-model="fromDate" class="fx-search" type="date" @change="load"></label>
      <label class="ph-f ph-date"><small>{{ tr('To') }}</small><input v-model="toDate" class="fx-search" type="date" @change="load"></label>
      <label class="ph-f ph-q"><small>{{ tr('Search') }}</small>
        <input v-model="query" class="fx-search" type="search" :placeholder="tr('Due or source reference')"></label>
    </section>

    <section class="fx-card">
      <div class="fx-table-wrap">
        <table class="fx-table">
          <thead>
            <tr><th>{{ tr('Date') }}</th><th>{{ tr('Customer') }}</th><th>{{ tr('Due') }}</th><th>{{ tr('Paid from') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th>{{ tr('GL') }}</th><th>{{ tr('Status') }}</th><th></th></tr>
          </thead>
          <tbody>
            <tr v-for="(r, i) in shown" :key="r.kind + r.dueId + (r.glTranSetId ?? i)">
              <td class="ph-nw">{{ formatDate(r.paymentDate) }}</td>
              <td><b>{{ r.clientName ?? r.clientId }}</b><div v-if="r.clientNumber" class="ph-sub">{{ r.clientNumber }}</div></td>
              <td><span class="ph-type" :class="'t-' + r.kind.toLowerCase()"><span class="fa" :class="WHAT[r.paidWhat ?? '']?.[1] ?? 'fa-flag-o'" aria-hidden="true"></span> {{ tr(WHAT[r.paidWhat ?? '']?.[0] ?? TYPES[r.kind] ?? r.kind) }}</span>
                <div><b>{{ r.dueReference }}</b></div></td>
              <td><div v-for="(p, j) in r.paidFrom" :key="j" :class="{ 'ph-sub': j > 0 }">{{ p.source }} · {{ formatAmount(p.amount) }}</div></td>
              <td class="fx-r"><b>{{ formatAmount(r.amount) }}</b><div v-if="r.isPart" class="ph-sub">{{ tr('part') }}</div></td>
              <td class="ph-gl">{{ r.glTranSetId ?? '—' }}</td>
              <!-- reversal (15 Dec 2026, Preview 7): asked by one user, approved by another -->
              <td>
                <span v-if="r.reversalStatus === 'APPROVED'" class="ph-st rev">{{ tr('Reversed') }}</span>
                <span v-else-if="r.reversalStatus === 'PENDING'" class="ph-st wait">{{ tr('Reversal waiting') }}<small>{{ tr('by') }} {{ r.reversalBy }}</small></span>
                <span v-else class="ph-st ok">{{ tr('Posted') }}</span>
              </td>
              <td class="ph-act">
                <template v-if="canEdit && r.reversalStatus === 'PENDING' && r.reversalId">
                  <template v-if="!mine(r)">
                    <button type="button" class="fx-btn fx-btn--sm fx-btn--teal" :disabled="busy" @click="decide(r, 'approve')"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Approve') }}</button>
                    <button type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="decide(r, 'reject')"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Reject') }}</button>
                  </template>
                  <button v-else type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="withdraw(r)"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Withdraw') }}</button>
                </template>
                <button v-else-if="canEdit && !r.reversalStatus && r.glTranSetId && (r.kind === 'FIN' || r.kind === 'CF' || r.kind === 'CHQ')" type="button" class="fx-btn fx-btn--sm ph-rev"
                        :disabled="busy" @click="openReverse(r)"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Reverse') }}</button>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
      <div v-else-if="!shown.length" class="fx-empty"><span class="fa fa-history" aria-hidden="true"></span>{{ tr('No data found') }}</div>
      <div v-else class="ph-foot"><span>{{ shown.length }} {{ tr(shown.length === 1 ? 'payment' : 'payments') }}</span><span>{{ formatAmount(total) }}</span></div>
    </section>

    <!-- Reverse: what will be undone, the reason, then Ask for approval -->
    <Crm360Dialog v-model:visible="reversing" :title="tr('Reverse payment')" :subtitle="pv ? `${formatAmount(pv.amount)} · ${pv.dueReference}` : ''" icon="fa-undo" :busy="busy" :width="900">
      <div v-if="pv" class="ph-dlg">
        <section class="ph-box red">
          <h3><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('What will be undone') }} · {{ tr(pv.what) }}</h3>
          <div v-for="s in pv.steps" :key="s.code" class="ph-step"><span class="fa" :class="STEP_ICON[s.code] ?? 'fa-circle'" aria-hidden="true"></span>
            <div><b>{{ tr(s.title) }}</b><span>{{ s.detail }}</span></div></div>
          <p v-if="pv.blocked" class="ph-warn bad"><span class="fa fa-ban" aria-hidden="true"></span>{{ tr(pv.blocked) }}</p>
          <p v-else class="ph-warn"><span class="fa fa-exclamation-triangle" aria-hidden="true"></span>{{ tr('Only the latest payment of a finance can be reversed. Interest and late fees from end of day are worked out again from tonight.') }}</p>
        </section>
        <section class="ph-box navy">
          <h3><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Reason and approval') }}</h3>
          <label class="fc-field ph-pad"><span>{{ tr('Reason') }}<b> *</b></span><input v-model="reason" class="fx-search" maxlength="1000" :disabled="!!pv.blocked"></label>
          <div class="ph-line"><span>{{ tr('Asked by') }}</span><b>{{ me || '—' }}</b></div>
          <div class="ph-line"><span>{{ tr('Approved by') }}</span><b>{{ tr('another user') }}</b></div>
        </section>
      </div>
      <div v-else class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="reversing = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn ph-ask" :disabled="busy || !pv || !!pv.blocked || !reason.trim()" @click="ask">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-paper-plane'" aria-hidden="true"></span>{{ tr('Ask for approval') }}</button>
      </template>
    </Crm360Dialog>

    <!-- approve / reject: the second user -->
    <Crm360Dialog v-model:visible="deciding" :title="tr(decision === 'approve' ? 'Approve reversal' : 'Reject reversal')" :subtitle="current ? `${formatAmount(current.amount)} · ${current.dueReference}` : ''"
                  :icon="decision === 'approve' ? 'fa-check-circle' : 'fa-times-circle'" :busy="busy" :width="560">
      <p v-if="decision === 'approve'" class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span><span>{{ tr('Approving reverses the payment now: the money goes back to the payment sources and the GL entry is reversed.') }}</span></p>
      <label class="fc-field"><span>{{ tr(decision === 'approve' ? 'Notes' : 'Reason') }}<b v-if="decision === 'reject'"> *</b></span><input v-model="notes" class="fx-search" maxlength="1000"></label>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="deciding = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn" :class="decision === 'approve' ? 'fx-btn--teal' : 'fx-btn--primary'" :disabled="busy || (decision === 'reject' && !notes.trim())" @click="confirmDecision">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : decision === 'approve' ? 'fa-check' : 'fa-times'" aria-hidden="true"></span>{{ tr(decision === 'approve' ? 'Approve' : 'Reject') }}</button>
      </template>
    </Crm360Dialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import './collection.css'
import { computed, onMounted, ref } from 'vue'
import { tr } from '@/shared/layout/language'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { eodApi } from '@/modules/eod/api/eod.api'
import { getUser, hasPermission } from '@/shared/auth/session'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { claimPaymentApi, type PaymentHistory, type ReversalPreview } from '../api/collection.api'
import { messageOf } from './collection'

const TYPES: Record<string, string> = { FCT: 'Factoring claim', CF: 'Consumer finance claim', FIN: 'Finance payment', CHQ: 'Returned cheque charge', LGL: 'Legal fee' }
/** What a payment paid: its label and icon */
const WHAT: Record<string, [string, string]> = { BILLS: ['Pay bills', 'fa-list'], RESCHEDULE: ['Pay & reschedule', 'fa-refresh'], PAYOFF: ['Pay off', 'fa-flag-checkered'], CHQ_CHARGE: ['Returned cheque charge', 'fa-undo'], LEGAL_FEE: ['Legal fee', 'fa-gavel'] }
const STEP_ICON: Record<string, string> = { MONEY: 'fa-university', GL: 'fa-book', SCHEDULE: 'fa-calendar', BILLS: 'fa-list', FINANCE: 'fa-unlock', CLAIM: 'fa-flag-o', CHARGE: 'fa-undo' }
const me = getUser()?.userName ?? ''
const canEdit = hasPermission('COLLECTION.EDIT')
const mine = (r: PaymentHistory) => !!me && (r.reversalBy ?? '').toLowerCase() === me.toLowerCase()

// ---- reverse (ask), approve / reject (the second user), withdraw (the one who asked)
const busy = ref(false)
const reversing = ref(false)
const deciding = ref(false)
const decision = ref<'approve' | 'reject'>('approve')
const current = ref<PaymentHistory | null>(null)
const pv = ref<ReversalPreview | null>(null)
const reason = ref('')
const notes = ref('')
async function openReverse(r: PaymentHistory) {
  current.value = r
  pv.value = null
  reason.value = ''
  reversing.value = true
  try {
    pv.value = await claimPaymentApi.reversalPreview(r.kind, r.glTranSetId!)
  } catch (e) {
    reversing.value = false
    showError(messageOf(e))
  }
}
async function act(run: () => Promise<{ message: string }>, close: () => void) {
  busy.value = true
  try {
    const res = await run()
    close()
    showSuccess(tr(res.message))
    await load()
  } catch (e) {
    showError(messageOf(e))
  } finally {
    busy.value = false
  }
}
const ask = () => act(() => claimPaymentApi.requestReversal(current.value!.kind, current.value!.glTranSetId!, reason.value.trim()), () => (reversing.value = false))
function decide(r: PaymentHistory, d: 'approve' | 'reject') {
  current.value = r
  decision.value = d
  notes.value = ''
  deciding.value = true
}
const confirmDecision = () => act(() => decision.value === 'approve'
  ? claimPaymentApi.approveReversal(current.value!.reversalId!, notes.value.trim() || null)
  : claimPaymentApi.rejectReversal(current.value!.reversalId!, notes.value.trim()), () => (deciding.value = false))
const withdraw = (r: PaymentHistory) => act(() => claimPaymentApi.withdrawReversal(r.reversalId!), () => {})

const rows = ref<PaymentHistory[]>([])
const clientId = ref<number | null>(null)
const fromDate = ref('')
const toDate = ref('')
const query = ref('')
const loading = ref(false)

const customers = computed(() => {
  const seen = new Map<number, string>()
  for (const r of rows.value) if (!seen.has(r.clientId)) seen.set(r.clientId, [r.clientName ?? String(r.clientId), r.clientNumber].filter(Boolean).join(' · '))
  return [...seen].map(([id, label]) => ({ id, label })).sort((a, b) => a.label.localeCompare(b.label))
})
const shown = computed(() => {
  const q = query.value.trim().toLowerCase()
  return rows.value.filter((r) => (clientId.value == null || r.clientId === clientId.value)
    && (!q || r.dueReference.toLowerCase().includes(q) || r.paidFrom.some((p) => p.source.toLowerCase().includes(q))))
})
const total = computed(() => shown.value.reduce((t, r) => t + r.amount, 0))

async function load() {
  loading.value = true
  try {
    rows.value = await claimPaymentApi.payments(fromDate.value || null, toDate.value || null)
  } catch (e) {
    showError(messageOf(e))
  } finally {
    loading.value = false
  }
}

// from the first of the business month to the business date
onMounted(async () => {
  try {
    const d = (await eodApi.businessDate()).businessDate
    toDate.value = d
    fromDate.value = d.slice(0, 8) + '01'
  } catch {
    // all dates
  }
  await load()
})
</script>

<style scoped>
.ph-bar { display: flex; align-items: flex-end; gap: 12px; padding: 12px 16px; flex-wrap: wrap; }
.ph-f { display: flex; flex-direction: column; gap: 3px; }
.ph-f small { font-size: 12px; font-weight: 600; color: #2b3d4f; }
.ph-f .fx-search, .ph-f .fx-select { flex: none; height: 36px; width: 100%; min-width: 0; }
.ph-cust { width: min(280px, 100%); }
.ph-date { width: 150px; }
.ph-q { flex: 1; min-width: 180px; }
.ph-sub { color: #2b3d4f; font-size: 12.5px; }
.ph-nw { white-space: nowrap; }
.ph-type { display: inline-block; border-radius: 6px; padding: 2px 8px; font-size: 12px; font-weight: 700; white-space: nowrap; }
.ph-type.t-fct { background: #e6f3f3; color: #0f6e6e; }
.ph-type.t-cf { background: #efe9fb; color: #5b3cc4; }
.ph-gl { color: #0f6e6e; font-weight: 600; white-space: nowrap; }
.ph-type.t-fin { background: #eef2f8; color: #2b4c7e; }
.ph-type.t-chq { background: #fdf6ea; color: #9a5b13; }
.ph-type.t-lgl { background: #f6eee6; color: #9a5b13; }
.ph-st { display: inline-flex; flex-direction: column; padding: 3px 10px; border-radius: 999px; font-size: 12px; font-weight: 800; white-space: nowrap; }
.ph-st small { font-weight: 600; }
.ph-st.ok { background: #e8f6ee; color: #146b43; }
.ph-st.wait { background: #fdf6ea; color: #8a520f; border-radius: 10px; }
.ph-st.rev { background: #fdecec; color: #a32020; }
.ph-act { white-space: nowrap; }
.ph-act .fx-btn + .fx-btn { margin-inline-start: 6px; }
.ph-rev.fx-btn { border-color: #e7b4b4; color: #a32020; }
.ph-dlg { display: grid; grid-template-columns: 1.15fr 1fr; gap: 14px; }
.ph-box { border: 1px solid #e1e7ec; border-top: 4px solid var(--c); border-radius: 12px; overflow: hidden; }
.ph-box.red { --c: #a32020; --bg: #fdf3f3; }
.ph-box.navy { --c: #2b4c7e; --bg: #eef2f8; }
.ph-box h3 { margin: 0; padding: 10px 14px; background: var(--bg); border-bottom: 1px solid #eef2f4; font-size: 14.5px; display: flex; gap: 8px; align-items: center; color: #10223a; }
.ph-box h3 .fa { color: var(--c); }
.ph-step { display: flex; gap: 10px; padding: 9px 14px; border-bottom: 1px solid #f0f3f5; font-size: 13.5px; color: #10223a; }
.ph-step > .fa { color: var(--c); width: 16px; margin-top: 2px; }
.ph-step b, .ph-step span { display: block; }
.ph-warn { margin: 10px 14px; padding: 9px 12px; border-radius: 8px; background: #fdf6ea; border: 1px solid #efdcb7; font-size: 13px; color: #10223a; display: flex; gap: 8px; }
.ph-warn.bad { background: #fdecec; border-color: #f3c3c3; }
.ph-pad { padding: 10px 14px; }
.ph-line { display: flex; justify-content: space-between; padding: 8px 14px; border-top: 1px dashed #e3e8ec; font-size: 13.5px; color: #10223a; }
.ph-ask.fx-btn { background: #a32020; border-color: #a32020; color: #fff; }
@media (max-width: 800px) { .ph-dlg { grid-template-columns: 1fr; } }
.ph-foot { display: flex; justify-content: space-between; padding: 12px 16px; background: #fafbfc; border-top: 1px solid var(--fin-line, #e3e8ec); border-radius: 0 0 12px 12px; font-weight: 700; }
</style>
