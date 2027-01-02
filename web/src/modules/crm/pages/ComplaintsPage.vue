<template>
  <!-- Complaints (28 Dec 2026, RFP 4.I.2; FRA Decision 204/2020): every customer's complaints, the deadline first. The tiles count them; a row
       opens the complaint. A new complaint is recorded on the customer, in Customer 360 > Complaints. -->
  <div class="fx fc std">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-comments-o"></span></span>
        <div><h1>{{ tr('Complaints') }}</h1></div>
      </div>
      <RouterLink class="fx-btn" :to="{ name: 'crm-customers' }"><span class="fa fa-users" aria-hidden="true"></span>{{ tr('Customers') }}</RouterLink>
    </div>

    <div class="cp-tiles">
      <button type="button" class="gs-tile" :class="{ on: filter === 'open' }" @click="setFilter('open')"><small>{{ tr('Open') }}</small><b>{{ data?.open ?? 0 }}</b></button>
      <button type="button" class="gs-tile amber" :class="{ on: filter === 'soon' }" @click="setFilter('soon')"><small>{{ tr('Due in 3 days or less') }}</small><b>{{ data?.dueSoon ?? 0 }}</b></button>
      <button type="button" class="gs-tile red" :class="{ on: filter === 'overdue' }" @click="setFilter('overdue')"><small>{{ tr('Overdue') }}</small><b>{{ data?.overdue ?? 0 }}</b></button>
      <button type="button" class="gs-tile grey" :class="{ on: filter === 'docs' }" @click="setFilter('docs')"><small>{{ tr('Waiting for documents') }}</small><b>{{ data?.waitingDocs ?? 0 }}</b></button>
      <button type="button" class="gs-tile teal" :class="{ on: filter === 'done' }" @click="setFilter('done')"><small>{{ tr('Answered and closed') }}</small><b>{{ (data?.answered ?? 0) + (data?.closed ?? 0) }}</b></button>
    </div>

    <div class="gs-card">
      <div class="gs-tools">
        <select v-model="category" class="fx-select cp-sel" :aria-label="tr('About')" @change="page = 1">
          <option value="">{{ tr('All subjects') }}</option>
          <option v-for="(l, k) in CATEGORIES" :key="k" :value="k">{{ tr(l) }}</option>
        </select>
        <input v-model="query" class="fx-search cp-search" type="search" :placeholder="tr('Search number, customer, finance...')" :aria-label="tr('Search')" @input="page = 1">
      </div>
      <div class="fx-table-wrap">
        <table class="fx-table gs">
          <thead>
            <tr><th>{{ tr('Complaint') }}</th><th>{{ tr('Customer') }}</th><th>{{ tr('Received') }}</th><th>{{ tr('About') }}</th><th>{{ tr('Finance') }}</th>
              <th>{{ tr('Status') }}</th><th>{{ tr('To be decided by') }}</th><th>{{ tr('Handled by') }}</th></tr>
          </thead>
          <tbody>
            <tr v-for="r in paged" :key="r.complaintId" class="cp-row" @click="openOne(r.complaintId)">
              <td><b class="cp-no">{{ r.complaintNumber }}</b><div class="cp-sub">{{ tr(CHANNELS[r.channelCode] ?? r.channelCode) }}<span v-if="r.isEscalatedToFra && r.channelCode !== 'FRA'"> · {{ tr('FRA') }}</span></div></td>
              <td><RouterLink class="cp-cust" :to="{ name: 'crm-customer-workspace', params: { clientId: r.clientId }, query: { tab: 'complaints' } }" @click.stop>{{ r.clientName }}</RouterLink>
                <div class="cp-sub">{{ r.clientNumber }}</div></td>
              <td>{{ formatDate(r.receivedDate) }}</td>
              <td>{{ tr(CATEGORIES[r.categoryCode] ?? r.categoryCode) }}</td>
              <td>{{ r.loanNumber || '—' }}</td>
              <td><span class="gs-st" :class="tone(r)">{{ tr(STATUSES[r.statusCode] ?? r.statusCode) }}</span></td>
              <td><ComplaintDue :row="r" /></td>
              <td>{{ r.assignedTo || '—' }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
      <div v-else-if="!paged.length" class="fx-empty"><span class="fa fa-comments-o" aria-hidden="true"></span>{{ tr('No complaints.') }}</div>
      <div class="fc-foot">
        <span class="fc-muted">{{ tr('Showing') }} {{ first }} {{ tr('to') }} {{ last }} {{ tr('of') }} {{ filtered.length }} {{ tr('entries') }}</span>
        <div class="fc-pager">
          <button type="button" class="fx-btn fx-btn--sm" :disabled="page === 1" :aria-label="tr('Previous')" @click="page--"><span class="fa fa-chevron-left" aria-hidden="true"></span></button>
          <button v-for="p in pages" :key="p" type="button" class="fx-btn fx-btn--sm" :class="{ 'gs-pg-on': p === page }" @click="page = p">{{ p }}</button>
          <button type="button" class="fx-btn fx-btn--sm" :disabled="page === pageCount" :aria-label="tr('Next')" @click="page++"><span class="fa fa-chevron-right" aria-hidden="true"></span></button>
        </div>
      </div>
    </div>

    <ComplaintDialog v-model:visible="showing" :complaint-id="showingId" :can-edit="canEdit" :decide-days="data?.decideDays ?? 14" @changed="load" />
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, ref } from 'vue'
import { showError } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { hasPermission } from '@/shared/auth/session'
import { formatDate } from '@/shared/format/datetime'
import { CATEGORIES, CHANNELS, STATUSES, complaintsApi, type ComplaintList, type ComplaintRow } from '../api/complaints.api'
import ComplaintDialog from '../components/ComplaintDialog.vue'
import ComplaintDue from '../components/ComplaintDue.vue'

