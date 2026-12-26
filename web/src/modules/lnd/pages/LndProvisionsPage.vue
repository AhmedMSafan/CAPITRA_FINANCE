<template>
  <!-- Provisions (Ahmed, 23 Dec 2026): the month-end provision for doubtful finances by bucket and stage, each finance, the runs, and the
       written-off finances (the statement for the auditor). Run now works the provision out for today's business date. -->
  <div class="fx fc std">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-shield"></span></span>
        <div><h1>{{ tr('Provisions') }}</h1></div>
      </div>
      <div class="fx-actions">
        <button v-if="canRun" type="button" class="fx-btn gs-main" :disabled="busy || !!page?.cannotRunReason" :title="page?.cannotRunReason ? tr(page.cannotRunReason) : ''" @click="runNow">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-play'" aria-hidden="true"></span>{{ tr('Run now') }}</button>
      </div>
    </div>

    <section v-if="page" class="pv-tiles">
      <div class="gs-tile"><small>{{ tr('Provision') }}</small><b>{{ formatAmount(page.run?.provisionAmount ?? 0) }}</b></div>
      <div class="gs-tile amber"><small>{{ tr('More provision') }}</small><b>{{ formatAmount(page.run?.chargedAmount ?? 0) }}</b></div>
      <div class="gs-tile teal"><small>{{ tr('Released') }}</small><b>{{ formatAmount(page.run?.releasedAmount ?? 0) }}</b></div>
      <div class="gs-tile"><small>{{ tr('Run of') }}</small><b class="pv-date">{{ page.run ? formatDate(page.run.runDate) : '—' }}</b></div>
    </section>
    <p v-if="page && !page.postsToGl" class="pv-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('"Post the provision to GL" is off: the provision is worked out here for the accountants to book.') }}</p>

    <section class="fx-card gs-card">
      <div class="fc-tabs" role="tablist">
        <button v-for="t in TABS" :key="t.key" type="button" role="tab" class="fc-tab" :aria-selected="tab === t.key" @click="tab = t.key">
          <span class="fa" :class="t.icon" aria-hidden="true"></span>{{ tr(t.label) }}</button>
      </div>
      <div v-if="!page" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
      <template v-else-if="tab === 'summary'">
        <p v-if="!page.run" class="fx-empty">{{ tr('No provisioning run yet. It runs at month-end in End of Day, or now with Run now.') }}</p>
        <template v-else>
          <h3 class="pv-h">{{ tr('By bucket') }}</h3>
          <table class="fx-table gs">
            <thead><tr><th>{{ tr('Bucket') }}</th><th>{{ tr('Days late') }}</th><th class="fx-r">{{ tr('Rate') }}</th><th class="fx-r">{{ tr('Finances') }}</th><th class="fx-r">{{ tr('Base') }}</th><th class="fx-r">{{ tr('Provision') }}</th></tr></thead>
            <tbody>
              <tr v-for="b in page.buckets" :key="b.bucketNo" class="pv-click" :title="tr('Show the finances')" @click="openDrill('bucket', b.bucketNo)">
                <td>{{ b.bucketNo }}</td><td>{{ b.daysLabel }}</td><td class="fx-r">{{ b.ratePct }}%</td><td class="fx-r"><span class="pv-link">{{ b.count }}</span></td>
                <td class="fx-r">{{ formatAmount(b.baseAmount) }}</td><td class="fx-r">{{ formatAmount(b.provisionAmount) }}</td></tr>
              <tr class="pv-tot"><td colspan="3">{{ tr('Total') }}</td><td class="fx-r">{{ sum(page.buckets, 'count') }}</td><td class="fx-r">{{ formatAmount(sum(page.buckets, 'baseAmount')) }}</td>
                <td class="fx-r">{{ formatAmount(sum(page.buckets, 'provisionAmount')) }}</td></tr>
            </tbody>
          </table>
          <h3 class="pv-h">{{ tr('By stage') }}</h3>
          <table class="fx-table gs">
            <thead><tr><th>{{ tr('Stage') }}</th><th>{{ tr('Days late') }}</th><th class="fx-r">{{ tr('Finances') }}</th><th class="fx-r">{{ tr('Base') }}</th><th class="fx-r">{{ tr('Provision') }}</th></tr></thead>
            <tbody>
              <tr v-for="s in page.stages" :key="s.stageNo" class="pv-click" :title="tr('Show the finances')" @click="openDrill('stage', s.stageNo)">
                <td>{{ tr(STAGES[s.stageNo] ?? '') }}</td><td>{{ s.daysLabel }}</td><td class="fx-r"><span class="pv-link">{{ s.count }}</span></td>
                <td class="fx-r">{{ formatAmount(s.baseAmount) }}</td><td class="fx-r">{{ formatAmount(s.provisionAmount) }}</td></tr>
            </tbody>
          </table>
        </template>
      </template>
      <template v-else-if="tab === 'finances'">
        <div class="gs-tools"><input v-model="find" class="fx-search" :placeholder="tr('Find a finance or customer')">
          <button type="button" class="fx-btn" :disabled="!page.rows.length" @click="exportFinances"><span class="fa fa-file-excel-o" aria-hidden="true"></span>{{ tr('Excel') }}</button></div>
        <table class="fx-table gs">
          <thead><tr><th>{{ tr('Finance') }}</th><th>{{ tr('Customer') }}</th><th class="fx-r">{{ tr('Days late') }}</th><th>{{ tr('Oldest unpaid due') }}</th><th>{{ tr('Stage') }}</th><th>{{ tr('Bucket') }}</th>
            <th class="fx-r">{{ tr('Rate') }}</th><th class="fx-r">{{ tr('Base') }}</th><th class="fx-r">{{ tr('Provision') }}</th><th class="fx-r">{{ tr('Before') }}</th><th class="fx-r">{{ tr('Change') }}</th></tr></thead>
          <tbody>
            <tr v-for="r in shown" :key="r.loanId">
              <td><RouterLink :to="{ name: 'lnd-loan', params: { loanId: r.loanId } }">{{ r.loanNumber }}</RouterLink></td><td>{{ r.clientName }}</td>
              <td class="fx-r">{{ r.daysLate }}</td><td>{{ r.oldestDueDate ? formatDate(r.oldestDueDate) : '—' }}</td><td>{{ r.stageNo }}</td><td>{{ r.bucketNo }}</td><td class="fx-r">{{ r.ratePct }}%</td>
              <td class="fx-r">{{ formatAmount(r.baseAmount) }}</td><td class="fx-r">{{ formatAmount(r.requiredAmount) }}</td><td class="fx-r">{{ formatAmount(r.previousAmount) }}</td>
              <td class="fx-r">{{ formatAmount(r.changeAmount) }}</td>
            </tr>
            <tr v-if="!shown.length"><td colspan="11" class="fx-empty">{{ tr('No finances.') }}</td></tr>
          </tbody>
        </table>
      </template>
      <template v-else-if="tab === 'runs'">
        <table class="fx-table gs">
          <thead><tr><th>{{ tr('Run of') }}</th><th>{{ tr('Kind') }}</th><th class="fx-r">{{ tr('Finances') }}</th><th class="fx-r">{{ tr('Provision') }}</th><th class="fx-r">{{ tr('More provision') }}</th>
            <th class="fx-r">{{ tr('Released') }}</th><th>{{ tr('GL') }}</th><th>{{ tr('By') }}</th></tr></thead>
          <tbody>
            <tr v-for="r in page.runs" :key="r.runId">
              <td><span v-if="page.run?.runId === r.runId" class="fs-val pv-on">{{ formatDate(r.runDate) }} · {{ tr('On screen') }}</span>
                <button v-else type="button" class="pv-date-btn" :title="tr('See its figures')" @click="load(r.runId); tab = 'summary'">{{ formatDate(r.runDate) }}</button></td><td><span class="gs-st" :class="r.isMonthEnd ? 'navy' : 'grey'">{{ tr(r.isMonthEnd ? 'Month-end' : 'Run now') }}</span></td>
              <td class="fx-r">{{ r.loansCount }}</td><td class="fx-r">{{ formatAmount(r.provisionAmount) }}</td><td class="fx-r">{{ formatAmount(r.chargedAmount) }}</td>
              <td class="fx-r">{{ formatAmount(r.releasedAmount) }}</td><td><template v-if="r.isGlPosted && r.glTranSetIds">
                <RouterLink v-for="t in r.glTranSetIds.split(',').map((x) => x.trim())" :key="t" class="pv-gl" :to="{ name: 'gl-account-ledger', hash: '#tran=' + encodeURIComponent(t) }"
                  :title="tr('Open the GL entry')">{{ t }}</RouterLink></template><span v-else>{{ tr('Not posted') }}</span></td><td>{{ r.runBy }}</td>
            </tr>
            <tr v-if="!page.runs.length"><td colspan="8" class="fx-empty">{{ tr('No provisioning run yet.') }}</td></tr>
          </tbody>
        </table>
      </template>
      <template v-else>
        <div class="gs-tools"><span class="pv-sub">{{ tr('The statement of written-off finances, with what was recovered since.') }}</span>
          <button type="button" class="fx-btn" :disabled="!page.writtenOff.length" @click="exportWrittenOff"><span class="fa fa-file-excel-o" aria-hidden="true"></span>{{ tr('Excel') }}</button></div>
        <table class="fx-table gs">
          <thead><tr><th>{{ tr('Finance') }}</th><th>{{ tr('Customer') }}</th><th>{{ tr('Written off') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th class="fx-r">{{ tr('Provision used') }}</th>
            <th>{{ tr('Board resolution') }}</th><th class="fx-r">{{ tr('Recovered') }}</th><th>{{ tr('Asked by') }}</th><th>{{ tr('Approved by') }}</th></tr></thead>
          <tbody>
            <tr v-for="w in page.writtenOff" :key="w.loanId">
              <td><RouterLink :to="{ name: 'lnd-loan', params: { loanId: w.loanId } }">{{ w.loanNumber }}</RouterLink></td><td>{{ w.clientName }}</td>
              <td>{{ w.writeOffDate ? formatDate(w.writeOffDate) : '—' }}</td><td class="fx-r">{{ formatAmount(w.totalAmount) }}</td><td class="fx-r">{{ formatAmount(w.provisionUsedAmount) }}</td>
              <td>{{ w.boardResolutionNo ?? '—' }}<template v-if="w.boardResolutionDate"> · {{ formatDate(w.boardResolutionDate) }}</template></td>
              <td class="fx-r">{{ formatAmount(w.recoveredAmount) }}</td><td>{{ w.requestedBy }}</td><td>{{ w.decidedBy ?? '—' }}</td>
            </tr>
            <tr v-if="!page.writtenOff.length"><td colspan="9" class="fx-empty">{{ tr('No written-off finances.') }}</td></tr>
          </tbody>
        </table>
      </template>
    </section>

    <!-- a bucket's or a stage's finances, with their exact days late (Ahmed, 23 Dec 2026) -->
    <Crm360Dialog v-if="drill" :visible="true" :title="drillTitle" :subtitle="drillSub" icon="fa-th-list" :width="1080" @update:visible="drill = null">
      <div class="fx fc std pv-drill">
        <table class="fx-table gs">
          <thead><tr><th>{{ tr('Finance') }}</th><th>{{ tr('Customer') }}</th><th class="fx-r">{{ tr('Days late') }}</th><th>{{ tr('Oldest unpaid due') }}</th>
            <th>{{ tr('Stage') }}</th><th class="fx-r">{{ tr('Base') }}</th><th class="fx-r">{{ tr('Rate') }}</th><th class="fx-r">{{ tr('Provision') }}</th></tr></thead>
          <tbody>
            <tr v-for="r in drillRows" :key="r.loanId">
              <td><RouterLink :to="{ name: 'lnd-loan', params: { loanId: r.loanId } }">{{ r.loanNumber }}</RouterLink></td><td>{{ r.clientName }}</td>
              <td class="fx-r">{{ r.daysLate }}</td><td>{{ r.oldestDueDate ? formatDate(r.oldestDueDate) : '—' }}</td><td>{{ r.stageNo }}</td>
              <td class="fx-r">{{ formatAmount(r.baseAmount) }}</td><td class="fx-r">{{ r.ratePct }}%</td><td class="fx-r">{{ formatAmount(r.requiredAmount) }}</td>
            </tr>
            <tr v-if="!drillRows.length"><td colspan="8" class="fx-empty">{{ tr('No finances.') }}</td></tr>
            <tr v-else class="pv-tot"><td colspan="5">{{ tr('Total') }} · {{ drillRows.length }}</td><td class="fx-r">{{ formatAmount(sum(drillRows, 'baseAmount')) }}</td><td></td>
              <td class="fx-r">{{ formatAmount(sum(drillRows, 'requiredAmount')) }}</td></tr>
          </tbody>
        </table>
      </div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="!drillRows.length" @click="exportDrill"><span class="fa fa-file-excel-o" aria-hidden="true"></span>{{ tr('Excel') }}</button>
        <button type="button" class="fx-btn" @click="drill = null"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Close') }}</button>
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
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { tr } from '@/shared/layout/language'
import { downloadExcel } from '@/shared/export/excel'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { provisionsApi, type ProvisionPage } from '../api/provisions.api'

type Tab = 'summary' | 'finances' | 'runs' | 'written'
const TABS: { key: Tab; label: string; icon: string }[] = [
  { key: 'summary', label: 'By bucket and stage', icon: 'fa-th-list' }, { key: 'finances', label: 'Finances', icon: 'fa-file-text-o' },
  { key: 'runs', label: 'Runs', icon: 'fa-history' }, { key: 'written', label: 'Written-off finances', icon: 'fa-ban' },
]
const STAGES: Record<number, string> = { 1: 'Stage 1 · performing', 2: 'Stage 2 · risk risen', 3: 'Stage 3 · credit-impaired' }
const canRun = hasPermission('LND.LOAN.EDIT')
const tab = ref<Tab>('summary')
const page = ref<ProvisionPage | null>(null)
const busy = ref(false)
const find = ref('')

const shown = computed(() => {
  const q = find.value.trim().toLowerCase()
  return (page.value?.rows ?? []).filter((r) => !q || r.loanNumber.toLowerCase().includes(q) || r.clientName.toLowerCase().includes(q))
})
const sum = <T,>(list: T[], key: keyof T) => list.reduce((t, x) => t + Number(x[key]), 0)

// ---- drill-down: the finances of one bucket or stage, most days late first
const drill = ref<{ kind: 'bucket' | 'stage'; no: number } | null>(null)
const openDrill = (kind: 'bucket' | 'stage', no: number) => { drill.value = { kind, no } }
const drillRows = computed(() => {
  const d = drill.value
  if (!d) return []
  return (page.value?.rows ?? []).filter((r) => r.baseAmount > 0 && (d.kind === 'bucket' ? r.bucketNo : r.stageNo) === d.no)
    .sort((a, b) => b.daysLate - a.daysLate || a.loanNumber.localeCompare(b.loanNumber))
})
const drillTitle = computed(() => {
  const d = drill.value
  if (!d) return ''
  if (d.kind === 'stage') return tr(STAGES[d.no] ?? '')
  const b = page.value?.buckets.find((x) => x.bucketNo === d.no)
  return `${tr('Bucket')} ${d.no} · ${b?.daysLabel ?? ''} ${tr('days late')} · ${b?.ratePct ?? 0}%`
})
const drillSub = computed(() => (page.value?.run ? `${tr('Run of')} ${formatDate(page.value.run.runDate)}` : ''))
function exportDrill() {
  void downloadExcel(drillTitle.value, tr('Provisions'), [
    { header: tr('Finance') }, { header: tr('Customer'), width: 30 }, { header: tr('Days late') }, { header: tr('Oldest unpaid due') }, { header: tr('Stage') },
    { header: tr('Base'), amount: true }, { header: tr('Rate') }, { header: tr('Provision'), amount: true },
  ], drillRows.value.map((r) => [r.loanNumber, r.clientName, r.daysLate, r.oldestDueDate, r.stageNo, r.baseAmount, r.ratePct, r.requiredAmount]))
}

async function load(runId?: number | null) {
  try { page.value = await provisionsApi.get(runId) } catch (e) { showError(e instanceof Error ? e.message : String(e)) }
}
async function runNow() {
  busy.value = true
  try {
    const r = await provisionsApi.run()
    showSuccess(`${tr('Provision worked out:')} ${formatAmount(r.provisionAmount)}`)
    await load()
  } catch (e) {
    showError(e instanceof Error ? e.message : String(e))
  } finally {
    busy.value = false
  }
}
function exportFinances() {
  const p = page.value
  if (!p) return
  void downloadExcel(`Provisions ${p.run?.runDate ?? ''}`, tr('Provisions'), [
    { header: tr('Finance') }, { header: tr('Customer'), width: 30 }, { header: tr('Days late') }, { header: tr('Oldest unpaid due') }, { header: tr('Stage') },
    { header: tr('Bucket') }, { header: tr('Rate') }, { header: tr('Base'), amount: true }, { header: tr('Provision'), amount: true }, { header: tr('Before'), amount: true },
    { header: tr('Change'), amount: true },
  ], p.rows.map((r) => [r.loanNumber, r.clientName, r.daysLate, r.oldestDueDate, r.stageNo, r.bucketNo, r.ratePct, r.baseAmount, r.requiredAmount, r.previousAmount,
    r.changeAmount]))
}
function exportWrittenOff() {
  const p = page.value
  if (!p) return
  void downloadExcel('Written-off finances', tr('Written-off finances'), [
    { header: tr('Finance') }, { header: tr('Customer'), width: 30 }, { header: tr('Written off') }, { header: tr('Amount'), amount: true },
    { header: tr('Provision used'), amount: true }, { header: tr('Board resolution') }, { header: tr('Resolution date') }, { header: tr('Recovered'), amount: true },
    { header: tr('Reason'), width: 40 }, { header: tr('Asked by') }, { header: tr('Approved by') },
  ], p.writtenOff.map((w) => [w.loanNumber, w.clientName, w.writeOffDate, w.totalAmount, w.provisionUsedAmount, w.boardResolutionNo, w.boardResolutionDate,
    w.recoveredAmount, w.reason, w.requestedBy, w.decidedBy]))
}
onMounted(() => load())
</script>

<style scoped>
.pv-tiles { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px; margin-bottom: 12px; }
.pv-date { font-size: 20px !important; }
.pv-note { display: flex; gap: 8px; align-items: center; margin: 0 0 12px; padding: 8px 12px; border: 1px solid #f6c79f; border-radius: 8px; background: #fff1e6; color: #b4560c; font-size: 13px; }
.pv-h { margin: 16px 14px 8px; padding-left: 8px; border-left: 3px solid #2b4c7e; font-size: 14px; font-weight: 500; color: #2b4c7e; }
.pv-tot td { font-weight: 600; }
.pv-click { cursor: pointer; }
.pv-link { color: #2b4c7e; text-decoration: underline; text-underline-offset: 3px; }
.pv-drill { margin: 0; }
.pv-gl { display: block; color: #2b4c7e; text-decoration: underline; text-underline-offset: 3px; }
.pv-date-btn { border: 0; background: none; padding: 0; font: inherit; color: #2b4c7e; text-decoration: underline; text-underline-offset: 3px; cursor: pointer; }
.pv-on { min-height: 0; padding: 3px 10px; font-size: 13px; }
.pv-sub { align-self: center; color: #5b6b7b; font-size: 13px; }
.gs-tools .fx-search { max-width: 360px; }
.gs-tools .fx-btn { margin-inline-start: auto; }
</style>
