<template>
  <!-- A collection batch (12 Dec 2026, compact): its account, results and GL transaction set, then its cheques. -->
  <div class="fx fc std">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-file-text-o"></span></span>
        <div><h1>{{ tr('Collection Batch') }} {{ v?.batch.batchNo ?? '' }}</h1></div>
      </div>
      <RouterLink class="fx-btn" :to="{ name: 'collection-batches' }"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back') }}</RouterLink>
    </div>
    <div v-if="v" class="col-stack">
      <section class="col-sec">
        <div class="cbp-kv">
          <div><small>{{ tr('Date') }}</small><b>{{ formatDate(v.batch.batchDate) }}</b></div>
          <div><small>{{ tr('Deposited into') }}</small><b>{{ v.batch.depositedInto ?? '—' }}</b></div>
          <div>
            <small>{{ tr('GL tran set') }}</small>
            <template v-if="v.batch.glTranSetId">
              <a class="cbp-ts" :href="ledger(v.batch.glTranSetId)">{{ v.batch.glTranSetId }}</a> <span class="cb-sub">· {{ tr('Collection') }}</span>
            </template>
            <b v-else>{{ tr('Not posted') }}</b>
            <div v-for="t in v.batch.chargeTranSetIds ?? []" :key="t">
              <a class="cbp-ts" :href="ledger(t)">{{ t }}</a> <span class="cb-sub">· {{ tr('Returned cheque charges') }}</span>
            </div>
          </div>
          <div><small>{{ tr('By') }}</small><b>{{ v.batch.createdBy || '—' }}</b></div>
          <div><small>{{ tr('Collected') }}</small><b class="cb-ok">{{ formatAmount(v.batch.collectedAmount) }}</b> <span class="cb-sub">{{ cheques(v.batch.collectedCount) }}</span></div>
          <div><small>{{ tr('Bounced') }}</small><b :class="{ 'cb-bo': v.batch.bouncedCount }">{{ formatAmount(v.batch.bouncedAmount) }}</b> <span class="cb-sub">{{ cheques(v.batch.bouncedCount) }}</span></div>
          <div><small>{{ tr('Rejected') }}</small><b :class="{ 'cb-rj': v.batch.rejectedCount }">{{ formatAmount(v.batch.rejectedAmount) }}</b> <span class="cb-sub">{{ cheques(v.batch.rejectedCount) }}</span></div>
          <div><small>{{ tr('Customers') }}</small><b>{{ v.batch.repaymentsCount }}</b></div>
        </div>
      </section>
      <section class="fx-card">
        <div class="fc-card-head"><h2>{{ tr('Cheques') }} ({{ v.lines.length }})</h2></div>
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead>
              <tr>
                <th>{{ tr('Cheque') }}</th><th>{{ tr('Customer') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th>{{ tr('Bank result') }}</th>
                <th>{{ tr('Reason') }}</th><th>{{ tr('Statement') }}</th><th>{{ tr('Payment source') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="l in v.lines" :key="l.lineNo">
                <td><b>{{ l.chequeNo }}</b><div class="cb-sub">{{ tr('Due') }} {{ formatDate(l.dueDate) }}</div></td>
                <td>{{ l.clientName || '—' }}</td>
                <td class="fx-r cbp-nw">{{ formatAmount(l.chequeAmount) }}</td>
                <td><span class="fx-chip" :class="statusChip(l.resultCode)">{{ tr(RESULTS[l.resultCode] ?? l.resultCode) }}</span></td>
                <td>{{ l.reasonCode ? tr(reasonName(l.reasonCode)) : '—' }}</td>
                <td>{{ formatDate(l.statusDate) }}<div v-if="l.bankStatementReference" class="cb-sub">{{ l.bankStatementReference }}</div></td>
                <td>
                  <RouterLink v-if="l.repaymentTxnId" :to="{ name: 'collection-repayment', params: { repaymentTxnId: l.repaymentTxnId } }">{{ l.repaymentNumber }}</RouterLink>
                  <template v-else-if="l.chargeAmount">
                    <div class="cbp-chg">{{ tr('Charge') }} {{ formatAmount(l.chargeAmount) }}</div>
                    <a v-if="l.chargeTranSetId" class="cbp-ts" :href="ledger(l.chargeTranSetId)">{{ l.chargeTranSetId }}</a>
                  </template>
                  <span v-else>—</span>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
        <div v-if="!v.lines.length" class="fx-empty"><span class="fa fa-list" aria-hidden="true"></span>{{ tr('No data found') }}</div>
      </section>
    </div>
    <div v-else-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/grid-style.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import './collection.css'
import { ref, watch } from 'vue'
import { tr } from '@/shared/layout/language'
import { showError } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { collectionApi, type CollectionBatchView, type Option } from '../api/collection.api'
import { messageOf, statusChip } from './collection'

const props = defineProps<{ collectionBatchId: number }>()

const v = ref<CollectionBatchView | null>(null)
const reasons = ref<Option[]>([])
const RESULTS: Record<string, string> = { COLLECTED: 'Collected', BOUNCED: 'Bounced', REJECTED: 'Rejected' }
const reasonName = (code: string) => reasons.value.find((r) => r.value === code)?.label ?? code
const cheques = (n: number) => `${n} ${tr(n === 1 ? 'cheque' : 'cheques')}`
const loading = ref(false)
/** The Account ledger, searched on a transaction set */
const ledger = (ts: string) => `/gl/account-ledger#tran=${encodeURIComponent(ts)}`

async function load() {
  loading.value = true
  try {
    const [b, r] = await Promise.all([collectionApi.batch(props.collectionBatchId), collectionApi.rejectionReasons()])
    v.value = b
    reasons.value = r
  } catch (err) {
    showError(messageOf(err))
  } finally {
    loading.value = false
  }
}

watch(() => props.collectionBatchId, load, { immediate: true })
</script>

<style scoped>
.cbp-kv { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px 18px; }
.cbp-kv small { display: block; color: #2b3d4f; font-size: 12.5px; }
.cbp-kv b { font-size: 15px; color: #10223a; }
@media (max-width: 900px) { .cbp-kv { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
.cb-sub { color: #2b3d4f; font-size: 12.5px; }
.cbp-kv b.cb-ok { color: #0f6e6e; } .cbp-kv b.cb-bo { color: #b4570e; } .cbp-kv b.cb-rj { color: #b4231a; }
.cbp-nw { white-space: nowrap; }
.cbp-ts { font-weight: 600; font-size: 14.5px; color: #0f5f4f; text-decoration: underline; }
.cbp-chg { color: #9a5b13; font-weight: 600; white-space: nowrap; }
td .cbp-ts { font-size: inherit; text-decoration: none; }
</style>
