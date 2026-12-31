<template>
  <!-- Mortgage Workspace (Ahmed, 31 Dec 2026), as the Consumer Finance Workspace: one page for the mortgage line, a tab per product.
       Purchased Portfolio: the developers we buy portfolios from, each opening its developer page. Personal Mortgage: the
       individual customers, as consumer finance (not built yet). Subsidized Mortgage Finance is no longer shown. -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-home"></span></span>
        <div>
          <h1>{{ tr('Mortgage Workspace') }}</h1>
          <p>{{ tr(tab === 'PP' ? 'Real estate developers, their portfolios and limits.' : 'Personal mortgage customers, their finances and payments.') }}</p>
        </div>
      </div>
      <div v-if="tab === 'PP'" class="mw-top">
        <RouterLink :to="{ name: 'mtg-201' }" class="fx-btn"><span class="fa fa-briefcase" aria-hidden="true"></span>{{ tr('All portfolios') }}</RouterLink>
        <RouterLink :to="{ name: 'mtg-1' }" class="fx-btn"><span class="fa fa-bar-chart" aria-hidden="true"></span>{{ tr('Portfolio Dashboard') }}</RouterLink>
        <RouterLink v-if="canEdit" :to="{ name: 'mtg-developer-new' }" class="fx-btn mw-new"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New developer') }}</RouterLink>
      </div>
    </div>

    <div class="mw-tabs" role="tablist">
      <button type="button" role="tab" class="mw-tab" :aria-selected="tab === 'PP'" @click="tab = 'PP'">
        <span class="fa fa-building-o" aria-hidden="true"></span>{{ tr('Purchased Portfolio') }}<em>{{ rows.length }}</em></button>
      <button type="button" role="tab" class="mw-tab" :aria-selected="tab === 'PM'" @click="tab = 'PM'">
        <span class="fa fa-user" aria-hidden="true"></span>{{ tr('Personal Mortgage') }}</button>
    </div>

    <template v-if="tab === 'PP'">
      <div class="fx-card fx-card-pad fc-filters">
        <label class="fc-field">
          <span>{{ tr('Developer name') }}</span>
          <input v-model="name" class="fx-search" type="text" :placeholder="tr('Enter developer name...')" @keyup.enter="search">
        </label>
        <label class="fc-field">
          <span>{{ tr('Developer code') }}</span>
          <input v-model="code" class="fx-search" type="text" :placeholder="tr('Enter developer code...')" @keyup.enter="search">
        </label>
        <label class="mw-only"><input v-model="withPortfolios" type="checkbox" @change="page = 1"> {{ tr('Only developers with portfolios') }}</label>
        <div class="fc-filter-actions">
          <button type="button" class="fx-btn fx-btn--teal" @click="search"><span class="fa fa-search" aria-hidden="true"></span>{{ tr('Search') }}</button>
          <button type="button" class="fx-btn" @click="clearFilters"><span class="fa fa-refresh" aria-hidden="true"></span>{{ tr('Clear') }}</button>
        </div>
      </div>

      <div class="fx-card">
        <div class="fc-card-head">
          <h2>{{ tr('Developers') }} ({{ filtered.length }})</h2>
          <span class="fc-muted">{{ tr('Show') }} {{ PAGE_SIZE }} {{ tr('entries per page') }}</span>
        </div>
        <div class="fx-table-wrap">
          <table class="fx-table gs">
            <thead>
              <tr>
                <th class="fc-no">#</th><th>{{ tr('Developer code') }}</th><th>{{ tr('Developer name') }}</th>
                <th class="fx-r">{{ tr('Projects') }}</th><th class="fx-r">{{ tr('Portfolios') }}</th>
                <th class="fx-r">{{ tr('Limit') }}</th><th class="fx-r">{{ tr('Used') }}</th><th class="fx-r">{{ tr('Available') }}</th>
                <th>{{ tr('Status') }}</th><th class="fx-r">{{ tr('Actions') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="(d, i) in paged" :key="d.developerId">
                <td class="fc-no">{{ from + i }}</td>
                <td><RouterLink :to="dev(d.developerId)">{{ d.developerCode }}</RouterLink></td>
                <td>{{ d.name }}</td>
                <td class="fx-r">{{ d.projects || '-' }}</td>
                <td class="fx-r">{{ d.portfolios || '-' }}</td>
                <td class="fx-r">{{ d.limit === null ? tr('Not set') : money(d.limit) }}</td>
                <td class="fx-r">{{ d.used ? money(d.used) : '-' }}</td>
                <td class="fx-r" :class="{ 'mw-bad': d.left !== null && d.left < 0 }">{{ d.left === null ? '-' : money(d.left) }}</td>
                <td>
                  <span class="gs-st" :class="d.isActive ? 'navy' : 'grey'">{{ tr(d.isActive ? 'Active' : 'Inactive') }}</span>
                  <small v-if="d.isPending" class="mw-sub">{{ tr('New limit waits for approval') }}</small>
                </td>
                <td class="fx-r">
                  <RouterLink class="fx-btn fx-btn--teal fx-btn--sm" :to="dev(d.developerId)" :title="tr('Open the developer')">
                    <span class="fa fa-play-circle-o" aria-hidden="true"></span>{{ tr('Process') }}
                  </RouterLink>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
        <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
        <div v-else-if="!paged.length" class="fx-empty"><span class="fa fa-building-o" aria-hidden="true"></span>{{ tr('No developers match the current filters.') }}</div>
        <div class="fc-foot">
          <span class="fc-muted">{{ tr('Showing') }} {{ from }} {{ tr('to') }} {{ to }} {{ tr('of') }} {{ filtered.length }} {{ tr('entries') }}</span>
          <div class="fc-pager">
            <button type="button" class="fx-btn fx-btn--sm" :disabled="page === 1" :aria-label="tr('Previous')" @click="page--"><span class="fa fa-chevron-left" aria-hidden="true"></span></button>
            <button v-for="p in pages" :key="p" type="button" class="fx-btn fx-btn--sm" :class="{ 'fx-btn--teal': p === page }" @click="page = p">{{ p }}</button>
            <button type="button" class="fx-btn fx-btn--sm" :disabled="page === pageCount" :aria-label="tr('Next')" @click="page++"><span class="fa fa-chevron-right" aria-hidden="true"></span></button>
          </div>
        </div>
      </div>
    </template>

    <div v-else class="fx-card mw-soon">
      <span class="fa fa-user-circle-o" aria-hidden="true"></span>
      <b>{{ tr('Personal Mortgage') }}</b>
      <span class="fx-chip fx-chip--warn">{{ tr('Coming soon') }}</span>
      <p>{{ tr('Mortgage finance for individual customers, the same way as consumer finance: customers, their finances and payments.') }}</p>
    </div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, ref } from 'vue'
import { hasPermission } from '@/shared/auth/session'
import { useFeedback } from '@/shared/feedback/useFeedback'
import { tr } from '@/shared/layout/language'
import { developersApi, type MtgDeveloperRow } from '../api/developers.api'

const PAGE_SIZE = 10
const tab = ref<'PP' | 'PM'>('PP')
const canEdit = hasPermission('MTG.MASTER_DATA.EDIT')
const rows = ref<MtgDeveloperRow[]>([])
const loading = ref(false)
const error = ref('')
useFeedback({ errors: [error] })

const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)
const dev = (developerId: number) => ({ name: 'mtg-developer', params: { developerId } })

