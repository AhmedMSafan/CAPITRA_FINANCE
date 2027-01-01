<script setup lang="ts">
// Administration › Business Lines › Mortgage › Portfolio Purchasing Terms (Ahmed, 31 Dec 2026), as Consumer Finance Terms: the product's
// rates and its charges on one page. New rates wait for another admin's approval in the Inbox (MPP_TERMS) and apply when approved.
// The charges are the charge components of the product's accounting rule; they are changed in Accounting rules.
// One page as Consumer Finance Terms (Ahmed, 31 Dec 2026), no tabs: rates, charges, developer limit, reference lists and approvals in cards.
import { computed, onMounted, reactive, ref } from 'vue'
import { approvalApi, type ApprovalType } from '@/modules/wfe/services/approvalService'
import ApprovalTypesTab from '../components/ApprovalTypesTab.vue'
import { moduleSettingsApi, type ModuleSetting } from '../api/moduleSettings.api'
import { ApiError } from '@/shared/api/http'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDateTime } from '@/shared/format/datetime'
import { tr } from '@/shared/layout/language'
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import '@/modules/lnd/components/cf-layout.css'
import '@/shared/styles/form-style.css'
import { mppTermsApi, productEventRulesApi, type MppRates, type MppTerms, type RuleCharge } from '../api/products.api'

type Key = keyof MppRates
const RATES: { key: Key; label: string; help: string }[] = [
  { key: 'pvRate', label: 'PV rate', help: 'The yearly rate that discounts the instalments to their present value.' },
  { key: 'lateFeeRate', label: 'Late fee rate', help: 'The yearly rate charged on a late instalment.' },
  { key: 'reservedAmountPct', label: 'Reserved amount', help: 'The share of the purchase value kept back from the developer.' },
  { key: 'investorPaymentPct', label: 'Investor payment', help: 'The investors\' share of each payment.' }
]
const METHODS: Record<string, string> = { FIXED: 'Fixed amount', PERCENTAGE: 'Percentage', PER_UNIT: 'Per unit' }
const BASES: Record<string, string> = { FACE_VALUE: 'of the face value', PRESENT_VALUE: 'of the present value', PV_LESS_MARGIN: 'of the PV less the margin' }
const INCOME: Record<string, string> = { PRORATE: 'Spread over the term', IMMEDIATE: 'At once' }

const data = ref<MppTerms | null>(null)
const charges = ref<RuleCharge[]>([])
const productId = computed(() => data.value?.productId ?? 0)
const loading = ref(true)
const busy = ref(false)
const editing = ref(false)
// New portfolio defaults (Ahmed, 1 Jan 2027): what a new portfolio starts from, changed there per portfolio; PV rate, late fees and reserved
// amount come from the Rates
const DEFAULTS: { key: Key; label: string; unit: string }[] = [
  { key: 'coveragePct', label: 'Coverage Percentage', unit: '%' }, { key: 'marginPct', label: 'Margin Percentage', unit: '%' },
  { key: 'adminExpensePct', label: 'Admin Expense %', unit: '%' }, { key: 'legalFeePerUnit', label: 'Legal Fees per Unit', unit: 'EGP' },
  { key: 'valuationFeePerUnit', label: 'Valuation Expense per Unit', unit: 'EGP' }
]
const form = reactive<Record<Key, string>>({ pvRate: '', lateFeeRate: '', reservedAmountPct: '', investorPaymentPct: '', coveragePct: '', marginPct: '',
  adminExpensePct: '', legalFeePerUnit: '', valuationFeePerUnit: '' })
const shown = (k: Key, v: number | null | undefined) => (v == null ? '—' : DEFAULTS.find((d) => d.key === k)?.unit === 'EGP'
  ? Number(v).toLocaleString('en-US', { minimumFractionDigits: 2 }) : `${Number(v)}%`)
const reason = ref('')
const errors = ref<Record<string, string[]>>({})
const canEdit = hasPermission('ADM.PRODUCT.EDIT')

