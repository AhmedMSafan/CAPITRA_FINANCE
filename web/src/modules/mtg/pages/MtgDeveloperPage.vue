<template>
  <!-- Mortgage Workspace › a developer (Ahmed, 1 Jan 2027), as the Consumer Finance Customer Workspace: one compact card (the developer and its
       figures), New Portfolio on the title line, and the Portfolios, Projects and Signatories tabs. The developer's limit and risk level are set
       in CRM (Customer 360 › Real Estate Developer); a portfolio opens its own page. -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'mtg-workspace' }">{{ tr('Mortgage Workspace') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr('Process Developer') }}</b>
        </nav>
        <h1>{{ tr('Developer Workspace') }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink v-if="canEdit && dev?.isActive" :to="{ name: 'mtg-portfolio-new', params: { developerId } }" class="fx-btn fx-btn--teal">
          <span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New Portfolio') }}
        </RouterLink>
        <RouterLink :to="{ name: 'mtg-workspace' }" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to Mortgage Workspace') }}</RouterLink>
      </div>
    </div>

    <section class="fx-card lw-card">
      <div class="lw-who">
        <span class="lw-ic" aria-hidden="true"><span class="fa fa-building-o"></span></span>
        <span class="lw-no" dir="ltr">{{ dev?.developerCode || '—' }}</span>
        <b class="lw-name">{{ dev ? dev.legalNameEn || dev.legalNameAr : (loading ? tr('Loading...') : '—') }}</b>
        <span v-if="dev?.legalNameEn" class="lw-ar" dir="auto">{{ dev.legalNameAr }}</span>
        <span class="lw-chip">{{ tr('COMPANY') }}</span>
        <span class="lw-facts">
          <span>{{ tr('Reg. No.') }} <b>{{ dev?.commercialRegNo || '—' }}</b></span>
          <span>{{ tr('Tax No.') }} <b>{{ dev?.taxRegNo || '—' }}</b></span>
          <span><span class="fa fa-phone" aria-hidden="true"></span> <b dir="ltr">{{ dev?.phoneNo || '—' }}</b></span>
          <span><span class="fa fa-envelope-o" aria-hidden="true"></span> <b>{{ dev?.emailAddress || '—' }}</b></span>
        </span>
      </div>
      <div v-if="dev" class="lw-kpis">
        <div class="lw-kpi"><small>{{ tr('Active portfolios') }}</small><b>{{ active }}</b></div>
        <div class="lw-kpi"><small>{{ tr('Limit') }}</small><b>{{ dev.limit.limit === null ? tr('Not set') : money(dev.limit.limit) }}</b></div>
        <div class="lw-kpi"><small>{{ tr('Used') }}</small><b>{{ money(dev.limit.used) }}</b></div>
        <div class="lw-kpi" :class="{ 'lw-kpi--bad': (dev.limit.left ?? 0) < 0 }"><small>{{ tr('Available') }}</small><b>{{ dev.limit.left === null ? '—' : money(dev.limit.left) }}</b></div>
        <div class="lw-kpi"><small>{{ tr('Outstanding') }}</small><b>{{ money(outstanding) }}</b></div>
      </div>
    </section>

    <section class="fx-card">
      <div class="fc-tabs lw-tabs" role="tablist">
        <button v-for="t in tabs" :key="t.key" type="button" role="tab" class="fc-tab" :aria-selected="tab === t.key" @click="tab = t.key">
          <span class="fa" :class="t.icon" aria-hidden="true"></span>{{ tr(t.label) }}<em>{{ t.count }}</em>
        </button>
      </div>

      <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>

      <div v-else-if="tab === 'portfolios'" class="fx-table-wrap">
        <table v-if="dev?.portfolios.length" class="fx-table gs">
          <thead>
            <tr><th>{{ tr('Portfolio') }}</th><th>{{ tr('Project') }}</th><th>{{ tr('Status') }}</th><th class="fx-r">{{ tr('Amount') }}</th>
              <th>{{ tr('Paid on') }}</th><th class="fx-r">{{ tr('Outstanding') }}</th><th class="fx-r">{{ tr('Actions') }}</th></tr>
          </thead>
          <tbody>
            <tr v-for="p in dev.portfolios" :key="p.portfolioId">
              <td class="lw-num"><RouterLink :to="portfolio(p.portfolioId)">{{ p.portfolioNo }}</RouterLink></td>
              <td>{{ p.project }}</td>
              <td><span class="gs-st" :class="p.statusCode === 'REJECTED' ? 'grey' : 'navy'">{{ tr(p.status) }}</span></td>
              <td class="fx-r">{{ money(p.amount) }}</td>
              <td>{{ p.paidOn ? formatDate(p.paidOn) : '—' }}</td>
              <td class="fx-r">{{ money(p.outstanding) }}</td>
              <!-- FINOVA's row actions (1 Jan 2027): open, start the workflow, load the Excel accounts (its first task) -->
              <td class="fx-r lw-acts">
                <RouterLink :to="portfolio(p.portfolioId)" class="fx-btn fx-btn--sm" :title="tr('View the portfolio')"><span class="fa fa-folder-open-o" aria-hidden="true"></span>{{ tr('Open') }}</RouterLink>
                <button v-if="canEdit && !p.workflowStarted" type="button" class="fx-btn fx-btn--sm fx-btn--teal" @click="askStart(p)"><span class="fa fa-play" aria-hidden="true"></span>{{ tr('Start workflow') }}</button>
                <RouterLink v-if="canEdit && p.workflowStarted" :to="{ name: 'mtg-208', query: { p208_portfolio_id: String(p.portfolioId) } }" class="fx-btn fx-btn--sm">
                  <span class="fa fa-file-excel-o" aria-hidden="true"></span>{{ tr('Load Excel') }}</RouterLink>
                <button v-else-if="canEdit" type="button" class="fx-btn fx-btn--sm" disabled :title="tr('Start the workflow first.')"><span class="fa fa-file-excel-o" aria-hidden="true"></span>{{ tr('Load Excel') }}</button>
              </td>
            </tr>
          </tbody>
        </table>
        <div v-else class="fx-empty"><span class="fa fa-folder-open-o" aria-hidden="true"></span>{{ tr('No portfolios for this developer yet.') }}</div>
      </div>

      <div v-else-if="tab === 'projects'" class="fx-table-wrap">
        <div v-if="canEditData" class="lw-add"><RouterLink :to="{ name: 'mtg-project-new', params: { developerId } }" class="fx-btn fx-btn--teal fx-btn--sm">
          <span class="fa fa-plus" aria-hidden="true"></span>{{ tr('New Project') }}</RouterLink></div>
        <table v-if="dev?.projects.length" class="fx-table gs">
          <thead><tr><th>{{ tr('Project') }}</th><th>{{ tr('Name EN') }}</th><th>{{ tr('Name AR') }}</th><th>{{ tr('Location') }}</th><th>{{ tr('Status') }}</th></tr></thead>
          <tbody>
            <tr v-for="p in dev.projects" :key="p.projectId">
              <td class="lw-num"><RouterLink :to="{ name: 'mtg-project', params: { developerId, projectId: p.projectId } }">{{ p.projectCode }}</RouterLink></td><td>{{ p.nameEn ?? '—' }}</td><td dir="rtl">{{ p.nameAr }}</td><td>{{ p.location ?? '—' }}</td>
              <td><span class="gs-st" :class="p.isActive ? 'navy' : 'grey'">{{ tr(statusOf(p.status).label) }}</span></td>
            </tr>
          </tbody>
        </table>
        <div v-else class="fx-empty"><span class="fa fa-map-marker" aria-hidden="true"></span>{{ tr('No projects yet.') }}</div>
      </div>

      <div v-else class="fx-table-wrap">
        <table v-if="dev?.signatories.length" class="fx-table gs">
          <thead><tr><th>{{ tr('Name') }}</th><th>{{ tr('National ID') }}</th><th>{{ tr('Job title') }}</th><th>{{ tr('Valid from') }}</th><th>{{ tr('Valid to') }}</th><th>{{ tr('Status') }}</th></tr></thead>
          <tbody>
            <tr v-for="s in dev.signatories" :key="s.signatoryId">
              <td>{{ s.name }}</td><td>{{ s.nationalId ?? '—' }}</td><td>{{ s.jobTitle ?? '—' }}</td>
              <td>{{ s.validFrom ? formatDate(s.validFrom) : '—' }}</td><td>{{ s.validTo ? formatDate(s.validTo) : '—' }}</td>
              <td><span class="gs-st" :class="s.isActive ? 'navy' : 'grey'">{{ tr(s.isActive ? 'Active' : 'Inactive') }}</span></td>
            </tr>
          </tbody>
        </table>
        <div v-else class="fx-empty"><span class="fa fa-user-o" aria-hidden="true"></span>{{ tr('No signatories yet.') }}</div>
      </div>
    </section>

    <!-- Start workflow, as on FINOVA's Portfolio Case Board: the documents are confirmed first -->
    <Crm360Dialog v-model:visible="startOpen" :title="`${tr('Start workflow')} · ${starting?.portfolioNo ?? ''}`" icon="fa-play" :busy="busy" :width="520">
      <p class="lw-dlg-p">{{ tr('The first step, Loading Excel Data, goes to the Inbox. Then load the Excel accounts from this row.') }}</p>
      <label class="lw-dlg-chk"><input v-model="docsLoaded" type="checkbox"> {{ tr('All documents are loaded') }}</label>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="startOpen = false">{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="busy || !docsLoaded" @click="start"><span class="fa fa-play" aria-hidden="true"></span>{{ tr('Start workflow') }}</button>
      </template>
    </Crm360Dialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { developersApi, portfolioFormApi, statusOf, type MtgDeveloper } from '../api/developers.api'

const props = defineProps<{ developerId: number }>()
const canEdit = hasPermission('MTG.PORTFOLIO.EDIT')
const canEditData = hasPermission('MTG.MASTER_DATA.EDIT')
const dev = ref<MtgDeveloper | null>(null)
const loading = ref(true)
const route = useRoute()
const tab = ref(String(route.query.tab ?? 'portfolios'))

const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)
const portfolio = (id: number) => ({ name: 'mtg-203', query: { P203_PORTFOLIO_ID: id } })

// a portfolio is active once paid while something is still due on it
const active = computed(() => dev.value?.portfolios.filter((p) => p.paidOn && p.outstanding > 0).length ?? 0)
const outstanding = computed(() => dev.value?.portfolios.reduce((a, p) => a + p.outstanding, 0) ?? 0)
const tabs = computed(() => [
  { key: 'portfolios', label: 'Portfolios', icon: 'fa-folder-open-o', count: dev.value?.portfolios.length ?? 0 },
  { key: 'projects', label: 'Projects', icon: 'fa-map-marker', count: dev.value?.projects.length ?? 0 },
  { key: 'signatories', label: 'Signatories', icon: 'fa-pencil-square-o', count: dev.value?.signatories.length ?? 0 }
])

type Row = MtgDeveloper['portfolios'][number]
const starting = ref<Row | null>(null)
const startOpen = ref(false)
const docsLoaded = ref(false)
const busy = ref(false)
function askStart(p: Row) {
  starting.value = p
  docsLoaded.value = false
  startOpen.value = true
}
async function start() {
  if (!starting.value) return
  busy.value = true
  try {
    await portfolioFormApi.startWorkflow(starting.value.portfolioId)
    showSuccess(tr('The workflow started: load the Excel accounts.'))
    startOpen.value = false
    dev.value = await developersApi.get(props.developerId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}

onMounted(async () => {
  try {
    dev.value = await developersApi.get(props.developerId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.lw-card { padding: 0; margin-bottom: 14px; }
.lw-tabs { margin-bottom: 14px; }
.lw-who { display: flex; flex-wrap: wrap; align-items: center; gap: 6px 12px; padding: 12px 16px; border-bottom: 1px solid var(--fin-line); }
.lw-ic { display: grid; place-items: center; width: 36px; height: 36px; border-radius: 10px; background: #fdf1e6; color: #c46a1c; }
.lw-no { font-size: 12px; font-weight: 600; color: var(--fin-orange-700, #b5651d); }
.lw-name { font-size: 18px; }
.lw-ar { color: var(--fin-muted); font-size: 13px; }
.lw-chip { padding: 3px 9px; border-radius: 999px; background: #f2f4f6; color: #5b6b78; font-size: 11px; font-weight: 600; }
.lw-facts { display: flex; flex-wrap: wrap; gap: 4px 18px; margin-inline-start: auto; font-size: 12.5px; color: var(--fin-muted); }
.lw-facts b { color: var(--fin-ink); font-weight: 600; }
.lw-kpis { display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); }
.lw-kpi { display: flex; flex-direction: column; gap: 2px; padding: 10px 16px; border-inline-end: 1px solid var(--fin-line); }
.lw-kpi:last-child { border-inline-end: 0; }
.lw-kpi small { color: var(--fin-muted); font-size: 12px; }
.lw-kpi b { font-size: 17px; }
.lw-kpi--bad b { color: var(--fin-danger, #b42318); }
.lw-num { white-space: nowrap; }
.lw-acts { white-space: nowrap; }
.lw-acts > * + * { margin-inline-start: 6px; }
.lw-dlg-p { margin: 0 0 14px; color: #5b6b7b; font-size: 14px; }
.lw-dlg-chk { display: flex; align-items: center; gap: 8px; font-size: 14px; color: #10223a; }

.lw-add { display: flex; justify-content: flex-end; padding: 0 16px 10px; }
.lw-num a { font-weight: 500; color: #2b4c7e; }
</style>
