<template>
  <!-- Purchased Portfolio › Portfolio valuation (Ahmed, 2 Jan 2027), CAPITRA's own screen in place of FINOVA's page 401: record the independent
       valuations with their reports, check the values against the deal, then complete the step. Done, it opens the portfolio. -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'mtg-workspace' }">{{ tr('Mortgage Workspace') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink v-if="sc" :to="{ name: 'mtg-developer', params: { developerId: sc.developerId }, query: { tab: 'portfolios' } }">{{ tr('Developer Workspace') }}</RouterLink>
          <span v-if="sc" aria-hidden="true">›</span>
          <b>{{ tr('Portfolio valuation') }}</b>
        </nav>
        <h1>{{ tr('Portfolio valuation') }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink v-if="sc" :to="portfolioLink" class="fx-btn"><span class="fa fa-folder-open-o" aria-hidden="true"></span>{{ tr('Open the portfolio') }}</RouterLink>
        <RouterLink :to="{ name: 'workflow-inbox' }" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to inbox') }}</RouterLink>
      </div>
    </div>

    <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>

    <template v-else-if="sc">
      <section class="fx-card vl-card">
        <div class="vl-who">
          <span class="vl-ic" aria-hidden="true"><span class="fa fa-line-chart"></span></span>
          <span class="vl-no" dir="ltr">{{ sc.portfolioNo }}</span>
          <b class="vl-name">{{ sc.project }}</b>
          <span class="vl-chip">{{ tr(sc.statusName) }}</span>
          <span class="vl-facts"><span>{{ tr('Developer') }} <b>{{ sc.developer }}</b></span></span>
        </div>
      </section>

      <div v-if="!editable" class="vl-msg">{{ tr(view ? 'View only: decisions are made from the workflow task.' : 'The Portfolio Valuation step of this portfolio is not open.') }}</div>

      <div class="vl-grid">
        <div class="vl-main">
          <section class="fx-card">
            <div class="vl-tools">
              <h3 class="vl-h"><span class="fa fa-line-chart" aria-hidden="true"></span>{{ tr('Valuations') }} <em class="vl-count">{{ sc.valuations.length }}</em></h3>
              <button v-if="editable" type="button" class="fx-btn fx-btn--teal vl-end" @click="openForm(null)"><span class="fa fa-plus" aria-hidden="true"></span>{{ tr('Add valuation') }}</button>
            </div>
            <div class="fx-table-wrap">
              <table v-if="sc.valuations.length" class="fx-table gs">
                <thead><tr><th>{{ tr('Valuation') }}</th><th>{{ tr('Scope') }}</th><th>{{ tr('Date') }}</th><th class="fx-r">{{ tr('Market value') }}</th>
                  <th class="fx-r">{{ tr('Recommended value') }}</th><th class="fx-r">{{ tr('Completion') }}</th><th>{{ tr('Report') }}</th><th v-if="editable"></th></tr></thead>
                <tbody>
                  <tr v-for="v in sc.valuations" :key="v.valuationId">
                    <td>{{ tr(v.typeName) }}<small class="vl-sub">{{ v.valuerName }}<template v-if="v.valuerRegistrationNo"> · {{ v.valuerRegistrationNo }}</template></small></td>
                    <td>{{ v.unitCode ?? tr('Whole project') }}</td>
                    <td class="vl-num">{{ v.valuationDate ? formatDate(v.valuationDate) : '—' }}</td>
                    <td class="fx-r">{{ v.marketValue === null ? '—' : money(v.marketValue) }}</td>
                    <td class="fx-r">{{ v.recommendedValue === null ? '—' : money(v.recommendedValue) }}</td>
                    <td class="fx-r">{{ v.completionPct === null ? '—' : `${v.completionPct}%` }}</td>
                    <td>
                      <button v-if="v.reportDocumentId" type="button" class="vl-link" @click="openReport(v.valuationId)"><span class="fa fa-file-text-o" aria-hidden="true"></span>{{ v.reportName ?? tr('Report') }}</button>
                      <span v-else class="vl-wait">{{ tr('Not attached yet') }}</span>
                    </td>
                    <td v-if="editable" class="vl-acts">
                      <button type="button" class="fx-btn fx-btn--sm" @click="openForm(v)">{{ tr('Edit') }}</button>
                      <button type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="remove(v.valuationId)">{{ tr('Delete') }}</button>
                    </td>
                  </tr>
                </tbody>
              </table>
              <div v-else class="fx-empty"><span class="fa fa-line-chart" aria-hidden="true"></span>{{ tr('No valuations recorded yet. Start with Add valuation.') }}</div>
            </div>
          </section>
        </div>

        <aside class="vl-rail">
          <section class="fx-card vl-box">
            <h3 class="vl-h"><span class="fa fa-tasks" aria-hidden="true"></span>{{ tr('Progress') }}</h3>
            <ProgressRing :done="progress.filter((x) => x.ok).length" :total="progress.length" :label="tr('done')">
              {{ tr(sc.valuations.length ? 'You can complete the step.' : 'Record at least one valuation to complete the step.') }}
            </ProgressRing>
            <ul class="vl-list">
              <li v-for="x in progress" :key="x.t" :class="{ ok: x.ok }">
                <span class="fa" :class="x.ok ? 'fa-check-circle' : 'fa-circle-o'" aria-hidden="true"></span>
                <span><b>{{ tr(x.t) }}</b><small>{{ x.d }}</small></span>
              </li>
            </ul>
          </section>

          <section class="fx-card vl-box">
            <h3 class="vl-h"><span class="fa fa-balance-scale" aria-hidden="true"></span>{{ tr('Value check') }}</h3>
            <dl class="vl-kv">
              <dt>{{ tr('Total market value') }}</dt><dd>{{ money(totals.market) }}</dd>
              <dt>{{ tr('Total recommended') }}</dt><dd>{{ money(totals.recommended) }}</dd>
              <dt>{{ tr('Portfolio face value') }}</dt><dd>{{ money(sc.faceValue) }}</dd>
              <dt>{{ tr('Portfolio outstanding') }}</dt><dd>{{ money(sc.outstanding) }}</dd>
            </dl>
            <p v-if="sc.valuations.length" class="vl-note" :class="{ 'vl-bad': !covers }">
              <span class="fa" :class="covers ? 'fa-check-circle' : 'fa-exclamation-circle'" aria-hidden="true"></span>
              {{ tr(covers ? 'The recommended value covers the outstanding.' : 'The recommended value does not cover the outstanding.') }}
            </p>
          </section>

          <section v-if="editable" class="fx-card vl-box">
            <h3 class="vl-h"><span class="fa fa-gavel" aria-hidden="true"></span>{{ tr('Decision') }}</h3>
            <label class="vl-f"><span>{{ tr('Comment') }}</span><textarea v-model="comment" rows="3" maxlength="1000"></textarea></label>
            <p v-if="!sc.canComplete" class="vl-note vl-bad">{{ tr('The Portfolio Valuation task is not in your inbox.') }}</p>
            <div class="vl-dacts">
              <button type="button" class="vl-save" :disabled="busy || !sc.canComplete || !sc.valuations.length" @click="complete">
                <span class="fa fa-check" aria-hidden="true"></span>{{ tr('Complete valuation step') }}
              </button>
            </div>
          </section>
        </aside>
      </div>
    </template>

    <!-- add or change a valuation -->
    <Crm360Dialog v-model:visible="formOpen" :title="tr(editing ? 'Edit valuation' : 'Add valuation')" :subtitle="sc?.portfolioNo ?? ''" icon="fa-line-chart" :busy="busy" :width="760">
      <div class="vl-form">
        <div class="vl-f vl-wide"><span>{{ tr('Valuation type') }} <b>*</b></span>
          <div class="vl-chips"><button v-for="t in sc?.types ?? []" :key="t.value" type="button" :aria-pressed="form.typeCode === t.value" @click="form.typeCode = t.value">{{ tr(t.name) }}</button></div>
          <small v-if="errors.typeCode" class="vl-bad">{{ tr(errors.typeCode) }}</small></div>
        <label class="vl-f vl-wide"><span>{{ tr('Scope') }}</span>
          <select v-model="form.unitId"><option :value="null">{{ tr('Whole project') }}</option><option v-for="u in sc?.units ?? []" :key="u.value" :value="Number(u.value)">{{ u.name }}</option></select>
          <small v-if="errors.unitId" class="vl-bad">{{ tr(errors.unitId) }}</small></label>
        <label class="vl-f"><span>{{ tr('Valuer name') }} <b>*</b></span><input v-model="form.valuerName" maxlength="255">
          <small v-if="errors.valuerName" class="vl-bad">{{ tr(errors.valuerName) }}</small></label>
        <label class="vl-f"><span>{{ tr('Valuer registration no.') }}</span><input v-model="form.valuerRegistrationNo" maxlength="100"></label>
        <label class="vl-f"><span>{{ tr('Valuation date') }} <b>*</b></span><input v-model="form.valuationDate" type="date">
          <small v-if="errors.valuationDate" class="vl-bad">{{ tr(errors.valuationDate) }}</small></label>
        <label class="vl-f"><span>{{ tr('Project completion %') }}</span><input v-model.number="form.completionPct" type="number" min="0" max="100" step="0.01">
          <small v-if="errors.completionPct" class="vl-bad">{{ tr(errors.completionPct) }}</small></label>
        <label class="vl-f"><span>{{ tr('Market value') }} <b>*</b></span><input v-model.number="form.marketValue" type="number" min="0" step="0.01">
          <small v-if="errors.marketValue" class="vl-bad">{{ tr(errors.marketValue) }}</small></label>
        <label class="vl-f"><span>{{ tr('Recommended value') }}</span><input v-model.number="form.recommendedValue" type="number" min="0" step="0.01">
          <small v-if="errors.recommendedValue" class="vl-bad">{{ tr(errors.recommendedValue) }}</small></label>
        <label class="vl-f vl-wide"><span>{{ tr('Facilities status') }}</span><input v-model="form.facilitiesStatus" maxlength="255"></label>
        <label class="vl-f"><span>{{ tr('Approved by') }}</span><input v-model="form.approvedBy" maxlength="255"></label>
        <label class="vl-f"><span>{{ tr('Approved date') }}</span><input v-model="form.approvedDate" type="date"></label>
        <div class="vl-f vl-wide"><span>{{ tr('Valuation report') }} <small class="vl-sub">PDF, JPG, PNG · 20 MB</small></span>
          <label class="vl-drop"><input type="file" accept=".pdf,.jpg,.jpeg,.png" class="vl-file" @change="pick">
            <span class="fa fa-paperclip" aria-hidden="true"></span>
            <b v-if="file">{{ file.name }}</b>
            <b v-else-if="editing && currentReport">{{ currentReport }} · {{ tr('choose a file to replace it') }}</b>
            <b v-else>{{ tr('Choose the report') }}</b>
          </label>
          <small v-if="errors.file" class="vl-bad">{{ tr(errors.file) }}</small></div>
      </div>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="formOpen = false">{{ tr('Cancel') }}</button>
        <button type="button" class="vl-save" :disabled="busy" @click="save"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Save valuation') }}</button>
      </template>
    </Crm360Dialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { askConfirm, showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import ProgressRing from '../components/ProgressRing.vue'
import { valuationApi, type MtgValuation, type MtgValuationScreen } from '../api/developers.api'

const route = useRoute()
const router = useRouter()
// the workflow task opens the page with p401_portfolio_id in the query; request=VIEW opens it view only
const portfolioId = Number(route.query.p401_portfolio_id ?? route.query.P401_PORTFOLIO_ID ?? 0) || 0
const view = String(route.query.request ?? '').toUpperCase() === 'VIEW'
const portfolioLink = { name: 'mtg-203', query: { P203_PORTFOLIO_ID: String(portfolioId) } }
const sc = ref<MtgValuationScreen | null>(null)
const loading = ref(true)
const busy = ref(false)
const comment = ref('')

const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)
const editable = computed(() => !view && !!sc.value?.taskId)
const totals = computed(() => ({
  market: sc.value?.valuations.reduce((a, v) => a + (v.marketValue ?? 0), 0) ?? 0,
  recommended: sc.value?.valuations.reduce((a, v) => a + (v.recommendedValue ?? 0), 0) ?? 0
}))
const covers = computed(() => totals.value.recommended >= (sc.value?.outstanding ?? 0))
// the progress items: at least one valuation (needed), every valuation with its report and a recommended value
const progress = computed(() => {
  const list = sc.value?.valuations ?? []
  const noReport = list.filter((v) => !v.reportDocumentId).length
  const noRec = list.filter((v) => v.recommendedValue === null).length
  return [
    { ok: list.length > 0, t: 'At least one valuation recorded', d: list.length ? `${list.length} ${tr('recorded')}` : tr('Add the valuations of this portfolio') },
    { ok: list.length > 0 && noRec === 0, t: 'Recommended values set', d: !list.length ? tr('Nothing to check yet') : noRec ? `${noRec} ${tr('without a recommended value')}` : tr('All set') },
    { ok: list.length > 0 && noReport === 0, t: 'Reports attached', d: !list.length ? tr('Nothing to check yet') : noReport ? `${noReport} ${tr('without a report')}` : tr('All attached') }
  ]
})

// the valuation window
const formOpen = ref(false)
const editing = ref<number | null>(null)
const currentReport = ref<string | null>(null)
const file = ref<File | null>(null)
const today = () => new Date().toISOString().slice(0, 10)
const blank = () => ({ typeCode: '', unitId: null as number | null, valuerName: '', valuerRegistrationNo: '', valuationDate: today() as string | null, completionPct: null as number | null,
  marketValue: null as number | null, recommendedValue: null as number | null, facilitiesStatus: '', approvedBy: '', approvedDate: null as string | null })
const form = reactive(blank())
const errors = reactive<Record<string, string>>({})
function openForm(v: MtgValuation | null) {
  editing.value = v?.valuationId ?? null
  currentReport.value = v?.reportName ?? null
  file.value = null
  Object.assign(form, v
    ? { typeCode: v.typeCode, unitId: v.unitId, valuerName: v.valuerName ?? '', valuerRegistrationNo: v.valuerRegistrationNo ?? '', valuationDate: v.valuationDate,
        completionPct: v.completionPct, marketValue: v.marketValue, recommendedValue: v.recommendedValue, facilitiesStatus: v.facilitiesStatus ?? '',
        approvedBy: v.approvedBy ?? '', approvedDate: v.approvedDate }
    : blank())
  Object.keys(errors).forEach((k) => delete errors[k])
  formOpen.value = true
}
function pick(e: Event) { file.value = (e.target as HTMLInputElement).files?.[0] ?? null }
const num = (n: number | null) => (n === null || Number.isNaN(n) || (n as unknown) === '' ? null : n)

async function load() {
  try {
    if (portfolioId) sc.value = await valuationApi.get(portfolioId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  } finally {
    loading.value = false
  }
}
function fail(err: unknown, into?: Record<string, string>) {
  const found = (err as { problem?: { errors?: Record<string, string[]> } } | null)?.problem?.errors
  if (into && found && Object.keys(found).length) for (const [k, v] of Object.entries(found)) into[k] = v[0] ?? ''
  else showError(err instanceof Error ? err.message : String(err))
}

async function save() {
  Object.keys(errors).forEach((k) => delete errors[k])
  busy.value = true
  try {
    const id = await valuationApi.save(portfolioId, editing.value, {
      typeCode: form.typeCode, unitId: form.unitId, valuerName: form.valuerName || null, valuerRegistrationNo: form.valuerRegistrationNo || null,
      valuationDate: form.valuationDate || null, marketValue: num(form.marketValue), recommendedValue: num(form.recommendedValue), completionPct: num(form.completionPct),
      facilitiesStatus: form.facilitiesStatus || null, approvedBy: form.approvedBy || null, approvedDate: form.approvedDate || null
    })
    editing.value = id
    if (file.value) await valuationApi.upload(portfolioId, id, file.value)
    formOpen.value = false
    showSuccess(tr('The valuation was saved.'))
    await load()
  } catch (err) {
    fail(err, errors)
    await load()
  } finally {
    busy.value = false
  }
}

async function remove(id: number) {
  if (!await askConfirm(tr('Delete this valuation and its report?'), { danger: true })) return
  busy.value = true
  try {
    await valuationApi.remove(portfolioId, id)
    showSuccess(tr('The valuation was deleted.'))
    await load()
  } catch (err) {
    fail(err)
  } finally {
    busy.value = false
  }
}

async function openReport(id: number) {
  try {
    const url = URL.createObjectURL(await valuationApi.report(portfolioId, id))
    window.open(url, '_blank', 'noopener')
    setTimeout(() => URL.revokeObjectURL(url), 60000)
  } catch (err) {
    fail(err)
  }
}

async function complete() {
  if (!await askConfirm(tr('Complete the valuation step?'))) return
  busy.value = true
  try {
    await valuationApi.complete(portfolioId, comment.value.trim() || null)
    showSuccess(tr('The valuation step was completed.'))
    // done: the portfolio shows where its workflow stands now
    await router.push(portfolioLink)
  } catch (err) {
    fail(err)
  } finally {
    busy.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.vl-card { padding: 0; margin-bottom: 14px; }
.vl-who { display: flex; flex-wrap: wrap; align-items: center; gap: 6px 12px; padding: 12px 16px; }
.vl-ic { display: grid; place-items: center; width: 36px; height: 36px; border-radius: 10px; background: #fdf1e6; color: #c46a1c; }
.vl-no { font-size: 12px; font-weight: 600; color: var(--fin-orange-700, #b5651d); }
.vl-name { font-size: 18px; }
.vl-chip { padding: 3px 9px; border-radius: 999px; background: #f2f4f6; color: #5b6b78; font-size: 11px; font-weight: 600; }
.vl-facts { display: flex; flex-wrap: wrap; gap: 4px 18px; margin-inline-start: auto; font-size: 12.5px; color: var(--fin-muted); }
.vl-facts b { color: var(--fin-ink); font-weight: 600; }
.vl-msg { margin-bottom: 14px; padding: 10px 14px; border-radius: 8px; background: #fff1e6; border: 1px solid #f6c79f; color: #b4560c; font-size: 14px; }
.vl-grid { display: grid; grid-template-columns: minmax(0, 1fr) 360px; gap: 14px; align-items: start; }
.vl-main, .vl-rail { display: grid; gap: 14px; }
.vl-box { padding: 14px 18px; }
.vl-h { display: flex; align-items: center; gap: 8px; margin: 0 0 12px; font-size: 15px; font-weight: 600; color: var(--fin-ink); }
.vl-tools { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; padding: 14px 18px 10px; }
.vl-tools .vl-h { margin: 0; }
.vl-end { margin-inline-start: auto; }
.vl-count { font-style: normal; padding: 0 8px; border-radius: 999px; background: #f2f4f6; color: #5b6b78; font-size: 12px; }
.vl-sub { display: block; color: var(--fin-muted); font-size: 12px; }
.vl-num { white-space: nowrap; }
.vl-wait { color: #9a5b13; font-size: 13px; }
.vl-link { display: inline-flex; align-items: center; gap: 6px; border: 0; background: none; padding: 0; color: #2b4c7e; font: inherit; font-size: 13.5px; cursor: pointer; text-decoration: underline; }
.vl-acts { white-space: nowrap; }
.vl-acts > * + * { margin-inline-start: 6px; }
.vl-list { margin: 0; padding: 0; list-style: none; display: grid; gap: 10px; }
.vl-list li { display: flex; gap: 10px; color: #6b7b88; }
.vl-list li.ok { color: #2b4c7e; }
.vl-list li > span:last-child { display: flex; flex-direction: column; gap: 2px; }
.vl-list b { font-weight: 600; color: #10223a; font-size: 13.5px; }
.vl-list small { font-size: 12.5px; color: #5b6b7b; }
.vl-kv { display: grid; grid-template-columns: auto 1fr; gap: 7px 14px; margin: 0 0 10px; font-size: 13.5px; }
.vl-kv dt { color: #5b6b7b; }
.vl-kv dd { margin: 0; text-align: end; color: #10223a; }
.vl-note { display: flex; gap: 8px; align-items: flex-start; margin: 8px 0 0; font-size: 13px; color: #2b4c7e; }
.vl-f { display: grid; gap: 6px; }
.vl-f > span { font-size: 13px; color: #5b6b7b; }
.vl-f > span b { color: #c0392b; }
.vl-f input, .vl-f select, .vl-f textarea { font-size: 15px; color: #10223a; background: #f7f9fb; border: 1px solid #9fb0c3; border-radius: 6px; padding: 8px 12px; min-height: 40px; font-family: inherit; }
.vl-dacts { display: flex; justify-content: flex-end; gap: 8px; margin-top: 12px; }
.vl-save { display: inline-flex; align-items: center; gap: 8px; white-space: nowrap; background: #E87722; color: #fff; border: 0; border-radius: 6px; padding: 10px 20px; font-size: 14px; font-weight: 600; cursor: pointer; }
.vl-save:disabled { opacity: .6; cursor: default; }
.vl-bad { color: #c0392b !important; }
.vl-form { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 14px 18px; padding: 16px 20px; }
.vl-wide { grid-column: 1 / -1; }
.vl-chips { display: flex; flex-wrap: wrap; gap: 8px; }
.vl-chips button { border: 1px solid #9fb0c3; border-radius: 999px; background: #fff; padding: 6px 14px; font: inherit; font-size: 13px; color: #34495e; cursor: pointer; }
.vl-chips button[aria-pressed='true'] { background: #2b4c7e; border-color: #2b4c7e; color: #fff; }
.vl-drop { display: flex; align-items: center; gap: 10px; padding: 12px 14px; border: 1px dashed #9fb0c3; border-radius: 8px; background: #f7f9fb; cursor: pointer; color: #5b6b7b; }
.vl-drop:hover { border-color: #2b4c7e; }
.vl-drop b { font-weight: 600; font-size: 14px; color: #10223a; }
.vl-file { position: absolute; width: 1px; height: 1px; opacity: 0; }
@media (max-width: 1100px) { .vl-grid { grid-template-columns: 1fr; } }
</style>
