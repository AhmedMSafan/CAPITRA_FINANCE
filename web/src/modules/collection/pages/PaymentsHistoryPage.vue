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
            <tr><th>{{ tr('Date') }}</th><th>{{ tr('Customer') }}</th><th>{{ tr('Due') }}</th><th>{{ tr('Paid from') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th>{{ tr('GL') }}</th></tr>
          </thead>
          <tbody>
            <tr v-for="(r, i) in shown" :key="r.kind + r.dueId + (r.glTranSetId ?? i)">
              <td class="ph-nw">{{ formatDate(r.paymentDate) }}</td>
              <td><b>{{ r.clientName ?? r.clientId }}</b><div v-if="r.clientNumber" class="ph-sub">{{ r.clientNumber }}</div></td>
              <td><span class="ph-type" :class="'t-' + r.kind.toLowerCase()">{{ tr(TYPES[r.kind] ?? r.kind) }}</span> <b>{{ r.dueReference }}</b></td>
              <td><div v-for="(p, j) in r.paidFrom" :key="j" :class="{ 'ph-sub': j > 0 }">{{ p.source }} · {{ formatAmount(p.amount) }}</div></td>
              <td class="fx-r"><b>{{ formatAmount(r.amount) }}</b><div v-if="r.isPart" class="ph-sub">{{ tr('part') }}</div></td>
              <td class="ph-gl">{{ r.glTranSetId ?? '—' }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
      <div v-else-if="!shown.length" class="fx-empty"><span class="fa fa-history" aria-hidden="true"></span>{{ tr('No data found') }}</div>
      <div v-else class="ph-foot"><span>{{ shown.length }} {{ tr(shown.length === 1 ? 'payment' : 'payments') }}</span><span>{{ formatAmount(total) }}</span></div>
    </section>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import './collection.css'
import { computed, onMounted, ref } from 'vue'
import { tr } from '@/shared/layout/language'
import { showError } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { eodApi } from '@/modules/eod/api/eod.api'
import { claimPaymentApi, type PaymentHistory } from '../api/collection.api'
import { messageOf } from './collection'

const TYPES: Record<string, string> = { FCT: 'Factoring claim', CF: 'Consumer finance claim' }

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
.ph-foot { display: flex; justify-content: space-between; padding: 12px 16px; background: #fafbfc; border-top: 1px solid var(--fin-line, #e3e8ec); border-radius: 0 0 12px 12px; font-weight: 700; }
</style>