const name = ref('')
const code = ref('')
const withPortfolios = ref(false)
// the filters apply when Search is pressed (or Enter), as on the Consumer Finance Workspace
const applied = ref({ name: '', code: '' })
const page = ref(1)

const filtered = computed(() => {
  const n = applied.value.name.trim().toLowerCase()
  const c = applied.value.code.trim().toLowerCase()
  return rows.value.filter((d) =>
    (!n || `${d.name} ${d.nameAr ?? ''}`.toLowerCase().includes(n)) &&
    (!c || d.developerCode.toLowerCase().includes(c)) &&
    (!withPortfolios.value || d.portfolios > 0))
})
const pageCount = computed(() => Math.max(1, Math.ceil(filtered.value.length / PAGE_SIZE)))
const pages = computed(() => Array.from({ length: pageCount.value }, (_, i) => i + 1))
const paged = computed(() => filtered.value.slice((page.value - 1) * PAGE_SIZE, page.value * PAGE_SIZE))
const from = computed(() => (filtered.value.length ? (page.value - 1) * PAGE_SIZE + 1 : 0))
const to = computed(() => Math.min(page.value * PAGE_SIZE, filtered.value.length))

function search() {
  applied.value = { name: name.value, code: code.value }
  page.value = 1
}
function clearFilters() {
  name.value = ''
  code.value = ''
  search()
}

onMounted(async () => {
  loading.value = true
  try {
    rows.value = await developersApi.list()
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.mw-top { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; }
.mw-new { background: #e87722; border-color: #e87722; color: #fff; }
.mw-only { display: inline-flex; align-items: center; gap: 6px; align-self: end; height: 40px; font-size: 13px; color: #34495a; white-space: nowrap; }
.mw-sub { display: block; color: #5b6b7b; font-size: 12px; }
.mw-bad { color: #b42318; font-weight: 600; }
.mw-tabs { display: flex; flex-wrap: wrap; gap: 6px; margin-bottom: -6px; border-block-end: 1px solid #d5dde5; }
.mw-tab { display: inline-flex; align-items: center; gap: 8px; padding: 9px 18px; margin-block-end: -1px; border: 1px solid #d5dde5; border-block-end: 0;
  border-start-start-radius: 10px; background: #f1f3f5; color: #34495e; font: inherit; font-size: 14px; font-weight: 500; cursor: pointer; }
.mw-tab:hover { background: #e7ebef; }
.mw-tab[aria-selected=true] { background: #dde3e9; color: #10223a; border-color: #c3ced8; }
.mw-tab .fa { color: #5b6b7b; }
.mw-tab em { font-style: normal; padding: 0 7px; border-radius: 999px; background: #fff; font-size: 11px; color: #34495e; }
.mw-soon { display: flex; flex-direction: column; align-items: center; gap: 10px; padding: 48px 24px; text-align: center; color: #10223a; }
.mw-soon > .fa { font-size: 40px; color: #5b6b7b; }
.mw-soon b { font-size: 18px; }
.mw-soon p { max-width: 520px; margin: 0; color: #5b6b7b; font-size: 14px; }
</style>
