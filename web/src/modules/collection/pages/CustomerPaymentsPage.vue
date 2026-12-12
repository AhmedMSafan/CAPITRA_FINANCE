<template>
  <!-- Settle Customer Dues (renamed 12 Dec 2026: the money is already received; this uses it for the dues). Customer Payments by dues (agreed with Ahmed, 12 Dec 2026, dues-preview): every open due of the customer, oldest first, whatever it
       is (a factoring claim, a consumer finance claim; instalments later). Tick the dues, pick one payment source, pay: oldest first, in
       full while the amount lasts. Each due posts its own GL; the customer account goes down by the total. Pay on the Factoring Workspace's
       Claims tab or on a consumer finance claim opens it with the customer and that due ticked. -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-money"></span></span>
        <div><h1>{{ tr('Settle Customer Dues') }}</h1></div>
      </div>
      <div class="col-actions">
        <RouterLink v-if="canEdit && clientId != null" class="fx-btn" :to="{ name: 'collection-bank-transfer', query: { clientId: String(clientId), back: 'dues' } }">
          <span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Record payment received') }}</RouterLink>
        <RouterLink v-if="fromLending" class="fx-btn" :to="{ name: 'lnd-loan', params: { loanId: Number(route.query.cfLoanId) } }">
          <span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to the finance') }}</RouterLink>
        <RouterLink v-else-if="fromWorkspace" class="fx-btn" :to="{ name: 'FactoringCustomerWorkspace', params: { clientId: clientId }, query: { tab: 'claims', from: 'customer' } }">
          <span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to Claims') }}</RouterLink>
        <RouterLink v-else class="fx-btn" to="/collection-repayments"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Collection and Repayments') }}</RouterLink>
      </div>
    </div>

    <section class="fx-card cp-top">
      <label class="cp-f">
        <small>{{ tr('Customer') }} <b>*</b></small>
        <select v-model="clientId" class="fx-select" :disabled="busy" @change="load">
          <option :value="null">{{ tr('- Select -') }}</option>
          <option v-for="c in customers" :key="c.value" :value="Number(c.value)">{{ c.label }}</option>
        </select>
      </label>
      <div v-if="data" class="cp-kp">
        <div><small>{{ tr('Dues outstanding') }}</small><b class="cp-due">{{ formatAmount(totalDue) }}</b></div>
        <div><small>{{ tr('Customer account') }}</small><b class="cp-acc">{{ formatAmount(data.customerBalance) }}</b></div>
      </div>
    </section>

    <div v-if="data" class="cp-grid">
      <section class="fx-card">
        <div class="cp-h"><h2>{{ tr('Dues') }} ({{ data.dues.length }})</h2><span class="cp-sub">{{ tr('oldest first') }}</span></div>
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead>
              <tr>
                <th class="cp-tick"><span class="fx-sr">{{ tr('Pay') }}</span></th><th>{{ tr('Type') }}</th><th>{{ tr('Reference') }}</th><th>{{ tr('Due date') }}</th>
                <th class="fx-r">{{ tr('Amount') }}</th><th class="fx-r">{{ tr('Paid') }}</th><th class="fx-r">{{ tr('Outstanding') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="d in data.dues" :key="key(d)" :class="{ 'is-on': ticked.has(key(d)) }" @click="toggle(d)">
                <td class="cp-tick"><input type="checkbox" :checked="ticked.has(key(d))" :disabled="!canEdit || busy" :aria-label="tr('Pay') + ' ' + d.reference" @click.stop="toggle(d)"></td>
                <td><span class="cp-type" :class="'t-' + d.kind.toLowerCase()">{{ tr(TYPES[d.kind]) }}</span></td>
                <td><b>{{ d.reference }}</b><div v-if="d.detail" class="cp-sub">{{ d.detail }}</div></td>
                <td class="cp-nw">{{ formatDate(d.dueDate) }}<div v-if="late(d.dueDate) > 0" class="cp-late">{{ late(d.dueDate) }} {{ tr(late(d.dueDate) === 1 ? 'day overdue' : 'days overdue') }}</div>
                  <div v-else-if="late(d.dueDate) === 0" class="cp-sub">{{ tr('due today') }}</div></td>
                <td class="fx-r">{{ formatAmount(d.amount) }}</td>
                <td class="fx-r">{{ formatAmount(d.paidAmount) }}</td>
                <td class="fx-r"><b>{{ formatAmount(d.outstandingAmount) }}</b></td>
              </tr>
              <tr v-if="!data.dues.length"><td colspan="7" class="fx-empty">{{ tr('This customer has nothing due.') }}</td></tr>
            </tbody>
          </table>
        </div>
      </section>

      <section class="fx-card">
        <div class="cp-h"><h2>{{ tr('Customer money received') }}</h2></div>
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead><tr><th>{{ tr('Received as') }}</th><th class="fx-r">{{ tr('Available') }}</th></tr></thead>
            <tbody>
              <tr v-for="s in data.sources" :key="s.repaymentSourceId" :class="{ 'is-on': sourceId === s.repaymentSourceId }" @click="pick(s.repaymentSourceId)">
                <td>
                  <label class="cp-src"><input v-model="sourceId" type="radio" name="source" :value="s.repaymentSourceId" :disabled="!canEdit || busy" @change="amount = suggested">
                    <b>{{ s.repaymentNumber }}</b></label>
                  <div class="cp-sub">{{ tr(SOURCES[s.sourceType] ?? s.sourceType) }}<template v-if="s.reference"> · {{ s.reference }}</template> · {{ formatDate(s.valueDate) }}</div>
                </td>
                <td class="fx-r"><b>{{ formatAmount(s.availableAmount) }}</b></td>
              </tr>
              <tr v-if="!data.sources.length"><td colspan="2" class="fx-empty">{{ tr('No money received from this customer is left. Record the payment received first.') }}</td></tr>
            </tbody>
          </table>
        </div>
        <div v-if="canEdit" class="cp-pay">
          <div class="cp-row"><span>{{ ticked.size }} {{ tr(ticked.size === 1 ? 'due ticked' : 'dues ticked') }}</span><b>{{ formatAmount(tickedTotal) }}</b></div>
          <label class="cp-f"><small>{{ tr('Amount to pay') }}</small>
            <input v-model.number="amount" class="fx-search" type="number" min="0" step="0.01" inputmode="decimal" :disabled="sourceId == null || !ticked.size || busy"></label>
          <div v-for="p in plan" :key="p.ref" class="cp-row cp-sub"><span>{{ p.ref }}</span><span>{{ formatAmount(p.pay) }} → {{ tr(p.full ? 'paid' : 'part paid') }}</span></div>
          <div v-if="source" class="cp-row cp-sub"><span>{{ tr('Source left after') }}</span><b>{{ formatAmount(source.availableAmount - planned) }}</b></div>
          <button type="button" class="fx-btn fx-btn--teal cp-go" :disabled="busy || sourceId == null || !ticked.size || !(planned > 0)" @click="pay">
            <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Settle') }} {{ formatAmount(planned) }}</button>
        </div>
      </section>
    </div>
    <div v-else-if="loading" class="fx-card fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import './collection.css'
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { tr } from '@/shared/layout/language'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { eodApi } from '@/modules/eod/api/eod.api'
import { claimPaymentApi, type Due, type Dues, type Option } from '../api/collection.api'
import { messageOf } from './collection'

const route = useRoute()
const canEdit = hasPermission('COLLECTION.EDIT')
// Pay on the Factoring Workspace's Claims tab passes the customer and the claim; Pay on a consumer finance claim the finance
const fromWorkspace = route.query.clientId != null && route.query.cfLoanId == null
const fromLending = route.query.cfLoanId != null

const TYPES: Record<string, string> = { FCT: 'Factoring claim', CF: 'Consumer finance claim' }
const SOURCES: Record<string, string> = { CHEQUE: 'Collected cheques', BANK_TRANSFER: 'Bank transfer', CREDIT_BALANCE: 'Credit balance' }

const customers = ref<Option[]>([])
const clientId = ref<number | null>(route.query.clientId ? Number(route.query.clientId) : null)
const data = ref<Dues | null>(null)
const ticked = ref(new Set<string>())
const sourceId = ref<number | null>(null)
const amount = ref<number | null>(null)
const loading = ref(false)
const busy = ref(false)
const businessDate = ref<string | null>(null)

const key = (d: Due) => `${d.kind}:${d.id}`
const totalDue = computed(() => (data.value?.dues ?? []).reduce((t, d) => t + d.outstandingAmount, 0))
const chosen = computed(() => (data.value?.dues ?? []).filter((d) => ticked.value.has(key(d))))
const tickedTotal = computed(() => chosen.value.reduce((t, d) => t + d.outstandingAmount, 0))
const source = computed(() => data.value?.sources.find((s) => s.repaymentSourceId === sourceId.value) ?? null)
const round = (n: number) => Math.round(n * 100) / 100
// the most it can pay: the ticked dues, at most what the source has
const suggested = computed(() => (source.value ? round(Math.min(source.value.availableAmount, tickedTotal.value)) : null))
// oldest first, each in full while the amount lasts
const plan = computed(() => {
  let left = Math.min(Number(amount.value) || 0, source.value?.availableAmount ?? 0, tickedTotal.value)
  const out: { ref: string; pay: number; full: boolean }[] = []
  for (const d of chosen.value) {
    if (left <= 0) break
    const pay = round(Math.min(left, d.outstandingAmount))
    out.push({ ref: d.reference, pay, full: pay >= d.outstandingAmount })
    left = round(left - pay)
  }
  return out
})
const planned = computed(() => round(plan.value.reduce((t, p) => t + p.pay, 0)))

// days overdue against the business date
function late(due: string) {
  const today = businessDate.value
  if (!today) return -1
  return Math.round((Date.parse(`${today}T00:00:00Z`) - Date.parse(`${due}T00:00:00Z`)) / 86400000)
}

function toggle(d: Due) {
  if (!canEdit || busy.value) return
  const k = key(d)
  const next = new Set(ticked.value)
  if (next.has(k)) next.delete(k)
  else next.add(k)
  ticked.value = next
  amount.value = suggested.value
}
function pick(id: number) {
  if (!canEdit || busy.value) return
  sourceId.value = id
  amount.value = suggested.value
}

async function load() {
  data.value = null
  ticked.value = new Set()
  sourceId.value = null
  amount.value = null
  if (clientId.value == null) return
  loading.value = true
  try {
    data.value = await claimPaymentApi.dues(clientId.value)
  } catch (e) {
    showError(messageOf(e))
  } finally {
    loading.value = false
  }
}

async function pay() {
  if (clientId.value == null || sourceId.value == null) return
  busy.value = true
  try {
    const r = await claimPaymentApi.payDues(clientId.value, sourceId.value, planned.value, chosen.value.map((d) => ({ kind: d.kind, id: d.id })))
    showSuccess(r.message)
    data.value = r.dues
    ticked.value = new Set()
    sourceId.value = null
    amount.value = null
  } catch (e) {
    showError(messageOf(e))
  } finally {
    busy.value = false
  }
}

onMounted(async () => {
  try {
    const [c, d] = await Promise.all([claimPaymentApi.customers(), eodApi.businessDate()])
    customers.value = c
    businessDate.value = d.businessDate
  } catch (e) {
    showError(messageOf(e))
  }
  if (clientId.value == null) return
  // the customer passed in is listed even when nothing is due
  if (!customers.value.some((c) => Number(c.value) === clientId.value))
    customers.value = [...customers.value, { value: String(clientId.value), label: String(clientId.value) }]
  await load()
  // the due it was opened for is ticked
  const want = route.query.cfLoanId ? `CF:${route.query.cfLoanId}` : route.query.claimId ? `FCT:${route.query.claimId}` : null
  const d = data.value?.dues.find((x) => key(x) === want)
  if (d) toggle(d)
})
</script>

<style scoped>
.cp-top { display: flex; align-items: flex-end; gap: 16px; padding: 12px 16px; flex-wrap: wrap; }
.cp-f { display: flex; flex-direction: column; gap: 3px; }
.cp-f small { font-size: 12px; font-weight: 600; color: #2b3d4f; }
.cp-f small b { color: #b4231a; }
.cp-f .fx-search, .cp-f .fx-select { flex: none; height: 36px; width: 100%; min-width: 0; }
.cp-top .cp-f { width: min(340px, 100%); }
.cp-kp { display: flex; gap: 26px; margin-inline-start: auto; }
.cp-kp small { display: block; font-size: 12px; color: #2b3d4f; }
.cp-kp b { font-size: 18px; }
.cp-due { color: #b4570e; }
.cp-acc { color: #0f6e6e; }
.cp-grid { display: grid; grid-template-columns: minmax(0, 1.55fr) minmax(0, 1fr); gap: 12px; align-items: start; margin-top: 12px; }
@media (max-width: 1100px) { .cp-grid { grid-template-columns: 1fr; } }
.cp-h { display: flex; align-items: baseline; gap: 10px; padding: 12px 16px; border-bottom: 1px solid var(--fin-line, #e3e8ec); }
.cp-h h2 { margin: 0; font-size: 17px; }
.cp-sub { color: #2b3d4f; font-size: 12.5px; }
.cp-nw { white-space: nowrap; }
.cp-late { color: #b4231a; font-weight: 700; font-size: 12px; }
.cp-tick { width: 40px; }
.cp-tick input { width: 17px; height: 17px; accent-color: #0f6e6e; }
.cp-type { display: inline-block; border-radius: 6px; padding: 2px 8px; font-size: 12px; font-weight: 700; white-space: nowrap; }
.cp-type.t-fct { background: #e6f3f3; color: #0f6e6e; }
.cp-type.t-cf { background: #efe9fb; color: #5b3cc4; }
tbody tr { cursor: pointer; }
tr.is-on td { background: #eef7f6; }
.cp-src { display: inline-flex; align-items: center; gap: 8px; cursor: pointer; }
.cp-src input { accent-color: #0f6e6e; }
.cp-pay { padding: 12px 16px; background: #fafbfc; border-top: 1px solid var(--fin-line, #e3e8ec); border-radius: 0 0 12px 12px; display: flex; flex-direction: column; gap: 6px; }
.cp-row { display: flex; justify-content: space-between; gap: 12px; }
.cp-go { justify-content: center; margin-top: 6px; }
.fx-sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
</style>
