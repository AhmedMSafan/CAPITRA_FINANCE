<template>
  <!-- Collections Worklist (agreed with Ahmed, 16 Dec 2026, Preview 8): every overdue finance, by days late. A row opens the customer
       collection page. A supervisor assigns the selected rows to a collector. -->
  <div class="fx cl">
    <div class="cl-head">
      <div class="cl-hic" aria-hidden="true"><span class="fa fa-list-alt"></span></div>
      <div>
        <h1>{{ tr('Collections Worklist') }}</h1>
        <div class="cl-hsub">{{ tr('Every overdue finance, by days late. Open a row to log a contact or a promise to pay.') }}</div>
      </div>
      <RouterLink class="cl-btn" style="margin-left:auto" :to="{ name: 'collections-dashboard' }"><span class="fa fa-bar-chart" aria-hidden="true"></span>{{ tr('Dashboard') }}</RouterLink>
    </div>

    <div class="cl-tiles cl-tiles--6">
      <div class="cl-tile cl-n"><div class="cl-ti"><span class="fa fa-folder-open-o"></span></div><div><small>{{ tr('Overdue finances') }}</small><b>{{ overdueRows.length }}</b></div></div>
      <div class="cl-tile cl-br"><div class="cl-ti"><span class="fa fa-money"></span></div><div><small>{{ tr('Overdue amount') }}</small><b>{{ formatAmount(total) }}</b></div></div>
      <div class="cl-tile cl-n"><div class="cl-ti"><span class="fa fa-bell-o"></span></div><div><small>{{ tr('Due soon') }}</small><b>{{ rows.length - overdueRows.length }}</b></div></div>
      <div class="cl-tile cl-g"><div class="cl-ti"><span class="fa fa-handshake-o"></span></div><div><small>{{ tr('Promises due today') }}</small><b>{{ data?.promisesDueToday ?? 0 }}</b></div></div>
      <div class="cl-tile cl-r"><div class="cl-ti"><span class="fa fa-chain-broken"></span></div><div><small>{{ tr('Broken promises') }}</small><b>{{ data?.brokenPromises ?? 0 }}</b></div></div>
      <div class="cl-tile cl-a"><div class="cl-ti"><span class="fa fa-user-times"></span></div><div><small>{{ tr('Not assigned') }}</small><b>{{ data?.notAssigned ?? 0 }}</b></div></div>
    </div>

    <!-- the finances assigned to collectors, and the ones not assigned yet on their own tab (17 Dec 2026); a collector sees only theirs -->
    <div class="cl-tabs" role="tablist">
      <button type="button" role="tab" :aria-selected="tab === 'assigned'" :class="{ on: tab === 'assigned' }" @click="setTab('assigned')">
        <span class="fa fa-user" aria-hidden="true"></span>{{ tr(data?.canAssign ? 'Assigned' : 'My finances') }} · {{ assignedCount }}
      </button>
      <button type="button" role="tab" :aria-selected="tab === 'none'" :class="{ on: tab === 'none' }" @click="setTab('none')">
        <span class="fa fa-user-times" aria-hidden="true"></span>{{ tr('Not assigned') }} · {{ data?.notAssigned ?? 0 }}
      </button>
      <!-- every settlement, also of closed finances (17 Dec 2026, Preview 17); a collector sees those of their finances -->
      <button type="button" role="tab" :aria-selected="tab === 'settlements'" :class="{ on: tab === 'settlements' }" @click="setTab('settlements')">
        <span class="fa fa-balance-scale" aria-hidden="true"></span>{{ tr('Settlements') }} · {{ settlements.length }}
      </button>
      <!-- field visits (Collections Phase 3 B, 18 Dec 2026): a collector's own, a supervisor's every collector's -->
      <button type="button" role="tab" :aria-selected="tab === 'visits'" :class="{ on: tab === 'visits' }" @click="setTab('visits')">
        <span class="fa fa-map-marker" aria-hidden="true"></span>{{ tr(data?.canAssign ? 'Visits' : 'My visits') }} · {{ visits.filter((v) => v.statusCode === 'PLANNED').length }}
      </button>
    </div>
    <div v-if="tab === 'none' && data && !data.canAssign" class="cl-note">
      <span class="fa fa-lock" aria-hidden="true"></span> {{ tr('View only. A Collections supervisor assigns finances.') }}
    </div>

    <CollectionVisitsList v-if="tab === 'visits'" :visits="visits" :today="data?.today ?? ''" :can-record="true" @changed="load" />

    <div v-else-if="tab === 'settlements'" class="cl-card">
      <div class="cl-bar">
        <select v-model="stlStatus" class="cl-in" :aria-label="tr('Status')">
          <option value="">{{ tr('Status') }}: {{ tr('all') }}</option>
          <option v-for="(n, code) in settlementNames" :key="code" :value="code">{{ tr(n) }}</option>
        </select>
        <input v-model="query" class="cl-in" type="search" style="margin-left:auto;width:320px" :placeholder="tr('Search customer or finance')" :aria-label="tr('Search')">
      </div>
      <div class="fx-table-wrap">
        <table class="cl-t">
          <thead>
            <tr>
              <th>{{ tr('Finance') }}</th><th>{{ tr('Customer') }}</th><th>{{ tr('Proposed') }}</th><th class="cl-rr">{{ tr('To pay') }}</th>
              <th class="cl-rr">{{ tr('Waived') }}</th><th>{{ tr('Pay by') }}</th><th>{{ tr('Status') }}</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="s in stlFiltered" :key="s.settlementId" class="cl-go" @click="openCase(s.loanId)">
              <td><RouterLink :to="{ name: 'collection-case', params: { loanId: s.loanId }, query: { tab: 'settlement' } }" @click.stop>{{ s.loanNumber }}</RouterLink></td>
              <td>{{ s.clientName }}</td>
              <td>{{ formatDate(s.proposedDate) }} · {{ s.proposedByName }}</td>
              <td class="cl-rr"><b>{{ formatAmount(s.settlementAmount) }}</b></td>
              <td class="cl-rr">{{ formatAmount(s.waiveAmount) }}</td>
              <td>{{ formatDate(s.payByDate) }}</td>
              <td><span class="cl-b" :class="settlementRowClass[s.statusCode]">{{ tr(settlementNames[s.statusCode] ?? s.statusCode) }}</span></td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="loading" class="cl-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span> {{ tr('Loading...') }}</div>
      <div v-else-if="!stlFiltered.length" class="cl-empty">{{ tr('No settlements') }}</div>
      <div class="cl-foot">
        <span class="cl-sub" style="margin-left:auto">{{ tr('Newest first · a line opens the finance\'s collection page, also when it is closed') }}</span>
      </div>
    </div>

    <div v-else class="cl-card">
      <div class="cl-bar">
        <button type="button" class="cl-chip" :class="{ on: !bucket }" @click="bucket = ''">{{ tr('All') }} {{ tabRows.length }}</button>
        <button v-for="b in tabBuckets" :key="b.bucket" type="button" class="cl-chip" :class="{ on: bucket === b.bucket }" @click="bucket = b.bucket">
          {{ b.bucket === DUE_SOON ? tr(DUE_SOON) : `${b.bucket} ${tr('days')}` }} · {{ b.count }}
        </button>
        <span style="width:10px"></span>
        <select v-if="data?.canAssign && tab === 'assigned'" v-model="collector" class="cl-in" :aria-label="tr('Collector')">
          <option value="">{{ tr('Collector') }}: {{ tr('all') }}</option>
          <option v-for="c in data?.collectors ?? []" :key="c.userName" :value="c.userName">{{ c.name }}</option>
        </select>
        <select v-model="show" class="cl-in" :aria-label="tr('Show')">
          <option value="all">{{ tr('Show') }}: {{ tr('all') }}</option>
          <option value="today">{{ tr('Promise due today') }}</option>
          <option value="broken">{{ tr('Broken promise') }}</option>
        </select>
        <input v-model="query" class="cl-in" type="search" style="margin-left:auto;width:260px" :placeholder="tr('Search customer, finance or mobile')" :aria-label="tr('Search')">
      </div>
      <div class="fx-table-wrap">
        <table class="cl-t">
          <thead>
            <tr>
              <th v-if="data?.canAssign"><input type="checkbox" :checked="allChecked" :aria-label="tr('Select all')" @change="toggleAll"></th>
              <th>{{ tr('Finance') }}</th><th>{{ tr('Customer') }}</th><th>{{ tr('Days late') }}</th><th class="cl-rr">{{ tr('Overdue') }}</th>
              <th>{{ tr('Last contact') }}</th><th>{{ tr('Promise to pay') }}</th><th>{{ tr('Collector') }}</th><th>{{ tr('Next action') }}</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="r in filtered" :key="r.loanId" :style="r.promiseStatus === 'BROKEN' ? 'background:#fff8f6' : ''">
              <td v-if="data?.canAssign"><input v-model="selected" type="checkbox" :value="r.loanId" :aria-label="r.loanNumber"></td>
              <td>
                <RouterLink :to="{ name: 'collection-case', params: { loanId: r.loanId } }">{{ r.loanNumber }}</RouterLink>
                <div class="cl-sub">{{ [r.goods, r.supplier].filter(Boolean).join(' · ') || '—' }}</div>
              </td>
              <td>{{ r.clientName }} <span v-if="r.inLegal" class="cl-b cl-pb">{{ tr('In legal') }}</span><span v-else-if="r.legalClosedReason" class="cl-b cl-sx">{{ tr('Legal closed') }} · {{ tr(r.legalClosedReason) }}</span><span v-if="r.hardshipUntil" class="cl-b cl-hs">{{ tr('Hardship') }} · {{ tr('until') }} {{ formatDate(r.hardshipUntil) }}</span><span v-if="r.repossessionStatus" class="cl-b cl-sp">{{ tr(r.repossessionStatus === 'TAKEN' ? 'Goods repossessed' : r.repossessionStatus === 'APPROVED' ? 'Repossession approved' : 'Repossession waiting for approval') }}</span><div class="cl-sub">{{ r.mobile || '—' }}</div></td>
              <td v-if="r.dueInDays != null"><span class="cl-b cl-po">{{ tr(DUE_SOON) }}</span><div class="cl-sub">{{ dueIn(r.dueInDays) }}</div></td>
              <td v-else><span class="cl-b" :class="bucketClass(r.bucket)">{{ r.bucket }}</span> {{ r.daysLate }}</td>
              <td class="cl-rr"><b>{{ formatAmount(r.overdueAmount) }}</b>
                <div class="cl-sub">{{ r.overdueBills }} {{ tr(r.overdueBills === 1 ? 'bill' : 'bills') }}{{ r.dueInDays != null ? ` ${tr('due')}` : '' }}</div></td>
              <td>
                <template v-if="r.lastContactAt">{{ dm(r.lastContactAt) }} · {{ tr(channelNames[r.lastContactChannel ?? ''] ?? '') }}<div class="cl-sub">{{ tr(outcomeNames[r.lastContactOutcome ?? ''] ?? '') }}</div></template>
                <span v-else class="cl-sub">—</span>
              </td>
              <td>
                <template v-if="r.promiseStatus"><span class="cl-b" :class="promiseClass[r.promiseStatus]">{{ tr(promiseNames[r.promiseStatus] ?? r.promiseStatus) }}</span>
                  <div class="cl-sub">{{ formatAmount(r.promiseAmount) }} · {{ dm(r.promiseDate) }}</div></template>
                <span v-else class="cl-sub">—</span>
              </td>
              <td><template v-if="r.collector">{{ r.collectorName }}</template><span v-else class="cl-b cl-na">{{ tr('Not assigned') }}</span></td>
              <td>
                <template v-if="r.nextActionDate">
                  <b v-if="r.nextActionDate < (data?.today ?? '')" class="cl-hot">{{ tr('Overdue') }}</b>
                  <b v-else-if="r.nextActionDate === data?.today" class="cl-hot">{{ tr('Today') }}</b>
                  <template v-else>{{ dm(r.nextActionDate) }}</template>
                  <div class="cl-sub">
                    <template v-if="r.nextActionDate < (data?.today ?? '')">{{ tr('since') }} {{ dm(r.nextActionDate) }} · </template>{{ tr(actionNames[r.nextActionCode ?? ''] ?? '') }}
                  </div>
                </template>
                <span v-else class="cl-sub">—</span>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="loading" class="cl-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span> {{ tr('Loading...') }}</div>
      <div v-else-if="!filtered.length" class="cl-empty">{{ tr(tab === 'none' ? 'No finances waiting to be assigned' : 'No overdue finances') }}</div>
      <div class="cl-foot">
        <template v-if="data?.canAssign">
          <span class="cl-sub">{{ selected.length }} {{ tr('selected') }}</span>
          <select v-model="assignTo" class="cl-in" :aria-label="tr('Assign to')">
            <option value="">{{ tr('Assign to') }}…</option>
            <option v-for="c in data.collectors" :key="c.userName" :value="c.userName">{{ tr('Assign to') }}: {{ c.name }}</option>
          </select>
          <button type="button" class="cl-btn cl-btn--pri" :disabled="!selected.length || !assignTo || saving" @click="assign">
            <span class="fa fa-user-plus" aria-hidden="true"></span>{{ tr('Assign') }}
          </button>
          <!-- the assignment rules now, as End of Day does each night (Collections Phase 3 A) -->
          <button v-if="tab === 'none'" type="button" class="cl-btn" :disabled="saving || !(data?.notAssigned ?? 0)" @click="autoAssign">
            <span class="fa fa-random" aria-hidden="true"></span>{{ tr('Assign automatically now') }}
          </button>
        </template>
        <span class="cl-sub" style="margin-left:auto">{{ tr('Sorted: broken promises first, then next action date, then days late') }}</span>
      </div>
    </div>
    <div class="cl-note">
      <span class="fa fa-info-circle" aria-hidden="true"></span>
      {{ tr('Days late and buckets come from the CF Line parameters\' bucket days. A promise is marked Kept automatically when payments from its date on reach its amount, Broken the day after its date if not.') }}
    </div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import './collections.css'
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { useFeedback } from '@/shared/feedback/useFeedback'
import { tr } from '@/shared/layout/language'
import { formatAmount } from '@/shared/format/money'
import { formatDate } from '@/shared/format/datetime'
import {
  actionNames, bucketClass, DUE_SOON, dueIn, channelNames, collectionsApi, dm, outcomeNames, promiseClass, promiseNames, settlementNames,
  settlementRowClass, type ColSettlementRow, type ColWorklist
} from '../api/collections.api'
import { phase3Api, type ColVisit } from '../api/phase3.api'
import CollectionVisitsList from './CollectionVisitsList.vue'