// ---- developer limit: the MPP setting, changed at once
const basis = ref<ModuleSetting | null>(null)
const basisValue = ref('')
const canEditSettings = hasPermission('ADM.SETTINGS.EDIT')
async function loadBasis() {
  const page = await moduleSettingsApi.get()
  basis.value = page.modules.find((m) => m.code === 'MPP')?.settings.find((x) => x.code === 'MPP.DEVELOPER_LIMIT_BASIS') ?? null
  basisValue.value = basis.value?.value ?? ''
}
async function saveBasis() {
  if (!basis.value || basisValue.value === basis.value.value) return
  busy.value = true
  try {
    await moduleSettingsApi.request(basis.value.code, basisValue.value, null)
    await loadBasis()
    showSuccess(tr('Saved.'))
  } catch (e) { showError(e instanceof Error ? e.message : tr('Something went wrong.')) } finally { busy.value = false }
}

// ---- approvals of the product
const approvalTypes = ref<ApprovalType[]>([])
async function loadApprovals() { try { approvalTypes.value = await approvalApi.types('MPP') } catch { approvalTypes.value = [] } }

// ---- the reference lists of Purchased Portfolio only (the old mortgage pages); the shared ones are in Administration › Reference Data
const LISTS = [
  { name: 'inquiry-type', title: 'Inquiry Types' }, { name: 'dd-check-type', title: 'Due Diligence Check Types' }, { name: 'valuation-type', title: 'Valuation Types' },
  { name: 'unit-type', title: 'Unit Types' }, { name: 'decision-type', title: 'Decision Types' }, { name: 'guarantee-type', title: 'Guarantee Types' },
  { name: 'insurance-type', title: 'Insurance Types' }, { name: 'risk-level', title: 'Risk Levels' }, { name: 'payment-status', title: 'Payment Statuses' },
  { name: 'cheque-status', title: 'Cheque Statuses' }
]

const pct = (v: number | null | undefined) => (v == null ? '—' : `${Number(v)}%`)
const changed = (k: Key) => form[k] !== '' && Number(form[k]) !== data.value?.rates[k]

function chargeValue(c: RuleCharge): string {
  if (c.calculationMethodCode === 'PERCENTAGE') return `${Number(c.chargeRate ?? 0)}% ${tr(BASES[c.amountBaseCode ?? ''] ?? '')}`.trim()
  if (c.calculationMethodCode === 'PER_UNIT') return `${Number(c.perUnitAmount ?? 0).toLocaleString('en-US', { minimumFractionDigits: 2 })} ${tr('per unit')}`
  return Number(c.fixedAmount ?? 0).toLocaleString('en-US', { minimumFractionDigits: 2 })
}

async function load() {
  loading.value = true
  try {
    data.value = await mppTermsApi.get()
    const rules = (await productEventRulesApi.list()).filter((r) => r.productId === data.value!.productId && r.isActive)
    charges.value = (await Promise.all(rules.map((r) => productEventRulesApi.charges(r.productEventRuleId)))).flat().filter((c) => c.isActive)
      .sort((a, b) => a.sequenceNo - b.sequenceNo)
  } catch (e) { showError(e instanceof Error ? e.message : tr('Something went wrong.')) } finally { loading.value = false }
}

function startEdit() {
  if (!data.value) return
  for (const r of [...RATES, ...DEFAULTS]) form[r.key] = String(data.value.rates[r.key])
  reason.value = ''
  errors.value = {}
  editing.value = true
}

async function send() {
  if (!data.value) return
  busy.value = true
  errors.value = {}
  const num = (k: Key) => (form[k] === '' ? null : Number(form[k]))
  try {
    data.value = await mppTermsApi.send({ pvRate: num('pvRate'), lateFeeRate: num('lateFeeRate'), reservedAmountPct: num('reservedAmountPct'),
      investorPaymentPct: num('investorPaymentPct'), coveragePct: num('coveragePct'), marginPct: num('marginPct'), adminExpensePct: num('adminExpensePct'),
      legalFeePerUnit: num('legalFeePerUnit'), valuationFeePerUnit: num('valuationFeePerUnit'), reason: reason.value, rowVersion: data.value.rowVersion })
    editing.value = false
    showSuccess(tr(data.value.pending ? 'The new terms wait for approval in the Inbox.' : 'The new terms apply now.'))
  } catch (e) {
    if (e instanceof ApiError && e.problem?.errors) errors.value = e.problem.errors
    else showError(e instanceof Error ? e.message : tr('Something went wrong.'))
  } finally { busy.value = false }
}

