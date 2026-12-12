<template>
  <!-- Customer Payments (agreed with Ahmed, 13 Dec 2026, alloc-preview): the customer's open dues, oldest first, and the customer's payment
       sources (money already received). One due at a time is paid from one or more sources, an amount from each: at most what is left on
       the source, together at most the due's outstanding; part payment allowed. Allocate full amount fills the boxes, oldest source first.
       One GL entry per payment. Pay on the Factoring Workspace's Claims tab or on a consumer finance claim opens it with that due chosen. -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-money"></span></span>
        <div><h1>{{ tr('Customer Payments') }}</h1></div>
      </div>
      <div class="col-actions">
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
        <div><small>{{ tr('Payment sources available') }}</small><b class="cp-acc">{{ formatAmount(totalAvailable) }}</b></div>
      </div>
    </section>

    <div v-if="data" class="cp-grid">
      <section class="fx-card">
        <div class="cp-h"><h2>{{ tr('Dues') }}</h2><span class="cp-sub">{{ tr('choose one') }}</span></div>
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead>
              <tr>
                <th class="cp-tick"><span class="fx-sr">{{ tr('Pay') }}</span></th><th>{{ tr('Type') }}</th><th>{{ tr('Reference') }}</th><th>{{ tr('Due date') }}</th>
                <th class="fx-r">{{ tr('Outstanding') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="d in data.dues" :key="key(d)" :class="{ 'is-on': dueKey === key(d) }" @click="choose(d)">
                <td class="cp-tick"><input type="radio" name="due" :checked="dueKey === key(d)" :disabled="!canEdit || busy" :aria-label="tr('Pay') + ' ' + d.reference" @click.stop="choose(d)"></td>
                <td><span class="cp-type" :class="'t-' + d.kind.toLowerCase()">{{ tr(TYPES[d.kind]) }}</span></td>
                <td><b>{{ d.reference }}</b><div v-if="d.detail" class="cp-sub">{{ d.detail }}</div></td>
                <td>{{ formatDate(d.dueDate) }}<div v-if="late(d.dueDate) > 0" class="cp-late">{{ late(d.dueDate) }} {{ tr(late(d.dueDate) === 1 ? 'day overdue' : 'days overdue') }}</div>
                  <div v-else-if="late(d.dueDate) === 0" class="cp-sub">{{ tr('due today') }}</div></td>
                <td class="fx-r"><b>{{ formatAmount(d.outstandingAmount) }}</b></td>
              </tr>
              <tr v-if="!data.dues.length"><td colspan="5" class="fx-empty">{{ tr('This customer has nothing due.') }}</td></tr>
            </tbody>
          </table>
        </div>
      </section>

      <section class="fx-card">
        <div class="cp-h"><h2>{{ tr('Payment sources') }}</h2>
          <button v-if="canEdit" type="button" class="fx-btn cp-auto" :disabled="busy || !due || !data.sources.length" @click="allocateFull">
            <span class="fa fa-bolt" aria-hidden="true"></span>{{ tr('Allocate full amount') }}</button>
        </div>
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead><tr><th>{{ tr('Source') }}</th><th class="fx-r">{{ tr('Available') }}</th><th class="fx-r">{{ tr('Use') }}</th></tr></thead>
            <tbody>
              <tr v-for="s in data.sources" :key="s.repaymentSourceId" class="cp-nohand">
                <td><b>{{ s.repaymentNumber }}</b>
                  <div class="cp-sub">{{ tr(SOURCES[s.sourceType] ?? s.sourceType) }} · {{ formatDate(s.valueDate) }}</div></td>
                <td class="fx-r">{{ formatAmount(s.availableAmount) }}</td>
                <td class="fx-r"><input v-model.number="use[s.repaymentSourceId]" class="fx-search cp-amt" :class="{ 'is-bad': over(s) }" type="number" min="0" step="0.01"
                  inputmode="decimal" :max="s.availableAmount" :disabled="!canEdit || !due || busy" :aria-label="tr('Use') + ' ' + s.repaymentNumber"></td>
              </tr>
              <tr v-if="!data.sources.length"><td colspan="3" class="fx-empty">{{ tr('This customer has no payment source with balance.') }}</td></tr>
            </tbody>
          </table>
        </div>
        <div v-if="canEdit && due" class="cp-pay">
          <div class="cp-row"><span>{{ tr('Due') }} {{ due.reference }} {{ tr('outstanding') }}</span><b>{{ formatAmount(due.outstandingAmount) }}</b></div>
          <div class="cp-row"><span>{{ tr('Allocated from') }} {{ parts.length }} {{ tr(parts.length === 1 ? 'source' : 'sources') }}</span><b :class="{ 'cp-late': tooMuch }">{{ formatAmount(allocated) }}</b></div>
          <div class="cp-row cp-sub"><span>{{ tr('Left on the due after') }}</span><b>{{ formatAmount(round(due.outstandingAmount - allocated)) }}</b></div>
          <div class="cp-row cp-sub"><span>{{ tr('GL') }}</span><span>{{ tr('one entry · Dr 230104 Customer receipts / Cr the claim') }}</span></div>
          <button type="button" class="fx-btn fx-btn--teal cp-go" :disabled="!canPay" @click="pay">
            <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Pay') }} {{ formatAmount(allocated) }}</button>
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
import { claimPaymentApi, type ClaimSource, type Due, type Dues, type Option } from '../api/collection.api'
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
const dueKey = ref<string | null>(null)
// the amount used from each source, by source id
const use = ref<Record<number, number | null>>({})
const loading = ref(false)
const busy = ref(false)
const businessDate = ref<string | null>(null)

const key = (d: Due) => `${d.kind}:${d.id}`
const round = (n: number) => Math.round(n * 100) / 100
const totalDue = computed(() => (data.value?.dues ?? []).reduce((t, d) => t + d.outstandingAmount, 0))
const totalAvailable = computed(() => (data.value?.sources ?? []).reduce((t, s) => t + s.availableAmount, 0))
const due = computed(() => data.value?.dues.find((d) => key(d) === dueKey.value) ?? null)
const parts = computed(() => (data.value?.sources ?? [])
  .map((s) => ({ repaymentSourceId: s.repaymentSourceId, amount: round(Number(use.value[s.repaymentSourceId]) || 0) }))
  .filter((p) => p.amount > 0))
const allocated = computed(() => round(parts.value.reduce((t, p) => t + p.amount, 0)))
const over = (s: ClaimSource) => (Number(use.value[s.repaymentSourceId]) || 0) > s.availableAmount || (Number(use.value[s.repaymentSourceId]) || 0) < 0
const tooMuch = computed(() => !!due.value && allocated.value > due.value.outstandingAmount)
const canPay = computed(() => !busy.value && !!due.value && allocated.value > 0 && !tooMuch.value && !(data.value?.sources ?? []).some(over))

// days overdue against the business date
function late(d: string) {
  const today = businessDate.value
  if (!today) return -1
  return Math.round((Date.parse(`${today}T00:00:00Z`) - Date.parse(`${d}T00:00:00Z`)) / 86400000)
}

function choose(d: Due) {
  if (!canEdit || busy.value) return
  dueKey.value = key(d)
  use.value = {}
}

// the due's outstanding, oldest source first
function allocateFull() {
  if (!due.value || !data.value) return
  let left = due.value.outstandingAmount
  const next: Record<number, number | null> = {}
  for (const s of data.value.sources) {
    const take = round(Math.min(left, s.availableAmount))
    next[s.repaymentSourceId] = take > 0 ? take : null
    left = round(left - Math.max(take, 0))
  }
  use.value = next
}

async function load() {
  data.value = null
  dueKey.value = null
  use.value = {}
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
  if (clientId.value == null || !due.value || !canPay.value) return
  busy.value = true
  try {
    const r = await claimPaymentApi.payDue(clientId.value, due.value.kind, due.value.id, parts.value)
    showSuccess(r.message)
    data.value = r.dues
    dueKey.value = null
    use.value = {}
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
  if (d) choose(d)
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
.cp-grid { display: grid; grid-template-columns: minmax(0, 1.2fr) minmax(0, 1fr); gap: 12px; align-items: start; margin-top: 12px; }
@media (max-width: 1100px) { .cp-grid { grid-template-columns: 1fr; } }
.cp-h { display: flex; align-items: baseline; gap: 10px; padding: 12px 16px; border-bottom: 1px solid var(--fin-line, #e3e8ec); }
.cp-h h2 { margin: 0; font-size: 17px; }
.cp-sub { color: #2b3d4f; font-size: 12.5px; }
.cp-late { color: #b4231a; font-weight: 700; font-size: 12px; }
.cp-tick { width: 40px; }
.cp-tick input { width: 17px; height: 17px; accent-color: #0f6e6e; }
.cp-type { display: inline-block; border-radius: 6px; padding: 2px 8px; font-size: 12px; font-weight: 700; white-space: nowrap; }
.cp-type.t-fct { background: #e6f3f3; color: #0f6e6e; }
.cp-type.t-cf { background: #efe9fb; color: #5b3cc4; }
tbody tr { cursor: pointer; }
tr.is-on td { background: #eef7f6; }
.cp-h .cp-auto { margin-inline-start: auto; }
tr.cp-nohand { cursor: default; }
.cp-amt { flex: none; width: 130px; height: 34px; text-align: right; }
.cp-amt.is-bad { border-color: #b4231a; }
.cp-pay { padding: 12px 16px; background: #fafbfc; border-top: 1px solid var(--fin-line, #e3e8ec); border-radius: 0 0 12px 12px; display: flex; flex-direction: column; gap: 6px; }
.cp-row { display: flex; justify-content: space-between; gap: 12px; }
.cp-go { justify-content: center; margin-top: 6px; width: 100%; }
.fx-sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
</style>
