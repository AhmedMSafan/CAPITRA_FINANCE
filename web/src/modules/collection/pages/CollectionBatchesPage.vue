<template>
  <!-- Collection Batches (agreed with Ahmed, 12 Dec 2026, col2-proposed): one row per Apply Bank Results run, with the account its
       cheques were deposited into, what was collected, bounced and rejected, and its GL transaction set. The row opens the batch. -->
  <div class="fx fc std">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-list"></span></span>
        <div><h1>{{ tr('Cheque Collection History') }}</h1></div>
      </div>
      <RouterLink class="fx-btn" :to="{ name: 'collection-cheques' }"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Cheques Collection') }}</RouterLink>
    </div>

    <div class="fx-card">
      <div class="fc-card-head">
        <h2>{{ tr('Cheque Collection History') }} ({{ filtered.length }})</h2>
        <input v-model="query" class="fx-search col-search" type="search" :placeholder="tr('Search...')" :aria-label="tr('Search')" @input="page = 1">
      </div>
      <div class="fx-table-wrap">
        <table class="fx-table cb-t">
          <thead>
            <tr>
              <th>{{ tr('Batch') }}</th><th>{{ tr('Deposited into') }}</th><th class="fx-r">{{ tr('Collected') }}</th><th class="fx-r">{{ tr('Bounced') }}</th>
              <th class="fx-r">{{ tr('Rejected') }}</th><th>{{ tr('GL tran set') }}</th><th>{{ tr('By') }}</th><th><span class="fx-sr">{{ tr('Open') }}</span></th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="b in paged" :key="b.collectionBatchId" tabindex="0" @click="open(b.collectionBatchId)" @keydown.enter="open(b.collectionBatchId)">
              <td><b>{{ b.batchNo }}</b><div class="cb-sub">{{ formatDate(b.batchDate) }} · {{ b.repaymentsCount }} {{ tr(b.repaymentsCount === 1 ? 'customer' : 'customers') }}</div></td>
              <td>{{ b.depositedInto ?? '—' }}</td>
              <td class="fx-r"><template v-if="b.collectedCount"><b class="cb-ok">{{ formatAmount(b.collectedAmount) }}</b><div class="cb-sub">{{ cheques(b.collectedCount) }}</div></template><span v-else class="cb-none">—</span></td>
              <td class="fx-r"><template v-if="b.bouncedCount"><b class="cb-bo">{{ formatAmount(b.bouncedAmount) }}</b><div class="cb-sub">{{ cheques(b.bouncedCount) }}</div></template><span v-else class="cb-none">—</span></td>
              <td class="fx-r"><template v-if="b.rejectedCount"><b class="cb-rj">{{ formatAmount(b.rejectedAmount) }}</b><div class="cb-sub">{{ cheques(b.rejectedCount) }}</div></template><span v-else class="cb-none">—</span></td>
              <td>{{ b.glTranSetId || '—' }}</td>
              <td>{{ b.createdBy || '—' }}</td>
              <td class="cb-go" aria-hidden="true"><span class="fa fa-angle-right"></span></td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
      <div v-else-if="!paged.length" class="fx-empty"><span class="fa fa-list" aria-hidden="true"></span>{{ tr('No data found') }}</div>
      <div v-if="pageCount > 1" class="fc-foot">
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
import '@/shared/styles/grid-style.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { computed, onMounted, ref } from 'vue'
import { useFeedback } from '@/shared/feedback/useFeedback'
import { tr } from '@/shared/layout/language'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { useRouter } from 'vue-router'
import { collectionApi, type CollectionBatch } from '../api/collection.api'

const PAGE_SIZE = 15
const router = useRouter()
const open = (id: number) => router.push({ name: 'collection-batch', params: { collectionBatchId: id } })
const cheques = (n: number) => `${n} ${tr(n === 1 ? 'cheque' : 'cheques')}`

const rows = ref<CollectionBatch[]>([])
const loading = ref(false)
const error = ref('')
useFeedback({ errors: [error] })

const query = ref('')
const page = ref(1)
const filtered = computed(() => {
  const q = query.value.trim().toLowerCase()
  if (!q) return rows.value
  return rows.value.filter((b) => [b.batchNo, b.batchDate, b.glTranSetId, b.createdBy, b.depositedInto, String(b.collectedAmount)]
    .some((v) => (v ?? '').toLowerCase().includes(q)))
})
const pageCount = computed(() => Math.max(1, Math.ceil(filtered.value.length / PAGE_SIZE)))
const pages = computed(() => Array.from({ length: pageCount.value }, (_, i) => i + 1))
const paged = computed(() => filtered.value.slice((page.value - 1) * PAGE_SIZE, page.value * PAGE_SIZE))
const first = computed(() => (filtered.value.length ? (page.value - 1) * PAGE_SIZE + 1 : 0))
const last = computed(() => Math.min(page.value * PAGE_SIZE, filtered.value.length))

onMounted(async () => {
  loading.value = true
  try {
    rows.value = await collectionApi.batches()
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.col-search { flex: 1; min-width: 180px; }
.cb-t tbody tr { cursor: pointer; }
.cb-t tbody tr:hover td { background: #f3f8f8; }
.cb-sub { color: #2b3d4f; font-size: 12.5px; }
.cb-ok { color: #0f6e6e; } .cb-bo { color: #b4570e; } .cb-rj { color: #b4231a; }
.cb-none { color: #8796a5; }
.cb-go { color: #0f6e6e; font-size: 18px; width: 30px; }
.fx-sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
</style>