onMounted(() => { void load(); void loadBasis(); void loadApprovals() })
</script>

<template>
  <div class="fx fc mpt">
    <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
      <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
      <RouterLink :to="{ name: 'adm-home' }">{{ tr('Administration') }}</RouterLink><span aria-hidden="true">›</span>
      <RouterLink :to="{ name: 'adm-products' }">{{ tr('Business Lines') }}</RouterLink><span aria-hidden="true">›</span>
      <RouterLink :to="{ name: 'adm-products-line', params: { line: 'MORTGAGE' } }">{{ tr('Mortgage') }}</RouterLink><span aria-hidden="true">›</span>
      <b>{{ tr('Portfolio Purchasing Terms') }}</b>
    </nav>

    <div v-if="loading && !data" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>

    <section v-else-if="data" class="mpt-main">
      <header class="mpt-hbar">
        <span class="mpt-hbar-ic" aria-hidden="true"><span class="fa fa-building"></span></span>
        <div class="mpt-hbar-t">
          <h1>{{ tr('Portfolio Purchasing Terms') }}</h1>
          <small>{{ data.productCode }} · {{ data.productName }}<template v-if="!data.isActive"> · {{ tr('Inactive') }}</template></small>
        </div>
        <span class="mpt-sp"></span>
        <RouterLink :to="{ name: 'adm-products-line', params: { line: 'MORTGAGE' } }" class="mpt-bb"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to Products') }}</RouterLink>
        <button v-if="canEdit && !data.pending && !editing" type="button" class="mpt-bb pri" @click="startEdit"><span class="fa fa-pencil" aria-hidden="true"></span>{{ tr('Edit terms') }}</button>
      </header>

      <!-- new rates waiting for approval -->
      <div v-if="data.pending" class="mpt-ban">
        <span class="fx-chip fx-chip--warn">{{ tr('Waiting for approval') }}</span>
        <span class="mpt-ban-t">{{ tr('Sent by') }} {{ data.pendingBy }} · {{ formatDateTime(data.pendingAt) }} · {{ data.pendingReason }}</span>
        <RouterLink to="/workflow/inbox" class="fx-btn fx-btn--sm"><span class="fa fa-inbox" aria-hidden="true"></span>{{ tr('Open the Inbox') }}</RouterLink>
      </div>

      <div class="mpt-grid">
        <section class="cfl-box">
          <h3><span class="fa fa-percent" aria-hidden="true"></span>{{ tr('Rates') }}<small v-if="data.pending">{{ tr('In force') }} → {{ tr('waiting') }}</small></h3>
          <table class="cfl-rows">
            <tr v-for="r in RATES" :key="r.key" :class="{ chg: editing && changed(r.key) }">
              <td class="cfl-l" :title="tr(r.help)">{{ tr(r.label) }}</td>
              <td class="cfl-v">
                <template v-if="editing">
                  <input v-model="form[r.key]" type="number" min="0" max="100" step="0.01" class="fx-search" :class="{ chg: changed(r.key) }" :aria-label="tr(r.label)">
                  <small v-if="errors[r.key]" class="mpt-err">{{ errors[r.key]!.join(' ') }}</small>
                </template>
                <template v-else>{{ pct(data.rates[r.key]) }}<span v-if="data.pending && data.pending[r.key] !== data.rates[r.key]" class="mpt-new"> → {{ pct(data.pending[r.key]) }}</span></template>
              </td>
            </tr>
            <tr v-if="editing">
              <td class="cfl-l">{{ tr('Reason') }}<b> *</b></td>
              <td class="cfl-v"><input v-model="reason" type="text" maxlength="500" class="fx-search mpt-why" :aria-label="tr('Reason')">
                <small v-if="errors.reason" class="mpt-err">{{ errors.reason.join(' ') }}</small></td>
            </tr>
          </table>
          <footer v-if="editing" class="mpt-foot">
            <button type="button" class="fx-btn" :disabled="busy" @click="editing = false">{{ tr('Cancel') }}</button>
            <button type="button" class="fx-btn fx-btn--primary mpt-save" :disabled="busy" @click="send"><span class="fa fa-paper-plane" aria-hidden="true"></span>{{ tr('Send for approval') }}</button>
          </footer>
        </section>

        <section class="cfl-box">
          <h3><span class="fa fa-briefcase" aria-hidden="true"></span>{{ tr('New portfolio defaults') }}<small v-if="data.pending">{{ tr('In force') }} → {{ tr('waiting') }}</small></h3>
          <table class="cfl-rows">
            <tr v-for="r in DEFAULTS" :key="r.key" :class="{ chg: editing && changed(r.key) }">
              <td class="cfl-l">{{ tr(r.label) }}</td>
              <td class="cfl-v">
                <template v-if="editing">
                  <input v-model="form[r.key]" type="number" min="0" step="0.01" class="fx-search" :class="{ chg: changed(r.key) }" :aria-label="tr(r.label)">
                  <small v-if="errors[r.key]" class="mpt-err">{{ errors[r.key]!.join(' ') }}</small>
                </template>
                <template v-else>{{ shown(r.key, data.rates[r.key]) }}<span v-if="data.pending && data.pending[r.key] !== data.rates[r.key]" class="mpt-new"> → {{ shown(r.key, data.pending[r.key]) }}</span></template>
              </td>
            </tr>
          </table>
          <p class="mpt-note">{{ tr('A new portfolio starts from these figures and the Rates (PV rate, late fees rate, reserved amount); they can be changed for each portfolio.') }}</p>
        </section>

        <section class="cfl-box t-amber">
          <h3><span class="fa fa-money" aria-hidden="true"></span>{{ tr('Charges') }}
            <RouterLink :to="{ path: '/admin/product-event-rules', query: { productId: String(productId) } }" class="cfl-link mpt-rules">{{ tr('Change in Accounting rules') }}</RouterLink></h3>
          <table class="cfl-rows">
            <tr v-for="c in charges" :key="c.ruleChargeId">
              <td class="cfl-l">{{ c.chargeNameEn }}</td>
              <td class="cfl-v">{{ chargeValue(c) }}</td>
              <td class="cfl-h">{{ tr(METHODS[c.calculationMethodCode] ?? c.calculationMethodCode) }} · {{ tr(INCOME[c.incomeRecognitionCode] ?? c.incomeRecognitionCode) }}</td>
            </tr>
            <tr v-if="!charges.length"><td class="cfl-l" colspan="3">{{ tr('No charges: the Disbursement step takes the charges of the financial review.') }}</td></tr>
          </table>
        </section>

        <section class="cfl-box t-teal">
          <h3><span class="fa fa-building-o" aria-hidden="true"></span>{{ tr('Developer limit') }}</h3>
          <table class="cfl-rows">
            <tr>
              <td class="cfl-l">{{ tr('Developer Available Balance Calculation Method') }}</td>
              <td class="cfl-v">
                <span v-if="canEditSettings && basis" class="mpt-inline">
                  <select v-model="basisValue" class="fx-select" :aria-label="tr('Developer Available Balance Calculation Method')">
                    <option v-for="c in basis.choices" :key="c.value" :value="c.value">{{ tr(c.label) }}</option>
                  </select>
                  <button v-if="basisValue !== basis.value" type="button" class="fx-btn fx-btn--sm fx-btn--primary mpt-save" :disabled="busy" @click="saveBasis">{{ tr('Save') }}</button>
                </span>
                <template v-else>{{ tr(basis?.valueLabel ?? '—') }}</template>
              </td>
            </tr>
          </table>
        </section>

        <section class="cfl-box">
          <h3><span class="fa fa-list" aria-hidden="true"></span>{{ tr('Reference lists') }}<small>{{ LISTS.length }}</small></h3>
          <div class="mpt-refs">
            <RouterLink v-for="l in LISTS" :key="l.name" :to="{ name: 'adm-lookup', params: { lookupName: l.name } }" class="mpt-ref">
              <span class="fa fa-list-ul" aria-hidden="true"></span><b>{{ tr(l.title) }}</b><span class="fa fa-angle-right" aria-hidden="true"></span>
            </RouterLink>
          </div>
        </section>

        <section class="cfl-box t-brown mpt-wide">
          <h3><span class="fa fa-check-square-o" aria-hidden="true"></span>{{ tr('Approvals') }}<small>{{ approvalTypes.length }}</small></h3>
          <div class="mpt-appr"><ApprovalTypesTab module="MPP" :types="approvalTypes" @changed="loadApprovals" /></div>
        </section>
      </div>
    </section>
  </div>
