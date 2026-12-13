<template>
  <!-- Customer Payment Sources (redesigned 14 Dec 2026, payment-sources-preview): the totals, then every source with its method, what
       is used and left, and its status; a row opens the source. New Bank Transfer opens page 7. -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-money"></span></span>
        <div>
          <h1>{{ tr('Customer Payment Sources') }}</h1>
        </div>
      </div>
      <RouterLink v-if="canEdit" class="fx-btn fx-btn--teal" :to="{ name: 'collection-bank-transfer' }">
        <span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New Bank Transfer') }}
      </RouterLink>
    </div>

    <!-- the totals of the sources listed (14 Dec 2026, payment-sources-preview) -->
    <div class="ps-tiles">
      <div class="ps-tile"><i class="fa fa-download t1" aria-hidden="true"></i><div><small>{{ tr('Received') }}</small><b>{{ formatAmount(received) }}</b></div></div>
      <div class="ps-tile"><i class="fa fa-check-circle t2" aria-hidden="true"></i><div><small>{{ tr('Used') }}</small><b>{{ formatAmount(used) }}</b></div></div>
      <div class="ps-tile"><i class="fa fa-hourglass-half t3" aria-hidden="true"></i><div><small>{{ tr('Available') }}</small><b class="ps-left">{{ formatAmount(received - used) }}</b></div></div>
    </div>

    <div class="fx-card">
      <div class="ps-tools">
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
        <table class="fx-table ps-table">
          <thead>
            <tr>
              <th>{{ tr('Source') }}</th>
              <th>{{ tr('Customer') }}</th>
              <th>{{ tr('Method') }}</th>
              <th>{{ tr('Value date') }}</th>
              <th class="fx-r">{{ tr('Amount') }}</th>
              <th class="fx-r">{{ tr('Used') }} · {{ tr('Left') }}</th>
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
              <td class="fx-r">{{ formatAmount(r.allocatedAmount) }} · {{ formatAmount(Math.max(0, r.receiptAmount - r.allocatedAmount)) }}
                <div class="ps-bar"><i :style="{ width: pct(r) + '%' }"></i></div></td>
              <td><span class="ps-st" :class="'s-' + r.statusCode.toLowerCase()">{{ tr(STATUS[r.statusCode] ?? r.statusCode) }}</span></td>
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
          <button v-for="p in pages" :key="p" type="button" class="fx-btn fx-btn--sm" :class="{ 'fx-btn--teal': p === page }" @click="page = p">{{ p }}</button>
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
  ALLOCATED: 'Fully used', CANCELLED: 'Rejected', REVERSAL_PENDING: 'Reversal pending', REVERSED: 'Reversed' }
const METHOD: Record<string, [string, string]> = { BANK_TRANSFER: ['fa-exchange', 'Bank transfer'], CHEQUE: ['fa-file-text-o', 'Collected cheque'],
  CREDIT_BALANCE: ['fa-user', 'Credit balance'], MIXED: ['fa-random', 'Mixed'] }
const pct = (r: RepaymentRow) => (r.receiptAmount > 0 ? Math.min(100, Math.round(r.allocatedAmount / r.receiptAmount * 100)) : 0)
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
const used = computed(() => counted.value.reduce((t, r) => t + r.allocatedAmount, 0))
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
.ps-tiles { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 14px; margin-bottom: 14px; }
.ps-tile { display: flex; gap: 12px; align-items: center; background: #fff; border: 1px solid #e3e8ec; border-radius: 12px; padding: 12px 16px; }
.ps-tile > i { width: 38px; height: 38px; border-radius: 10px; display: grid; place-items: center; font-size: 17px; flex: none; }
.ps-tile .t1 { background: #e6f3f3; color: #0f6e6e; }
.ps-tile .t2 { background: #fff1e6; color: #b4570e; }
.ps-tile .t3 { background: #e7f5ee; color: #146b43; }
.ps-tile small { display: block; color: #2b3d4f; font-size: 13px; }
.ps-tile b { font-size: 20px; color: #10223a; }
.ps-tile b.ps-left { color: #146b43; }
.ps-tools { display: flex; gap: 10px; padding: 14px 16px; border-bottom: 1px solid #e3e8ec; flex-wrap: wrap; }
.ps-sel { flex: none; width: min(240px, 100%); height: 38px; }
.ps-search { flex: 1; min-width: 200px; height: 38px; }
.ps-row { cursor: pointer; }
.ps-row:hover td { background: #f4faf9; }
.ps-no { font-weight: 700; color: #10223a; text-decoration: none; }
.ps-sub { font-size: 12.5px; color: #2b3d4f; }
.ps-m { display: inline-flex; gap: 6px; align-items: center; font-weight: 600; white-space: nowrap; }
.ps-m .fa { color: #0f6e6e; }
.ps-bar { height: 6px; width: 110px; margin: 4px 0 0 auto; background: #e9eef1; border-radius: 4px; overflow: hidden; }
.ps-bar i { display: block; height: 100%; background: #0f6e6e; }
.ps-st { border-radius: 999px; padding: 3px 10px; font-size: 12.5px; font-weight: 700; white-space: nowrap; background: #eef1f4; color: #2b3d4f; }
.ps-st.s-unallocated { background: #e7f5ee; color: #146b43; }
.ps-st.s-partially_allocated { background: #e6f3f3; color: #0f6e6e; }
.ps-st.s-allocated, .ps-st.s-pending_approval, .ps-st.s-reversal_pending { background: #fff1e6; color: #9a4a08; }
.ps-st.s-cancelled, .ps-st.s-reversed { background: #fdecea; color: #b4231a; }
.ps-go { width: 32px; color: #0f6e6e; }
.fx-sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
@media (max-width: 900px) { .ps-tiles { grid-template-columns: 1fr; } }
</style>
