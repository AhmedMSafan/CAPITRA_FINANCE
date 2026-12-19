<template>
  <!-- Treasury > Transaction Posting > History (agreed with Ahmed, 18 Dec 2026): every transaction posted, waiting or rejected, read only, with
       filters by type, status, amount from-to, date from-to and a free search. -->
  <div class="fx fc fs2">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink to="/trs">{{ tr('Treasury') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'trs-transaction-posting' }">{{ tr('Transaction Posting') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr('History') }}</b>
        </nav>
        <h1>{{ tr('Transaction Posting History') }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink class="fx-btn" :to="{ name: 'trs-transaction-posting' }"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New transaction') }}</RouterLink>
      </div>
    </div>

    <section class="fx-card th-filters">
      <label class="th-f"><small>{{ tr('Type') }}</small>
        <select v-model="f.typeCode" class="fx-select"><option value="">{{ tr('All types') }}</option>
          <option v-for="t in types" :key="t.code" :value="t.code">{{ tr(t.name) }}</option></select></label>
      <label class="th-f"><small>{{ tr('Status') }}</small>
        <select v-model="f.statusCode" class="fx-select"><option value="">{{ tr('All') }}</option>
          <option v-for="(n, c) in STATUS" :key="c" :value="c">{{ tr(n) }}</option></select></label>
      <label class="th-f"><small>{{ tr('Amount from') }}</small><input v-model.number="f.amountFrom" class="fx-search th-r" type="number" min="0" step="0.01"></label>
      <label class="th-f"><small>{{ tr('Amount to') }}</small><input v-model.number="f.amountTo" class="fx-search th-r" type="number" min="0" step="0.01"></label>
      <label class="th-f"><small>{{ tr('Date from') }}</small><input v-model="f.dateFrom" class="fx-search" type="date"></label>
      <label class="th-f"><small>{{ tr('Date to') }}</small><input v-model="f.dateTo" class="fx-search" type="date"></label>
      <label class="th-f th-q"><small>{{ tr('Search') }}</small><input v-model="f.q" class="fx-search" type="search" :placeholder="tr('Number, reference, bank or lawyer')"></label>
      <div class="th-btns">
        <button type="button" class="fx-btn fx-btn--teal" :disabled="loading" @click="load"><span class="fa fa-search" aria-hidden="true"></span>{{ tr('Search') }}</button>
        <button type="button" class="fx-btn" :disabled="loading" @click="clear">{{ tr('Clear') }}</button>
      </div>
    </section>

    <section class="fx-card">
      <div class="fc-card-head"><h2>{{ tr('Transactions') }} ({{ rows.length }})</h2><span class="th-tot">{{ tr('Total') }} <b>{{ formatAmount(total) }}</b></span></div>
      <div class="fx-table-wrap">
        <table class="fx-table">
          <thead>
            <tr><th>{{ tr('No. / Date') }}</th><th>{{ tr('Type') }}</th><th>{{ tr('Account') }}</th><th>{{ tr('Reference') }}</th><th class="fx-r">{{ tr('Amount') }}</th>
              <th>{{ tr('Status') }}</th><th>{{ tr('GL') }}</th></tr>
          </thead>
          <tbody>
            <tr v-for="r in rows" :key="r.transactionId">
              <td><b class="th-nw">{{ r.transactionNo }}</b><div class="th-sub">{{ formatDate(r.valueDate) }} · {{ tr('by') }} {{ r.createdBy }}</div></td>
              <td>{{ tr(r.typeName) }}<div v-if="r.lawyerName" class="th-sub">{{ r.lawyerName }}</div></td>
              <td>{{ r.bankName }} · {{ r.accountNo }}<div v-if="r.purpose" class="th-sub">{{ r.purpose }}</div></td>
              <td>{{ r.reference }}<div v-if="r.note" class="th-sub">{{ r.note }}</div></td>
              <td class="fx-r"><b class="th-nw">{{ formatAmount(r.amount) }}</b></td>
              <td><span class="fx-chip" :class="r.statusCode === 'POSTED' ? 'fx-chip--ok' : statusChip(r.statusCode)">{{ tr(STATUS[r.statusCode] ?? r.statusCode) }}</span>
                <div v-if="r.decidedBy" class="th-sub">{{ tr(r.statusCode === 'REJECTED' ? 'rejected by' : 'approved by') }} {{ r.decidedBy }}</div>
                <div v-if="r.statusCode === 'REJECTED'" class="th-sub">{{ r.rejectReason }}</div></td>
              <td class="th-gl">{{ r.glTranSetId ?? '—' }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
      <div v-else-if="!rows.length" class="fx-empty"><span class="fa fa-history" aria-hidden="true"></span>{{ tr('No transaction matches these filters.') }}</div>
    </section>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { computed, onMounted, reactive, ref, provide } from 'vue'
import { tr } from '@/shared/layout/language'
import { showError } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { messageOf, statusChip } from '@/modules/collection/pages/collection'
import { transactionPostingApi, type TrsPostingRow, type TrsPostingType } from '../api/transactionPosting.api'
import '@/shared/styles/form-style.css'

provide('formStyle2', true) // the CAPITRA form style for this page's dialogs (Preview 45)

const STATUS: Record<string, string> = { PENDING_APPROVAL: 'Pending approval', POSTED: 'Posted', REJECTED: 'Rejected' }
type F = { typeCode: string; statusCode: string; amountFrom: number | null; amountTo: number | null; dateFrom: string; dateTo: string; q: string }
const empty = (): F => ({ typeCode: '', statusCode: '', amountFrom: null, amountTo: null, dateFrom: '', dateTo: '', q: '' })
const f = reactive<F>(empty())
const rows = ref<TrsPostingRow[]>([])
const types = ref<TrsPostingType[]>([])
const loading = ref(false)
const total = computed(() => Math.round(rows.value.reduce((t, r) => t + r.amount, 0) * 100) / 100)

async function load() {
  loading.value = true
  try {
    rows.value = await transactionPostingApi.history({ typeCode: f.typeCode, statusCode: f.statusCode, amountFrom: f.amountFrom ?? undefined,
      amountTo: f.amountTo ?? undefined, dateFrom: f.dateFrom, dateTo: f.dateTo, q: f.q.trim() })
  } catch (e) {
    showError(messageOf(e))
  } finally {
    loading.value = false
  }
}
function clear() { Object.assign(f, empty()); void load() }

onMounted(async () => {
  try { types.value = (await transactionPostingApi.options()).types } catch (e) { showError(messageOf(e)) }
  await load()
})
</script>

<style scoped>
.th-filters { display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); gap: 10px 12px; padding: 14px 16px; align-items: end; margin-bottom: 14px; }
.th-f { display: flex; flex-direction: column; gap: 3px; min-width: 0; }
.th-f small { font-size: 12px; font-weight: 600; color: #2b3d4f; }
.th-f .fx-search, .th-f .fx-select { flex: none; height: 36px; width: 100%; min-width: 0; }
.th-q { grid-column: span 4; }
.th-btns { grid-column: span 2; display: flex; gap: 8px; justify-content: flex-end; }
.th-r { text-align: right; }
.th-sub { color: #2b3d4f; font-size: 12.5px; }
.th-nw { white-space: nowrap; }
.th-gl { color: #0f6e6e; font-weight: 600; white-space: nowrap; }
.th-tot { margin-inline-start: auto; font-size: 13.5px; color: #2b3d4f; }
@media (max-width: 1000px) { .th-filters { grid-template-columns: repeat(2, minmax(0, 1fr)); } .th-q, .th-btns { grid-column: span 2; } }
</style>
