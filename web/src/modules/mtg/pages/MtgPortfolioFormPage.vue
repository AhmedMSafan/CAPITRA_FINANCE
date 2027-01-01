<template>
  <!-- A new purchased portfolio, or a draft being changed (Ahmed, 1 Jan 2027), in place of FINOVA's Portfolio Details (App 105 page 202): the
       same fields on the CAPITRA form style, opened from the Developer Workspace (+ New Portfolio). The developer comes from the workspace; the
       financial figures start from Portfolio Purchasing Terms (New portfolio defaults and Rates) and are changed here for this portfolio. -->
  <div class="fx fc fs2">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'mtg-workspace' }">{{ tr('Mortgage Workspace') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="back">{{ tr('Developer Workspace') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr(isNew ? 'New Portfolio' : 'Portfolio') }}</b>
        </nav>
        <h1>{{ isNew ? tr('New Portfolio') : form.portfolioNo }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink :to="back" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to Developer Workspace') }}</RouterLink>
      </div>
    </div>

    <section class="fx-card fx-card-pad pf-top">
      <span class="pf-ic" aria-hidden="true"><span class="fa fa-building-o"></span></span>
      <span class="pf-l">{{ tr('Developer') }}</span>
      <span class="fs-val">{{ developerName || '—' }}</span>
      <span class="pf-sp"></span>
      <ol v-if="isNew" class="pf-steps">
        <li class="on"><b>1</b>{{ tr('Portfolio details') }}</li>
        <li><b>2</b>{{ tr('Upload accounts') }}</li>
        <li><b>3</b>{{ tr('Review & submit') }}</li>
      </ol>
    </section>

    <div class="pf-grid">
      <section class="fx-card fx-card-pad">
        <h3 class="fs-group">{{ tr('Portfolio details') }}</h3>
        <div class="c3-grid pf-2">
          <label class="fc-field" :class="{ 'c3-bad': errors.portfolioNo }"><span>{{ tr('Portfolio No.') }} <b>*</b></span>
            <input v-model="form.portfolioNo" class="fx-search" type="text" maxlength="50" :disabled="!canEdit"><small v-if="errors.portfolioNo" class="pf-err">{{ errors.portfolioNo }}</small></label>
          <label class="fc-field"><span>{{ tr('Request Date') }} <b>*</b></span>
            <input v-model="form.requestDate" class="fx-search" type="date"></label>
          <label class="fc-field" :class="{ 'c3-bad': errors.projectId }"><span>{{ tr('Project') }} <b>*</b></span>
            <select v-model="form.projectId" class="fx-select" :disabled="!canEdit || hasAccounts">
              <option :value="null" disabled>{{ tr('Choose...') }}</option>
              <option v-for="p in projects" :key="p.projectId" :value="p.projectId">{{ p.projectCode }} · {{ p.nameEn || p.nameAr }}</option>
            </select>
            <small v-if="errors.projectId" class="pf-err">{{ errors.projectId }}</small><small v-else class="pf-hint">{{ tr(hasAccounts ? 'The project stays once the accounts are loaded.' : 'Only projects that take new portfolios.') }}</small></label>
          <label class="fc-field"><span>{{ tr('Currency') }} <b>*</b></span>
            <select v-model="form.currencyCode" class="fx-select"><option value="EGP">EGP</option><option value="USD">USD</option></select></label>
          <label class="fc-field" :class="{ 'c3-bad': errors.termMonths }"><span>{{ tr('Term (months)') }}</span>
            <input v-model.number="form.termMonths" class="fx-search" type="number" min="1" step="1" :disabled="!canEdit"><small v-if="errors.termMonths" class="pf-err">{{ errors.termMonths }}</small></label>
        </div>
        <h3 class="fs-group pf-notes">{{ tr('Notes') }}</h3>
        <label class="fc-field"><span>{{ tr('Comments') }}</span>
          <textarea v-model="form.comments" class="fx-search" rows="3" maxlength="4000"></textarea></label>
      </section>

      <section class="fx-card fx-card-pad">
        <h3 class="fs-group">{{ tr('Financial figures') }}</h3>
        <p class="pf-from">{{ tr('From Portfolio Purchasing Terms: change them for this portfolio if needed.') }}</p>
        <div class="c3-grid pf-2">
          <label v-for="f in FIGURES" :key="f.key" class="fc-field" :class="{ 'c3-bad': errors[f.key] }"><span>{{ tr(f.label) }}</span>
            <span class="pf-num"><input v-model.number="form[f.key]" class="fx-search" type="number" min="0" step="0.01" :disabled="!canEdit"><em>{{ f.unit }}</em></span>
            <small v-if="errors[f.key]" class="pf-err">{{ errors[f.key] }}</small>
            <small v-else-if="defaults && form[f.key] !== defaults[f.key]" class="pf-hint">{{ tr('Default') }} {{ defaults[f.key] }}{{ f.unit === '%' ? '%' : '' }}</small></label>
        </div>
      </section>
    </div>

    <div v-if="canEdit" class="fx-card fx-card-pad c3-foot pf-foot">
      <button v-if="!isNew && status === 'DRAFT' && !hasAccounts" type="button" class="fx-btn pf-del" :disabled="busy" @click="remove"><span class="fa fa-trash-o" aria-hidden="true"></span>{{ tr('Delete draft') }}</button>
      <span class="pf-sp"></span>
      <RouterLink :to="back" class="fx-btn">{{ tr('Cancel') }}</RouterLink>
      <button type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="save"><span class="fa fa-check" aria-hidden="true"></span>{{ tr(isNew ? 'Create' : 'Save') }}</button>
    </div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/shared/styles/form-style.css'
import { computed, onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { developersApi, portfolioFormApi, type MtgDeveloper, type MtgPortfolioForm } from '../api/developers.api'

type Fig = 'coveragePct' | 'marginPct' | 'reservedPct' | 'pvRate' | 'lateFeeRate' | 'adminExpensePct' | 'legalFeePerUnit' | 'valuationFeePerUnit'
const FIGURES: { key: Fig; label: string; unit: string }[] = [
  { key: 'coveragePct', label: 'Coverage Percentage', unit: '%' }, { key: 'marginPct', label: 'Margin Percentage', unit: '%' },
  { key: 'reservedPct', label: 'Reserved Amount Percentage', unit: '%' }, { key: 'pvRate', label: 'Present Value Calculation Rate', unit: '%' },
  { key: 'lateFeeRate', label: 'Late Fees Rate', unit: '%' }, { key: 'adminExpensePct', label: 'Admin Expense %', unit: '%' },
  { key: 'legalFeePerUnit', label: 'Legal Fees per Unit', unit: 'EGP' }, { key: 'valuationFeePerUnit', label: 'Valuation Expense per Unit', unit: 'EGP' }
]

// a new portfolio: the developer's; a draft: the portfolio's (its developer comes with it)
const props = defineProps<{ developerId?: number; portfolioId?: number }>()
const router = useRouter()
const canEdit = hasPermission('MTG.PORTFOLIO.EDIT')
const isNew = computed(() => !props.portfolioId)
const devId = ref(props.developerId ?? 0)
const back = computed(() => ({ name: 'mtg-developer', params: { developerId: devId.value } }))
const developerName = ref('')
const projects = ref<MtgDeveloper['projects']>([])
const status = ref('DRAFT')
const hasAccounts = ref(false)
const busy = ref(false)
const errors = reactive<Record<string, string>>({})
const defaults = ref<MtgPortfolioForm | null>(null)
const form = reactive<MtgPortfolioForm>({
  portfolioNo: '', requestDate: null, projectId: null, currencyCode: 'EGP', termMonths: null, comments: '', coveragePct: null, marginPct: null,
  reservedPct: null, pvRate: null, lateFeeRate: null, adminExpensePct: null, legalFeePerUnit: null, valuationFeePerUnit: null, rowVersion: 0
})

function setErrors(err: unknown) {
  Object.keys(errors).forEach((k) => delete errors[k])
  const found = (err as { problem?: { errors?: Record<string, string[]> } } | null)?.problem?.errors
  if (found && Object.keys(found).length) for (const [k, v] of Object.entries(found)) errors[k] = v[0] ?? ''
  else if (err instanceof Error) showError(err.message)
}

async function save() {
  busy.value = true
  try {
    if (props.portfolioId) {
      await portfolioFormApi.update(props.portfolioId, form)
      showSuccess(tr('Saved.'))
      await router.push(back.value)
    } else {
      await portfolioFormApi.create(devId.value, form)
      showSuccess(tr('The portfolio was created: start its workflow from the Portfolios tab.'))
      // back to the developer's portfolios: Start workflow, then Load Excel (the workflow's first task)
      await router.push({ name: 'mtg-developer', params: { developerId: devId.value }, query: { tab: 'portfolios' } })
    }
  } catch (err) {
    setErrors(err)
  } finally {
    busy.value = false
  }
}

async function remove() {
  if (!props.portfolioId) return
  busy.value = true
  try {
    await portfolioFormApi.remove(props.portfolioId)
    showSuccess(tr('The draft portfolio was deleted.'))
    await router.push(back.value)
  } catch (err) {
    setErrors(err)
  } finally {
    busy.value = false
  }
}

onMounted(async () => {
  try {
    defaults.value = await portfolioFormApi.defaults()
    if (props.portfolioId) {
      const e = await portfolioFormApi.get(props.portfolioId)
      devId.value = e.developerId
      status.value = e.statusCode
      hasAccounts.value = e.hasAccounts
      Object.assign(form, e.form)
    } else Object.assign(form, defaults.value)
    const d = await developersApi.get(devId.value)
    developerName.value = `${d.developerCode} · ${d.legalNameEn || d.legalNameAr}`
    projects.value = d.projects.filter((p) => p.isActive || p.projectId === form.projectId)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
})
</script>

<style scoped>
.pf-top { display: flex; align-items: center; flex-wrap: wrap; gap: 12px; margin-bottom: 14px; }
.pf-ic { display: grid; place-items: center; width: 36px; height: 36px; border-radius: 10px; background: #fdf1e6; color: #c46a1c; }
.pf-l { font-size: 13px; color: #5b6b7b; }
.pf-sp { flex: 1; }
.pf-steps { display: flex; gap: 8px; margin: 0; padding: 0; list-style: none; }
.pf-steps li { display: inline-flex; align-items: center; gap: 8px; padding: 6px 12px; border-radius: 999px; background: #f2f4f6; color: #5b6b7b; font-size: 13px; }
.pf-steps li b { display: grid; place-items: center; width: 20px; height: 20px; border-radius: 50%; background: #d5dde5; color: #34495e; font-size: 11px; }
.pf-steps li.on { background: #e6edf7; color: #2b4c7e; font-weight: 500; }
.pf-steps li.on b { background: #2b4c7e; color: #fff; }
.pf-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 14px; align-items: start; }
@media (max-width: 1000px) { .pf-grid { grid-template-columns: minmax(0, 1fr); } }
.pf-2 { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); column-gap: 16px; }
.pf-notes { margin-top: 20px !important; }
.pf-num { position: relative; display: block; }
.pf-num input { width: 100%; box-sizing: border-box; padding-inline-end: 48px; text-align: end; }
.pf-num em { position: absolute; inset-inline-end: 12px; top: 50%; transform: translateY(-50%); font-style: normal; font-size: 12.5px; color: #5b6b7b; }
.pf-err { color: #c0392b !important; }
.pf-hint { color: #5b6b7b !important; }
.pf-from { margin: -6px 0 12px; color: #5b6b7b; font-size: 12.5px; }
.pf-foot { display: flex; align-items: center; gap: 10px; margin-top: 14px; }
.pf-del { color: #b42318; border-color: #f0c4bf; }
</style>
