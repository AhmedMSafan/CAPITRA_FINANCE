<template>
  <!-- Purchased Portfolio › Load portfolio data (Ahmed, 1 Jan 2027), CAPITRA's own screen in place of FINOVA's page 208, the first workflow step:
       upload the seller workbook, validate it and fix what the validation finds, then import it. Importing completes the Loading Excel Data task. -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'mtg-workspace' }">{{ tr('Mortgage Workspace') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink v-if="sc" :to="{ name: 'mtg-developer', params: { developerId: sc.developerId }, query: { tab: 'portfolios' } }">{{ tr('Developer Workspace') }}</RouterLink>
          <span v-if="sc" aria-hidden="true">›</span>
          <b>{{ tr('Load portfolio data') }}</b>
        </nav>
        <h1>{{ tr('Load portfolio data') }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink v-if="sc" :to="{ name: 'mtg-203', query: { P203_PORTFOLIO_ID: sc.portfolioId } }" class="fx-btn"><span class="fa fa-folder-open-o" aria-hidden="true"></span>{{ tr('Open the portfolio') }}</RouterLink>
        <RouterLink :to="{ name: 'workflow-inbox' }" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to inbox') }}</RouterLink>
      </div>
    </div>

    <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>

    <template v-else-if="sc">
      <section class="fx-card im-card">
        <div class="im-who">
          <span class="im-ic" aria-hidden="true"><span class="fa fa-file-excel-o"></span></span>
          <span class="im-no" dir="ltr">{{ sc.portfolioNo }}</span>
          <b class="im-name">{{ sc.project }}</b>
          <span class="im-chip">{{ tr(sc.statusName) }}</span>
          <span class="im-facts">
            <span>{{ tr('Developer') }} <b>{{ sc.developer }}</b></span>
            <span>{{ tr('Project code') }} <b>{{ sc.projectCode }}</b></span>
          </span>
        </div>
        <!-- the three steps of the screen -->
        <ol class="im-steps">
          <li v-for="(s, n) in STEPS" :key="s" :class="stepState(n + 1)">
            <span class="im-dot">
              <span v-if="stepState(n + 1) === 'done'" class="fa fa-check" aria-hidden="true"></span><template v-else>{{ n + 1 }}</template>
            </span>
            {{ tr(s) }}
          </li>
        </ol>
      </section>

      <div v-if="!sc.workflowStarted" class="im-msg warn">{{ tr('Start the portfolio\'s workflow first, from the Developer Workspace.') }}</div>

      <div v-else class="im-grid">
        <div class="im-main">
          <!-- upload -->
          <section v-if="loadable" class="fx-card im-box">
            <h3 class="im-h"><span class="fa fa-cloud-upload" aria-hidden="true"></span>{{ tr(result ? 'Upload a corrected workbook' : 'Upload the workbook') }}<small>.xlsx</small></h3>
            <label class="im-drop" :class="{ 'im-drop--on': dragging }" @dragover.prevent="dragging = true" @dragleave="dragging = false" @drop.prevent="drop">
              <input type="file" accept=".xlsx" class="im-file" @change="pick">
              <span class="im-drop-ic" aria-hidden="true"><span class="fa fa-file-excel-o"></span></span>
              <b v-if="file">{{ file.name }}</b>
              <b v-else>{{ tr('Choose the seller workbook or drop it here') }}</b>
              <small>{{ tr('Needs 3 tabs:') }} <span class="im-tab">INVESTORS</span> <span class="im-tab">UNITS</span> <span class="im-tab">ACCOUNTS</span></small>
            </label>
            <div class="im-acts">
              <button type="button" class="fx-btn" @click="formatOpen = true"><span class="fa fa-table" aria-hidden="true"></span>{{ tr('Workbook format') }}</button>
              <button type="button" class="fx-btn fx-btn--teal" :disabled="!file || busy" @click="validate"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Validate') }}</button>
            </div>
          </section>

          <!-- validation results -->
          <section v-if="result && loadable" class="fx-card">
            <div class="im-tools">
              <h3 class="im-h"><span class="fa fa-list-alt" aria-hidden="true"></span>{{ tr('Validation results') }}</h3>
              <div class="im-seg" role="group" :aria-label="tr('Result')">
                <button v-for="f in FILTERS" :key="f.key" type="button" :aria-pressed="filter === f.key" @click="filter = f.key">{{ tr(f.label) }}</button>
              </div>
              <select v-model="sheet" class="im-sel" :aria-label="tr('Sheet')">
                <option value="">{{ tr('All sheets') }}</option>
                <option v-for="s in result.sheets" :key="s.sheet" :value="s.sheet">{{ s.sheet }}</option>
              </select>
            </div>
            <div class="fx-table-wrap">
              <table v-if="rows.length" class="fx-table gs">
                <thead><tr><th>{{ tr('Sheet') }}</th><th class="fx-r">{{ tr('Row') }}</th><th>{{ tr('Code') }}</th><th>{{ tr('Name') }}</th><th>{{ tr('Result') }}</th><th>{{ tr('Message') }}</th></tr></thead>
                <tbody>
                  <tr v-for="r in rows" :key="`${r.sheet}-${r.row}`">
                    <td>{{ r.sheet }}</td><td class="fx-r">{{ r.row }}</td><td>{{ r.code ?? '—' }}</td><td>{{ r.name }}</td>
                    <td :class="{ 'im-bad': !r.valid }">{{ tr(r.valid ? 'Valid' : 'Error') }}</td><td :class="{ 'im-bad': !r.valid }">{{ r.message }}</td>
                  </tr>
                </tbody>
              </table>
              <div v-else class="fx-empty">{{ tr('No rows match this filter.') }}</div>
            </div>
          </section>

          <!-- imported: what is in the portfolio now -->
          <section v-if="!loadable" class="fx-card im-box">
            <h3 class="im-h"><span class="fa fa-database" aria-hidden="true"></span>{{ tr('Now in the portfolio') }}</h3>
            <div class="im-kpis">
              <div><small>{{ tr('Contracts') }}</small><b>{{ sc.kpis.accounts }}</b></div>
              <div><small>{{ tr('Investors') }}</small><b>{{ sc.kpis.investors }}</b></div>
              <div><small>{{ tr('Units') }}</small><b>{{ sc.kpis.units }}</b></div>
              <div><small>{{ tr('Contract value') }}</small><b>{{ money(sc.kpis.contractValue) }}</b></div>
              <div><small>{{ tr('Paid') }}</small><b>{{ money(sc.kpis.paid) }}</b></div>
              <div><small>{{ tr('Outstanding') }}</small><b>{{ money(sc.kpis.outstanding) }}</b></div>
              <div><small>{{ tr('Arrears') }}</small><b :class="{ 'im-bad': sc.kpis.arrears > 0 }">{{ money(sc.kpis.arrears) }}</b></div>
            </div>
            <p v-if="!sc.taskId && sc.lastStatus !== 'IMPORTED'" class="im-note">{{ tr('The Loading Excel Data step is not open for this portfolio.') }}</p>
          </section>
        </div>

        <aside class="im-rail">
          <section class="fx-card im-box">
            <h3 class="im-h"><span class="fa fa-check-square-o" aria-hidden="true"></span>{{ tr('Validation') }}
              <span class="im-state" :class="{ 'im-bad': state === 'Has errors' }">{{ tr(state) }}</span></h3>
            <template v-if="result">
              <ProgressRing :done="result.valid" :total="result.total" :label="tr('valid')">{{ result.valid }} {{ tr('of') }} {{ result.total }} {{ tr('rows are valid') }}</ProgressRing>
              <div v-for="s in result.sheets" :key="s.sheet" class="im-sheet">
                <div class="im-sheet-top"><b>{{ s.sheet }}</b><span>{{ s.valid }} {{ tr('valid') }}<template v-if="s.errors"> · <span class="im-bad">{{ s.errors }} {{ tr('errors') }}</span></template></span></div>
                <div class="im-bar"><i class="v" :style="{ width: share(s.valid, s.total) }"></i><i class="e" :style="{ width: share(s.errors, s.total) }"></i></div>
              </div>
            </template>
            <p v-else class="im-note">{{ tr(loadable ? 'Upload and validate the workbook to see its rows here.' : 'The workbook was imported.') }}</p>
          </section>

          <section v-if="problems.length" class="fx-card im-box">
            <h3 class="im-h"><span class="fa fa-exclamation-triangle im-bad" aria-hidden="true"></span>{{ tr('Most common problems') }}</h3>
            <ul class="im-probs"><li v-for="p in problems" :key="p.msg"><span class="im-bad">{{ p.msg }}</span><em>× {{ p.n }}</em></li></ul>
          </section>

          <section v-if="loadable" class="fx-card im-box">
            <h3 class="im-h"><span class="fa fa-database" aria-hidden="true"></span>{{ tr('Import and complete') }}</h3>
            <ol class="im-list">
              <li>{{ tr('New investors and units are added; existing ones are kept.') }}</li>
              <li>{{ tr('Every contract is added to this portfolio as Selected.') }}</li>
              <li>{{ tr('The portfolio\'s totals are recalculated.') }}</li>
              <li>{{ tr('This workflow step is completed and the status becomes Data Loading Completed.') }}</li>
            </ol>
            <p v-if="!sc.canImport" class="im-note im-bad">{{ tr('The Loading Excel Data task is not in your inbox.') }}</p>
            <div class="im-save-row">
              <button type="button" class="im-save" :disabled="busy || !sc.canImport || result?.status !== 'VALIDATED'" @click="importNow">
                <span class="fa fa-check-circle" aria-hidden="true"></span>{{ tr(sc.approves ? 'Import and approve' : 'Import and complete step') }}
              </button>
            </div>
            <small class="im-note">{{ result?.status === 'VALIDATED' ? `${tr('Ready:')} ${result.valid} ${tr('rows will be imported.')}` : tr('Available once the workbook passes validation.') }}</small>
          </section>
        </aside>
      </div>
    </template>

    <Crm360Dialog v-model:visible="formatOpen" :title="tr('Workbook format')" :subtitle="tr('Row 1 is a header. Columns must be in this order.')" icon="fa-table" :width="820">
      <p v-if="sc" class="im-note">{{ tr('PORTFOLIO_NO and PROJECT_CODE must be') }} <b>{{ sc.portfolioNo }}</b> / <b>{{ sc.projectCode }}</b>.</p>
      <div class="im-fmt">
        <div v-for="(cols, name) in FORMAT" :key="name"><h4>{{ name }}</h4><ol><li v-for="c in cols" :key="c"><code>{{ c }}</code></li></ol></div>
      </div>
      <template #footer><button type="button" class="fx-btn" @click="formatOpen = false">{{ tr('Close') }}</button></template>
    </Crm360Dialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import ProgressRing from '../components/ProgressRing.vue'
import { portfolioApi, type MtgImportScreen, type MtgImportValidation } from '../api/developers.api'

const route = useRoute()
const router = useRouter()
// the workflow task opens the page with p208_portfolio_id in the query; request=VIEW opens it view only
const portfolioId = Number(route.query.p208_portfolio_id ?? route.query.P208_PORTFOLIO_ID ?? 0) || 0
const view = String(route.query.request ?? '').toUpperCase() === 'VIEW'
const sc = ref<MtgImportScreen | null>(null)
const loading = ref(true)
const busy = ref(false)
const file = ref<File | null>(null)
const dragging = ref(false)
const result = ref<MtgImportValidation | null>(null)
const filter = ref<'ALL' | 'ERROR' | 'VALID'>('ALL')
const sheet = ref('')
const formatOpen = ref(false)

const STEPS = ['Upload workbook', 'Validate and fix', 'Import and complete step']
const FILTERS = [{ key: 'ALL', label: 'All' }, { key: 'ERROR', label: 'Errors' }, { key: 'VALID', label: 'Valid' }] as const
const FORMAT = {
  INVESTORS: ['PORTFOLIO_NO', 'PROJECT_CODE', 'INVESTOR_CODE', 'FULL_NAME_AR', 'FULL_NAME_EN', 'NATIONAL_ID', 'DATE_OF_BIRTH (YYYY-MM-DD)', 'PHONE_NO',
    'EMAIL_ADDRESS', 'ADDRESS', 'EMPLOYER_NAME', 'DECLARED_INCOME', 'ACTIVE_FLAG (Y/N)'],
  UNITS: ['PORTFOLIO_NO', 'PROJECT_CODE', 'UNIT_CODE', 'UNIT_TYPE_CODE', 'BUILDING_NO', 'FLOOR_NO', 'UNIT_NO', 'AREA_SQM', 'CONTRACT_VALUE',
    'CURRENT_MARKET_VALUE', 'LICENSE_STATUS', 'ACTIVE_FLAG (Y/N)'],
  ACCOUNTS: ['PORTFOLIO_NO', 'PROJECT_CODE', 'SOURCE_CONTRACT_NO', 'INVESTOR_CODE', 'UNIT_CODE', 'BOOKING_DATE', 'CONTRACT_DATE', 'CONTRACT_VALUE', 'PAID_VALUE',
    'OUTSTANDING_VALUE', 'INSTALLMENT_AMOUNT', 'INSTALLMENT_FREQUENCY', 'LAST_PAYMENT_DATE', 'REGULAR_PAYMENT_MONTHS', 'ARREARS_AMOUNT', 'ACCOUNT_STATUS']
}

const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)
const share = (n: number, of: number) => `${of > 0 ? Math.round((n / of) * 100) : 0}%`