const PAGE_SIZE = 15
const canEdit = hasPermission('CRM.EDIT')
const data = ref<ComplaintList | null>(null)
const loading = ref(false)
const filter = ref('open')
const category = ref('')
const query = ref('')
const page = ref(1)
const showing = ref(false)
const showingId = ref<number | null>(null)

function tone(r: ComplaintRow) {
  if (r.statusCode === 'CLOSED') return 'grey'
  if (r.statusCode === 'ANSWERED') return 'teal'
  return r.dueState === 'OVERDUE' ? 'red' : r.dueState === 'DUE_SOON' ? 'amber' : 'navy'
}
const filtered = computed(() => {
  const q = query.value.trim().toLowerCase()
  return (data.value?.rows ?? []).filter((r) => {
    const open = r.statusCode === 'OPEN' || r.statusCode === 'IN_PROGRESS'
    const ok = filter.value === 'open' ? open : filter.value === 'soon' ? r.dueState === 'DUE_SOON' : filter.value === 'overdue' ? r.dueState === 'OVERDUE'
      : filter.value === 'docs' ? r.dueState === 'WAITING_DOCS' : !open
    return ok && (!category.value || r.categoryCode === category.value)
      && (!q || [r.complaintNumber, r.clientName, r.clientNumber, r.loanNumber, r.assignedTo].some((v) => (v ?? '').toLowerCase().includes(q)))
  })
})
const pageCount = computed(() => Math.max(1, Math.ceil(filtered.value.length / PAGE_SIZE)))
const pages = computed(() => Array.from({ length: pageCount.value }, (_, i) => i + 1))
const paged = computed(() => filtered.value.slice((page.value - 1) * PAGE_SIZE, page.value * PAGE_SIZE))
const first = computed(() => (filtered.value.length ? (page.value - 1) * PAGE_SIZE + 1 : 0))
const last = computed(() => Math.min(page.value * PAGE_SIZE, filtered.value.length))

function setFilter(f: string) {
  filter.value = f
  page.value = 1
}
function openOne(id: number) {
  showingId.value = id
  showing.value = true
}
async function load() {
  loading.value = true
  try {
    data.value = await complaintsApi.list(true)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}
onMounted(load)
</script>

<style scoped>
.cp-tiles { display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 14px; margin-bottom: 14px; }
.cp-tiles .gs-tile { text-align: start; font: inherit; cursor: pointer; }
.cp-tiles .gs-tile.on { box-shadow: 0 0 0 2px #2b4c7e inset; }
.fx .gs-tile.red { border-inline-start-color: #c0392b; }
.fx .gs-tile.red b { color: #c0392b; }
.fx .gs-tile.grey { border-inline-start-color: #8a99a8; }
.fx .gs-tile.grey b { color: #5b6b7b; }
.cp-sel { flex: none; width: min(240px, 100%); }
.cp-search { flex: 1; min-width: 200px; }
.cp-row { cursor: pointer; }
.cp-no { font-weight: 500; color: #2b4c7e; }
.cp-cust { color: #10223a; font-weight: 400; text-decoration: none; }
.cp-cust:hover { text-decoration: underline; }
.cp-sub { font-size: 12.5px; color: #5b6b7b; }
@media (max-width: 1000px) { .cp-tiles { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
</style>
