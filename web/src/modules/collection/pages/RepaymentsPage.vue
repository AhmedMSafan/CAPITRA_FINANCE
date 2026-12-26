<template>
  <!-- Customer Payment Sources (redesigned 14 Dec 2026, payment-sources-preview): the totals, then every source with its method, what
       is used and left, and its status; a row opens the source. New Bank Transfer opens page 7. -->
  <div class="fx fc std">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-money"></span></span>
        <div>
          <h1>{{ tr('Customer Payment Sources') }}</h1>
        </div>
      </div>
      <RouterLink v-if="canEdit" class="fx-btn gs-main" :to="{ name: 'collection-bank-transfer' }">
        <span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New Bank Transfer') }}
      </RouterLink>
    </div>

    <!-- the totals of the sources listed; the list in the CAPITRA list style (Ahmed, 20 Dec 2026, Preview 56) -->
    <div class="ps-tiles">
      <div class="gs-tile"><small>{{ tr('Received') }}</small><b>{{ formatAmount(received) }}</b></div>
      <div class="gs-tile amber"><small>{{ tr('Used') }}</small><b>{{ formatAmount(used) }}</b></div>
      <!-- a refund is not a use (26 Dec 2026): what went back to the customer on its own -->
      <div class="gs-tile brown"><small>{{ tr('Refunded') }}</small><b>{{ formatAmount(refunded) }}</b></div>
      <div class="gs-tile teal"><small>{{ tr('Left to use') }}</small><b>{{ formatAmount(received - used - refunded) }}</b></div>
    </div>

    <div class="gs-card">
      <div class="gs-tools">
        <select v-model="customer" class="fx-select ps-sel" :aria-label="tr('Customer')" @change="page = 1">
          <option :value="0">{{ tr('All customers') }}</option>
          <option v-for="c in customers" :key="c.id" :value="c.id">{{ c.name }}</option>
        </select>
        <select v-model="status" class="fx-select ps-sel" :aria-label="tr('Status')" @change="page = 1">
          <option value="">{{ tr('All statuses') }}</option>
          <option v-for="(label, code) in STATUS" :key="code" :value="code">{{ tr(label) }}</option>
        </select>
        <input v-model="query" class="fx-search ps-search" type="search" :placeholder="tr('Search number, customer, reference...')" :aria-label="tr('Search')" @input="page = 1">
      </div>
      <div class="fx-table-wrap">
        <table class="fx-table gs ps-table">
          <thead>
            <tr>
              <th>{{ tr('Source') }}</th>
              <th>{{ tr('Customer') }}</th>
              <th>{{ tr('Method') }}</th>
              <th>{{ tr('Value date') }}</th>
              <th class="fx-r">{{ tr('Amount') }}</th>
              <th class="fx-r">{{ tr('Used') }}</th>
              <th class="fx-r">{{ tr('Refunded') }}</th>
              <th class="fx-r">{{ tr('Left') }}</th>
              <th>{{ tr('Status') }}</th>
              <th class="ps-go"><span class="fx-sr">{{ tr('Open') }}</span></th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="r in paged" :key="r.repaymentTxnId" class="ps-row" @click="open(r)">
              <td><RouterLink class="ps-no" :to="to(r)" @click.stop>{{ r.repaymentNumber }}</RouterLink>
                <div v-if="r.glTranSetId" class="ps-sub">GL {{ r.glTranSetId }}</div></td>
              <td>{{ r.clientName || '—' }}</td>
              <td><span class="ps-m"><span class="fa" :class="METHOD[r.repaymentMethod]?.[0] ?? 'fa-money'" aria-hidden="true"></span>{{ tr(METHOD[r.repaymentMethod]?.[1] ?? r.repaymentMethod) }}</span></td>
              <td>{{ formatDate(r.valueDate) }}<div v-if="r.transactionDate !== r.valueDate" class="ps-sub">{{ tr('entered') }} {{ formatDate(r.transactionDate) }}</div></td>
              <td class="fx-r"><b>{{ formatAmount(r.receiptAmount) }}</b></td>
              <td class="fx-r">{{ formatAmount(r.allocatedAmount - (r.refundedAmount ?? 0)) }}<div class="ps-bar"><i :style="{ width: pct(r) + '%' }"></i></div></td>
              <td class="fx-r">{{ formatAmount(r.refundedAmount ?? 0) }}</td>
              <td class="fx-r">{{ formatAmount(Math.max(0, r.receiptAmount - r.allocatedAmount)) }}</td>
              <td><span class="gs-st" :class="TONE[r.statusCode] ?? 'grey'">{{ tr(STATUS[r.statusCode] ?? r.statusCode) }}</span></td>
              <td class="ps-go"><span class="fa fa-chevron-right" aria-hidden="true"></span></td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
      <div v-else-if="!paged.length" class="fx-empty"><span class="fa fa-money" aria-hidden="true"></span>{{ tr('No data found') }}</div>
      <div class="fc-foot">
        <span class="fc-muted">{{ tr('Showing') }} {{ first }} {{ tr('to') }} {{ last }} {{ tr('of') }} {{ filtered.length }} {{ tr('entries') }}</span>
        <div class="fc-pager">
          <button type="button" class="fx-btn fx-btn--sm" :disabled="page === 1" :aria-label="tr('Previous')" @click="page--"><span class="fa fa-chevron-left" aria-hidden="true"></span></button>
          <button v-for="p in pages" :key="p" type="button" class="fx-btn fx-btn--sm" :class="{ 'gs-pg-on': p === page }" @click="page = p">{{ p }}</button>
          <button type="button" class="fx-btn fx-btn--sm" :disabled="page === pageCount" :aria-label="tr('Next')" @click="page++"><span class="fa fa-chevron-right" aria-hidden="true"></span></button>
        </div>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { useFeedback } from '@/shared/feedback/useFeedback'