const data = ref<ColWorklist | null>(null)
const loading = ref(false)
const saving = ref(false)
const error = ref('')
const notice = ref('')
useFeedback({ errors: [error], notices: [notice] })

const bucket = ref('')
const collector = ref('')
const show = ref('all')
const query = ref('')
const selected = ref<number[]>([])
const assignTo = ref('')

const rows = computed(() => data.value?.rows ?? [])
type Tab = 'assigned' | 'none' | 'settlements' | 'visits'
const tab = ref<Tab>('assigned')
const setTab = (t: Tab) => {
  tab.value = t
  bucket.value = ''
  collector.value = ''
  selected.value = []
}
const assignedCount = computed(() => rows.value.filter((r) => r.collector).length)
const tabRows = computed(() => rows.value.filter((r) => (tab.value === 'none' ? !r.collector : !!r.collector)))
const tabBuckets = computed(() => (data.value?.buckets ?? []).map((b) => ({ bucket: b.bucket, count: tabRows.value.filter((r) => r.bucket === b.bucket).length }))
  .filter((b) => b.count > 0))
// the tiles count overdue finances only; Due soon has its own tile
const overdueRows = computed(() => rows.value.filter((r) => r.dueInDays == null))
const total = computed(() => overdueRows.value.reduce((s, r) => s + r.overdueAmount, 0))
const filtered = computed(() => {
  const q = query.value.trim().toLowerCase()
  const today = data.value?.today
  return tabRows.value.filter((r) =>
    (!bucket.value || r.bucket === bucket.value)
    && (!collector.value || r.collector === collector.value)
    && (show.value !== 'today' || (r.promiseStatus === 'OPEN' && r.promiseDate === today))
    && (show.value !== 'broken' || r.promiseStatus === 'BROKEN')
    && (!q || [r.loanNumber, r.clientName, r.mobile, (r.mobile ?? '').replace(/\D/g, '')].some((v) => (v ?? '').toLowerCase().includes(q))))
})
const router = useRouter()
const settlements = ref<ColSettlementRow[]>([])
const stlStatus = ref('')
const stlFiltered = computed(() => {
  const q = query.value.trim().toLowerCase()
  return settlements.value.filter((s) => (!stlStatus.value || s.statusCode === stlStatus.value)
    && (!q || [s.loanNumber, s.clientName].some((v) => v.toLowerCase().includes(q))))
})
const openCase = (loanId: number) => router.push({ name: 'collection-case', params: { loanId }, query: { tab: 'settlement' } })
const allChecked = computed(() => filtered.value.length > 0 && filtered.value.every((r) => selected.value.includes(r.loanId)))
const toggleAll = () => {
  selected.value = allChecked.value ? [] : filtered.value.map((r) => r.loanId)
}

async function load() {
  loading.value = true
  try {
    const [w, s, v] = await Promise.all([collectionsApi.worklist(), collectionsApi.settlementList(), phase3Api.myVisits()])
    data.value = w
    settlements.value = s
    visits.value = v
    selected.value = []
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  } finally {
    loading.value = false
  }
}

async function assign() {
  saving.value = true
  try {
    notice.value = tr((await collectionsApi.assign(selected.value, assignTo.value)).message)
    await load()
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  } finally {
    saving.value = false
  }
}

// Collections Phase 3 (18 Dec 2026): field visits, and the assignment rules run now
const visits = ref<ColVisit[]>([])
async function autoAssign() {
  saving.value = true
  try {
    notice.value = tr((await phase3Api.autoAssign()).message)
    await load()
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  } finally {
    saving.value = false
  }
}

onMounted(load)
</script>