// the workbook can be loaded while the Loading Excel Data step is open and the screen is not opened view only
const imported = computed(() => sc.value?.lastStatus === 'IMPORTED')
const loadable = computed(() => !!sc.value?.taskId && !imported.value && !view)
const state = computed(() => imported.value ? 'Imported' : !result.value ? 'Not run yet' : result.value.status === 'VALIDATED' ? 'Passed' : 'Has errors')
function stepState(n: number) {
  if (imported.value) return 'done'
  const at = !result.value ? 1 : result.value.status === 'ERROR' ? 2 : 3
  return n < at ? 'done' : n === at ? 'now' : ''
}
const rows = computed(() => (result.value?.rows ?? []).filter((r) =>
  (filter.value === 'ALL' || (filter.value === 'ERROR') !== r.valid) && (!sheet.value || r.sheet === sheet.value)))
const problems = computed(() => {
  const count = new Map<string, number>()
  for (const r of result.value?.rows ?? []) if (!r.valid) count.set(r.message, (count.get(r.message) ?? 0) + 1)
  return [...count].map(([msg, n]) => ({ msg, n })).sort((a, b) => b.n - a.n).slice(0, 6)
})

function choose(f: File | null | undefined) {
  if (!f) return
  file.value = f
  result.value = null
}
function pick(e: Event) {
  choose((e.target as HTMLInputElement).files?.[0])
}
function drop(e: DragEvent) {
  dragging.value = false
  choose(e.dataTransfer?.files?.[0])
}

