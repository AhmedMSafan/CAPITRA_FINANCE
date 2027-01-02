<template>
  <!-- A payment source of collected cheques (Ahmed, 12 Dec 2026): display only, the GL is posted. Bank transfers open their own page. -->
  <div class="fx fc std">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-file-text-o"></span></span>
        <div>
          <h1>{{ tr('Payment Source') }} {{ r?.repaymentNumber ?? '' }}</h1>
          <p v-if="r">{{ r.clientName || '-' }}</p>
        </div>
      </div>
      <div class="col-actions">
        <RouterLink class="fx-btn" :to="{ name: 'collection-repayments' }"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back') }}</RouterLink>
      </div>
    </div>

    <div v-if="r" class="col-stack">
      <section class="col-sec">
        <div class="col-grid">
          <div class="fc-field"><span>{{ tr('Repayment Method') }}</span><div class="col-ro">{{ r.repaymentMethod }}</div></div>
          <div class="fc-field"><span>{{ tr('Receipt Amount') }}</span><div class="col-ro">{{ formatAmount(r.receiptAmount) }}</div></div>
          <div class="fc-field"><span>{{ tr('Status') }}</span><div class="col-ro"><span class="fx-chip" :class="statusChip(r.statusCode)">{{ r.statusCode }}</span></div></div>
          <div class="fc-field"><span>{{ tr('Transaction Date') }}</span><div class="col-ro">{{ formatDate(r.transactionDate) }}</div></div>
          <div class="fc-field"><span>{{ tr('Value Date') }}</span><div class="col-ro">{{ formatDate(r.valueDate) }}</div></div>
          <div class="fc-field"><span>{{ tr('GL Tran Set ID') }}</span><div class="col-ro">{{ r.glTranSetId || tr('Not posted') }}</div></div>
          <div v-if="r.notes" class="fc-field"><span>{{ tr('Notes') }}</span><div class="col-ro">{{ r.notes }}</div></div>
        </div>
      </section>

      <section class="fx-card">
        <div class="fc-card-head"><h2>{{ tr('Repayment Sources') }} ({{ r.sources.length }})</h2></div>
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead>
              <tr>
                <th>{{ tr('Cheque Id') }}</th>
                <th class="fx-r">{{ tr('Source Amount') }}</th>
                <th class="fx-r">{{ tr('Allocated Amount') }}</th>
                <th class="fx-r">{{ tr('Unallocated') }}</th>
                <th>{{ tr('Status Code') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="s in r.sources" :key="s.repaymentSourceId">
                <td>{{ s.chequeId ?? '' }}</td>
                <td class="fx-r">{{ formatAmount(s.sourceAmount) }}</td>
                <td class="fx-r">{{ formatAmount(s.allocatedAmount) }}</td>
                <td class="fx-r">{{ formatAmount(s.sourceAmount - s.allocatedAmount) }}</td>
                <td><span class="fx-chip" :class="statusChip(s.statusCode)">{{ s.statusCode }}</span></td>
              </tr>
            </tbody>
          </table>
        </div>
        <div v-if="!r.sources.length" class="fx-empty">{{ tr('No data found') }}</div>
      </section>

      <section class="fx-card">
        <div class="fc-card-head"><h2>{{ tr('Repayment Allocation') }} ({{ r.allocations.length }})</h2></div>
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead>
              <tr>
                <th>{{ tr('Allocation Id') }}</th>
                <th>{{ tr('Repayment Source Id') }}</th>
                <th>{{ tr('Component Code') }}</th>
                <th>{{ tr('Disbursement Id') }}</th>
                <th class="fx-r">{{ tr('Allocation Amount') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="a in r.allocations" :key="a.allocationId">
                <td>{{ a.allocationId }}</td>
                <td>{{ a.repaymentSourceId }}</td>
                <td>{{ a.componentCode }}</td>
                <td>{{ a.disbursementId }}</td>
                <td class="fx-r">{{ formatAmount(a.allocationAmount) }}</td>
              </tr>
            </tbody>
          </table>
        </div>
        <div v-if="!r.allocations.length" class="fx-empty">{{ tr('No data found') }}</div>
      </section>
    </div>
    <div v-else-if="loading" class="fx-card fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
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
import { formatAmount } from '@/shared/format/money'
import { formatDate } from '@/shared/format/datetime'
import { collectionApi, type RepaymentForm } from '../api/collection.api'
import { messageOf, statusChip } from './collection'

const props = defineProps<{ repaymentTxnId: number }>()

const r = ref<RepaymentForm | null>(null)
const loading = ref(false)

async function load() {
  loading.value = true
  try {
    r.value = await collectionApi.repayment(props.repaymentTxnId)
  } catch (err) {
    showError(messageOf(err))
  } finally {
    loading.value = false
  }
}

watch(() => props.repaymentTxnId, load, { immediate: true })
</script>