</template>

<style scoped>
.mpt { display: flex; flex-direction: column; gap: 14px; }
.mpt-main { display: flex; flex-direction: column; gap: 16px; }
.mpt-hbar { display: flex; align-items: center; flex-wrap: wrap; gap: 12px 16px; padding: 14px 20px; border-radius: 10px; background: #2b4c7e; color: #fff; }
.mpt-hbar-ic { display: grid; place-items: center; width: 44px; height: 44px; border-radius: 10px; background: rgba(255, 255, 255, .16); font-size: 20px; }
.mpt-hbar-t h1 { margin: 0; font-size: 22px; font-weight: 600; color: #fff; }
.mpt-hbar-t small { display: block; margin-top: 2px; color: #c9d6e8; font-size: 13px; }
.mpt-sp { flex: 1; }
.mpt-bb { display: inline-flex; align-items: center; gap: 7px; padding: 8px 14px; border: 1px solid rgba(255, 255, 255, .55); border-radius: 8px; background: transparent; color: #fff; font: inherit; font-size: 14px; text-decoration: none; cursor: pointer; }
.mpt-bb:hover { background: rgba(255, 255, 255, .1); }
.mpt-bb.pri { background: #e87722; border-color: #e87722; font-weight: 500; }
.mpt-ban { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; padding: 10px 14px; border: 1px solid #f1d58a; border-radius: 10px; background: #fff8e6; }
.mpt-ban-t { flex: 1; min-width: 0; font-size: 13px; color: #10223a; }
.mpt-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 16px; align-items: start; }
@media (max-width: 1000px) { .mpt-grid { grid-template-columns: minmax(0, 1fr); } }
.mpt-new { color: #b06a00; }
.mpt-why { max-width: none !important; }
.mpt-err { display: block; margin-top: 4px; color: #b42318; font-weight: 400; font-size: 12.5px; }
.mpt-foot { display: flex; justify-content: flex-end; gap: 8px; padding: 10px 14px; border-top: 1px solid #dde3e9; }
.mpt-save { background: #e87722; border-color: #e87722; color: #fff; }
.mpt-rules { margin-inline-start: auto; }
.mpt-wide { grid-column: 1 / -1; }
.mpt-note { margin: 0; padding: 8px 14px 12px; color: #5b6b7b; font-size: 12.5px; }
.mpt-appr { padding: 4px 14px 10px; }
.mpt-inline { display: inline-flex; align-items: center; gap: 8px; }
.mpt-refs { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 8px; padding: 12px 14px; }
.mpt-ref { display: flex; align-items: center; gap: 10px; padding: 8px 12px; border: 1px solid #d5dde5; border-radius: 10px; background: #fff; color: #10223a; text-decoration: none; }
.mpt-ref:hover { border-color: #2b4c7e; background: #f7f9fb; }
.mpt-ref b { flex: 1; font-weight: 500; font-size: 14px; }
.mpt-ref .fa { color: #5b6b7b; }
</style>