import { tr } from '@/shared/layout/language'
import { hasPermission } from '@/shared/auth/session'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { collectionApi, type RepaymentRow } from '../api/collection.api'

const PAGE_SIZE = 15

// a bank transfer opens its own page (everything entered, its GL and payments; approve / reject there)
const openName = (r: RepaymentRow) => r.repaymentMethod === 'BANK_TRANSFER' ? 'collection-bank-transfer-approval' : 'collection-repayment'

const router = useRouter()
const to = (r: RepaymentRow) => ({ name: openName(r), params: { repaymentTxnId: r.repaymentTxnId } })
const open = (r: RepaymentRow) => void router.push(to(r))
const STATUS: Record<string, string> = { PENDING_APPROVAL: 'Waiting for approval', UNALLOCATED: 'Not used', PARTIALLY_ALLOCATED: 'Partly used',
  ALLOCATED: 'Fully used', REFUNDED: 'Refunded', CANCELLED: 'Rejected', REVERSAL_PENDING: 'Reversal pending', REVERSED: 'Reversed' }
// the status badge's colour (no green)
const TONE: Record<string, string> = { PENDING_APPROVAL: 'navy', REVERSAL_PENDING: 'navy', UNALLOCATED: 'teal', PARTIALLY_ALLOCATED: 'amber', ALLOCATED: 'grey', REFUNDED: 'grey',
  CANCELLED: 'grey', REVERSED: 'grey' }
const METHOD: Record<string, [string, string]> = { BANK_TRANSFER: ['fa-exchange', 'Bank transfer'], CHEQUE: ['fa-file-text-o', 'Collected cheque'],
  CREDIT_BALANCE: ['fa-user', 'Credit balance'], MIXED: ['fa-random', 'Mixed'] }
const pct = (r: RepaymentRow) => (r.receiptAmount > 0 ? Math.min(100, Math.round((r.allocatedAmount - (r.refundedAmount ?? 0)) / r.receiptAmount * 100)) : 0)
const status = ref('')

const rows = ref<RepaymentRow[]>([])
const canEdit = hasPermission('COLLECTION.EDIT')
const loading = ref(false)
const error = ref('')
useFeedback({ errors: [error] })

// the grid's search box: any column containing the text
const query = ref('')
const page = ref(1)
// the customer picker: the customers of the list, by name
const customer = ref(0)
const customers = computed(() => [...new Map(rows.value.map((r) => [r.clientId, r.clientName ?? String(r.clientId)])).entries()]
  .map(([id, name]) => ({ id, name })).sort((a, b) => a.name.localeCompare(b.name)))
const filtered = computed(() => {
  const q = query.value.trim().toLowerCase()
  const mine = rows.value.filter((r) => (!customer.value || r.clientId === customer.value) && (!status.value || r.statusCode === status.value))
  if (!q) return mine
  return mine.filter((r) => [r.repaymentNumber, r.clientName, r.repaymentMethod, r.statusCode, r.glTranSetId, r.transactionDate, r.valueDate,
    String(r.receiptAmount), String(r.allocatedAmount)].some((v) => (v ?? '').toLowerCase().includes(q)))
})
// the totals: money that counts (posted and not reversed) of the customer chosen
const counted = computed(() => rows.value.filter((r) => (!customer.value || r.clientId === customer.value)
  && !['PENDING_APPROVAL', 'CANCELLED', 'REVERSED'].includes(r.statusCode)))
const received = computed(() => counted.value.reduce((t, r) => t + r.receiptAmount, 0))
const refunded = computed(() => counted.value.reduce((t, r) => t + (r.refundedAmount ?? 0), 0))
const used = computed(() => counted.value.reduce((t, r) => t + r.allocatedAmount, 0) - refunded.value)
const pageCount = computed(() => Math.max(1, Math.ceil(filtered.value.length / PAGE_SIZE)))
const pages = computed(() => Array.from({ length: pageCount.value }, (_, i) => i + 1))
const paged = computed(() => filtered.value.slice((page.value - 1) * PAGE_SIZE, page.value * PAGE_SIZE))
const first = computed(() => (filtered.value.length ? (page.value - 1) * PAGE_SIZE + 1 : 0))
const last = computed(() => Math.min(page.value * PAGE_SIZE, filtered.value.length))

onMounted(async () => {
  loading.value = true
  try {
    rows.value = await collectionApi.repayments()
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.ps-tiles { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 14px; margin-bottom: 14px; }
.ps-sel { flex: none; width: min(240px, 100%); }
.ps-search { flex: 1; min-width: 200px; }
.ps-row { cursor: pointer; }
.ps-no { font-weight: 500; color: #2b4c7e; text-decoration: none; }
.ps-sub { font-size: 12.5px; color: #5b6b7b; }
.ps-m { display: inline-flex; gap: 6px; align-items: center; white-space: nowrap; }
.ps-m .fa { color: #2b4c7e; }
.ps-bar { height: 6px; width: 90px; margin: 5px 0 0 auto; background: #eef1f4; border-radius: 3px; overflow: hidden; }
.ps-bar i { display: block; height: 100%; background: #c27a12; }
.ps-go { width: 32px; color: #2b4c7e; }
.fx-sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
@media (max-width: 900px) { .ps-tiles { grid-template-columns: 1fr; } }
</style>