async function load() {
  try {
    if (portfolioId) sc.value = await portfolioApi.importScreen(portfolioId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}

async function validate() {
  if (!file.value) return
  busy.value = true
  try {
    result.value = await portfolioApi.validate(portfolioId, file.value)
    filter.value = result.value.errors ? 'ERROR' : 'ALL'
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}

async function importNow() {
  if (!file.value) return
  busy.value = true
  try {
    const r = await portfolioApi.importWorkbook(portfolioId, file.value)
    showSuccess(`${tr('The workbook was imported and the step completed')} · ${r.imported} ${tr('contracts')}`)
    // done: the portfolio shows where its workflow stands now
    await router.push({ name: 'mtg-203', query: { P203_PORTFOLIO_ID: String(portfolioId) } })
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.im-card { padding: 0; margin-bottom: 14px; }
.im-who { display: flex; flex-wrap: wrap; align-items: center; gap: 6px 12px; padding: 12px 16px; border-bottom: 1px solid var(--fin-line); }
.im-ic { display: grid; place-items: center; width: 36px; height: 36px; border-radius: 10px; background: #fdf1e6; color: #c46a1c; }
.im-no { font-size: 12px; font-weight: 600; color: var(--fin-orange-700, #b5651d); }
.im-name { font-size: 18px; }
.im-chip { padding: 3px 9px; border-radius: 999px; background: #f2f4f6; color: #5b6b78; font-size: 11px; font-weight: 600; }
.im-facts { display: flex; flex-wrap: wrap; gap: 4px 18px; margin-inline-start: auto; font-size: 12.5px; color: var(--fin-muted); }
.im-facts b { color: var(--fin-ink); font-weight: 600; }
.im-steps { display: flex; gap: 0; margin: 0; padding: 12px 16px; list-style: none; }
.im-steps li { flex: 1; display: flex; align-items: center; gap: 10px; color: #6b7b88; font-size: 14px; }
.im-steps li + li::before { content: ''; flex: 0 0 40px; height: 1px; margin-inline-end: 6px; background: #c9d3dc; }
.im-dot { display: grid; place-items: center; flex: 0 0 28px; height: 28px; border-radius: 50%; border: 1px solid #a9b6c3; background: #f4f6f8; font-size: 13px; font-weight: 600; }
.im-steps li.now { color: #10223a; font-weight: 600; }
.im-steps li.now .im-dot { background: #E87722; border-color: #E87722; color: #fff; }
.im-steps li.done { color: #2b4c7e; }
.im-steps li.done .im-dot { background: #2b4c7e; border-color: #2b4c7e; color: #fff; }
.im-grid { display: grid; grid-template-columns: minmax(0, 1fr) 360px; gap: 14px; align-items: start; }
.im-main, .im-rail { display: grid; gap: 14px; }
.im-box { padding: 14px 18px; }
.im-h { display: flex; align-items: center; gap: 8px; margin: 0 0 12px; font-size: 15px; font-weight: 600; color: var(--fin-ink); }
.im-h small { margin-inline-start: auto; color: var(--fin-muted); font-size: 12px; font-weight: 600; }
.im-drop { display: flex; flex-direction: column; align-items: center; gap: 8px; padding: 26px 16px; border: 1px dashed #9fb0c3; border-radius: 10px; background: #f7f9fb; cursor: pointer; text-align: center; }
.im-drop--on, .im-drop:hover { border-color: #2b4c7e; background: #eef3f9; }
.im-file { position: absolute; width: 1px; height: 1px; opacity: 0; }
.im-drop-ic { display: grid; place-items: center; width: 46px; height: 46px; border-radius: 12px; background: #fdf1e6; color: #c46a1c; font-size: 20px; }
.im-drop b { font-size: 15px; color: #10223a; font-weight: 600; }
.im-drop small { color: #5b6b7b; font-size: 12.5px; }
.im-tab { display: inline-block; padding: 1px 8px; border: 1px solid #c9d3dc; border-radius: 6px; background: #fff; font-size: 11.5px; color: #34495e; }
.im-acts { display: flex; justify-content: space-between; margin-top: 12px; }
.im-tools { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; padding: 14px 18px 10px; }
.im-tools .im-h { margin: 0; }
.im-seg { display: inline-flex; margin-inline-start: auto; border: 1px solid #9fb0c3; border-radius: 6px; overflow: hidden; }
.im-seg button { border: 0; background: #fff; padding: 6px 12px; font: inherit; font-size: 13px; color: #34495e; cursor: pointer; }
.im-seg button + button { border-inline-start: 1px solid #9fb0c3; }
.im-seg button[aria-pressed='true'] { background: #2b4c7e; color: #fff; }
.im-sel { height: 32px; border: 1px solid #9fb0c3; border-radius: 6px; background: #f7f9fb; font: inherit; font-size: 13px; padding: 0 8px; }
.im-kpis { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 10px; }
.im-kpis div { display: flex; flex-direction: column; gap: 2px; padding: 10px 12px; border: 1px solid var(--fin-line); border-radius: 8px; }
.im-kpis small { color: var(--fin-muted); font-size: 12px; }
.im-kpis b { font-size: 16px; }
.im-state { margin-inline-start: auto; padding: 2px 9px; border-radius: 999px; background: #f2f4f6; color: #5b6b78; font-size: 11.5px; font-weight: 600; }
.im-sheet { margin-bottom: 10px; }
.im-sheet-top { display: flex; justify-content: space-between; font-size: 13px; color: #5b6b7b; margin-bottom: 4px; }
.im-sheet-top b { color: #10223a; font-weight: 600; }
.im-bar { display: flex; height: 6px; border-radius: 3px; background: #edf1f4; overflow: hidden; }
.im-bar .v { background: #2b4c7e; }
.im-bar .e { background: #c0392b; }
.im-probs { margin: 0; padding: 0; list-style: none; display: grid; gap: 8px; font-size: 13px; }
.im-probs li { display: flex; justify-content: space-between; gap: 10px; }
.im-probs em { font-style: normal; color: #5b6b7b; white-space: nowrap; }
.im-list { margin: 0 0 12px; padding-inline-start: 18px; display: grid; gap: 6px; font-size: 13px; color: #34495e; }
.im-save-row { display: flex; justify-content: flex-end; margin-bottom: 6px; }
.im-save { display: inline-flex; align-items: center; gap: 8px; background: #E87722; color: #fff; border: 0; border-radius: 6px; padding: 10px 20px; font-size: 14px; font-weight: 600; cursor: pointer; }
.im-save:disabled { opacity: .6; cursor: default; }
.im-note { display: block; margin: 0 0 8px; color: #5b6b7b; font-size: 13px; }
.im-msg { padding: 10px 14px; border-radius: 8px; font-size: 14px; }
.im-msg.warn { background: #fff1e6; border: 1px solid #f6c79f; color: #b4560c; }
.im-bad { color: #c0392b; }
.im-fmt { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 14px; }
.im-fmt h4 { margin: 0 0 6px; font-size: 14px; color: #2b4c7e; }
.im-fmt ol { margin: 0; padding-inline-start: 20px; font-size: 12.5px; display: grid; gap: 3px; }
@media (max-width: 1100px) { .im-grid { grid-template-columns: 1fr; } }
</style>
