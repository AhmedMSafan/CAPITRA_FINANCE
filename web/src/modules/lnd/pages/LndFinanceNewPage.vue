<template>
  <!-- Retail Lending > New Finance (consumer finance): step 1 of CF_FINANCE, the main data only (Ahmed, 26 Nov 2026): customer, supplier,
       product, item, price, down payment and term. The instalment shown is indicative, at the product rate: Credit decides the charges,
       and the schedule is built at the Schedule and contract step. From a customer, the customer comes filled in and fixed. -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'lnd-workspace' }">{{ tr('Lending Workspace') }}</RouterLink><span aria-hidden="true">›</span>
          <template v-if="fixedClientId">
            <RouterLink :to="{ name: 'lnd-customer', params: { clientId: fixedClientId } }">{{ clientLabel || tr('Customer') }}</RouterLink><span aria-hidden="true">›</span>
          </template>
          <b>{{ tr('New Finance') }}</b>
        </nav>
        <h1>{{ tr('New Finance') }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink :to="back" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back') }}</RouterLink>
      </div>
    </div>

    <!-- the same boxed layout as the steps (Ahmed, 27 Nov 2026): the data in groups on the left, the money on the right -->
    <!-- an inactive customer cannot take a new finance (Ahmed, 10 Dec 2026): the form is not shown -->
    <section v-if="inactive" class="fx-card">
      <div class="fx-empty"><span class="fa fa-ban" aria-hidden="true"></span>{{ tr('The customer is inactive, so a new finance cannot be started.') }}
        <RouterLink :to="back" class="fx-btn"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back') }}</RouterLink></div>
    </section>
    <section v-else class="fx-card nf-card">
      <div class="cfl-cols nf-cols">
        <div class="cfl-stack">
          <div class="cfl-box">
            <h3>{{ tr('Customer and product') }}</h3>
            <table class="cfl-rows"><tbody>
              <tr><td class="cfl-l">{{ tr('Customer') }} *</td><td class="cfl-v" :class="bad('clientId')">
                <input v-if="fixedClientId" :value="clientLabel" class="fx-search" readonly>
                <template v-else>
                  <input v-model="clientSearch" class="fx-search" :placeholder="tr('Type a name, number or national ID')" @input="findClients">
                  <select v-if="clients.length" v-model="form.clientId" class="fx-select nf-pick" :size="clients.length > 1 ? Math.min(clients.length, 5) : undefined">
                    <option v-for="c in clients" :key="c.id" :value="c.id">{{ c.name }} · {{ c.code }}</option>
                  </select>
                </template></td></tr>
              <!-- the supplier the goods are bought from (Ahmed, 26 Nov 2026): active suppliers only; its agreement decides the goods and the down payment -->
              <tr><td class="cfl-l">{{ tr('Supplier') }} *</td><td class="cfl-v" :class="bad('supplierApplicationId')">
                <select v-model="form.supplierApplicationId" class="fx-select">
                  <option :value="null" disabled>{{ suppliers.length ? tr('Choose the supplier') : tr('No active supplier') }}</option>
                  <option v-for="sup in suppliers" :key="sup.applicationId" :value="sup.applicationId">{{ sup.supplierName }} · {{ sup.clientNumber }}</option>
                </select></td></tr>
              <tr><td class="cfl-l">{{ tr('Product') }} *</td><td class="cfl-v" :class="bad('goodsCategoryCode')">
                <select v-model="form.goodsCategoryCode" class="fx-select" :disabled="!supplier">
                  <option :value="null" disabled>{{ supplier ? tr('Choose the product') : tr('Choose the supplier first') }}</option>
                  <option v-for="g in supplierGoods" :key="g.code" :value="g.code">{{ tr(g.name) }}</option>
                </select></td></tr>
              <tr><td class="cfl-l">{{ tr('Notes') }}</td><td class="cfl-v"><input v-model="form.notes" class="fx-search" maxlength="2000"></td></tr>
            </tbody></table>
          </div>
          <div class="cfl-box">
            <h3>{{ tr('Financed item') }}</h3>
            <table class="cfl-rows"><tbody>
              <tr><td class="cfl-l">{{ tr('Item description') }} *</td><td class="cfl-v" :class="bad('goodsDescription')">
                <input v-model="form.goodsDescription" class="fx-search" maxlength="300" :placeholder="tr('e.g. Samsung 55 inch TV')"></td></tr>
              <tr><td class="cfl-l">{{ tr('Brand / model') }}</td><td class="cfl-v" :class="bad('goodsBrandModel')"><input v-model="form.goodsBrandModel" class="fx-search" maxlength="200"></td></tr>
              <tr><td class="cfl-l">{{ tr('Item price') }} ({{ tr('EGP') }}) *</td><td class="cfl-v" :class="bad('goodsPriceAmount')">
                <input v-model.number="form.goodsPriceAmount" type="number" min="0" step="any" class="fx-search"></td></tr>
              <tr><td class="cfl-l">{{ tr('Down payment') }} ({{ tr('EGP') }})<template v-if="minDown"> *</template></td><td class="cfl-v" :class="bad('downPaymentAmount')">
                <input v-model.number="form.downPaymentAmount" type="number" min="0" step="any" class="fx-search">
                <small v-if="minDown !== null" class="c3-muted nf-hint">{{ tr('At least') }} {{ supplier!.minDownPaymentPct }}% = {{ money(minDown) }}</small></td></tr>
              <tr><td class="cfl-l">{{ tr('Term (months)') }} *</td><td class="cfl-v" :class="bad('termMonths')">
                <input v-model.number="form.termMonths" type="number" min="1" step="1" class="fx-search"></td></tr>
            </tbody></table>
          </div>
          <!-- FRA income check (Ahmed, 15 Dec 2026): all monthly instalments cannot be over the limit of the verified income -->
          <div class="cfl-box">
            <h3>{{ tr('Income (DBR)') }}</h3>
            <table class="cfl-rows"><tbody>
              <tr><td class="cfl-l">{{ tr('Verified monthly income') }} ({{ tr('EGP') }}) *</td><td class="cfl-v" :class="bad('monthlyIncomeAmount')">
                <input v-model.number="form.monthlyIncomeAmount" type="number" min="0" step="any" class="fx-search"></td></tr>
              <tr><td class="cfl-l">{{ tr("Other lenders' instalments / month") }} ({{ tr('EGP') }}) *</td><td class="cfl-v" :class="bad('otherLendersInstalmentsAmount')">
                <input v-model.number="form.otherLendersInstalmentsAmount" type="number" min="0" step="any" class="fx-search">
                <small class="c3-muted nf-hint">{{ tr('Banks and other finance companies; 0 if none') }}</small></td></tr>
            </tbody></table>
            <p v-if="check?.isVerificationOld" class="nf-old"><span class="fa fa-exclamation-triangle" aria-hidden="true"></span>
              {{ tr('Income verified more than') }} {{ check.verifyMonths }} {{ tr('months ago, please verify again.') }}</p>
            <p v-else-if="check?.incomeVerifiedDate" class="c3-muted nf-from">{{ tr('From the customer record') }} · {{ tr('verified on') }} {{ formatDate(check.incomeVerifiedDate) }}</p>
          </div>
        </div>
        <div class="cfl-stack">
          <div class="cfl-key">
            <!-- New Finance posts nothing: its Rules and GL shows this step only -->
            <h3>{{ tr('Finance') }}<CfRulesButton :loan-id="null" step="CF_NEW" :title="tr('New Finance')" /></h3>
            <div class="cfl-tiles">
              <div class="cfl-tile"><small>{{ tr('Item price') }}</small><b>{{ form.goodsPriceAmount ? money(Number(form.goodsPriceAmount)) : '—' }}</b></div>
              <div class="cfl-tile"><small>{{ tr('Down payment') }}</small><b>{{ form.downPaymentAmount ? money(Number(form.downPaymentAmount)) : '—' }}</b></div>
              <div class="cfl-tile hl" :class="bad('principalAmount')"><small>{{ tr('Finance amount') }}</small><b>{{ financeAmount === null ? '—' : money(financeAmount) }}</b></div>
              <div class="cfl-tile hl"><small>{{ tr('About, per instalment') }}</small><b>{{ indicative ? money(indicative.installmentAmount) : '—' }}</b></div>
            </div>
            <p class="cfl-note"><span class="fa fa-info-circle" aria-hidden="true"></span>
              <template v-if="indicative">{{ indicative.installmentCount }} × {{ money(indicative.installmentAmount) }} {{ tr('at the product rate') }} {{ indicative.annualRatePct }}%. </template>
              {{ tr('Indicative only: Credit decides the charges, and the schedule is built at the Schedule and contract step.') }}</p>
          </div>
          <div class="cfl-box">
            <h3>{{ tr('DBR (debt burden ratio)') }}<HelpTip :title="tr('DBR (debt burden ratio)')">
                <p>{{ tr('The share of the customer\'s monthly income that goes to finance instalments. FRA limit: 50%.') }}</p>
                <code>DBR = ({{ tr('our other finances') }} + {{ tr('other lenders') }} + {{ tr('this finance') }}) ÷ {{ tr('verified monthly income') }} × 100</code>
                <p>{{ tr('Our other finances are added automatically (active and in approval). Other lenders come from the customer\'s statements.') }}</p>
              </HelpTip></h3>
            <table class="cfl-rows"><tbody>
              <tr><td class="cfl-l">{{ tr('Our other active finances') }}</td><td class="cfl-v">{{ check ? money(check.ourInstalments) : '—' }}</td></tr>
              <tr><td class="cfl-l">{{ tr('Other lenders') }}</td><td class="cfl-v">{{ others === null ? '—' : money(others) }}</td></tr>
              <tr><td class="cfl-l">{{ tr('This finance (about)') }}</td><td class="cfl-v">{{ indicative ? money(indicative.installmentAmount) : '—' }}</td></tr>
              <!-- drill-down (16 Dec 2026): a click shows how the total and the DBR are worked out -->
              <tr class="nf-drill" :class="{ on: drill }" :title="tr('Show how it is calculated')" @click="drill = !drill">
                <td class="cfl-l"><b>{{ tr('Total monthly instalments') }}</b></td><td class="cfl-v"><b>{{ totalInstalments === null ? '—' : money(totalInstalments) }}</b></td></tr>
              <tr class="nf-drill" :class="{ on: drill }" :title="tr('Show how it is calculated')" @click="drill = !drill"><td class="cfl-l"><b>DBR</b></td><td class="cfl-v">
                <span v-if="share !== null && check?.limitPct != null" class="nf-share" :class="share > check.limitPct ? 'over' : 'ok'">
                  {{ share.toFixed(1) }}% · {{ tr(share > check.limitPct ? 'over the' : 'within the') }} {{ check.limitPct }}% {{ tr('limit') }}</span>
                <template v-else>—</template></td></tr>
            </tbody></table>
            <div v-if="drill && check" class="nf-calc">
              <h4><span class="fa fa-search-plus" aria-hidden="true"></span> {{ tr('Total monthly instalments: how it is made') }}</h4>
              <table><tbody>
                <tr v-for="f in check.finances ?? []" :key="f.loanId">
                  <td><RouterLink :to="{ name: 'lnd-loan', params: { loanId: f.loanId } }" target="_blank">{{ f.loanNumber }}</RouterLink>
                    · {{ tr(STATUS_LABELS[f.statusCode] ?? f.statusCode) }}<template v-if="f.nextDueDate"> · {{ tr('next due') }} {{ formatDate(f.nextDueDate) }}</template></td>
                  <td class="n">{{ money(f.installmentAmount) }}</td></tr>
                <tr v-if="!(check.finances ?? []).length"><td class="nf-muted">{{ tr('No other finances with us') }}</td><td class="n">0.00</td></tr>
                <tr class="sub"><td>{{ tr('Our other finances') }}</td><td class="n">{{ money(check.ourInstalments) }}</td></tr>
                <tr><td>{{ tr('Other lenders (entered)') }}</td><td class="n">{{ others === null ? '—' : money(others) }}</td></tr>
                <tr><td>{{ tr('This finance (about)') }}<template v-if="indicative"> · {{ indicative.installmentCount }} × {{ money(indicative.installmentAmount) }} {{ tr('at') }} {{ indicative.annualRatePct }}%</template></td>
                  <td class="n">{{ indicative ? money(indicative.installmentAmount) : '—' }}</td></tr>
                <tr class="tot"><td>{{ tr('Total monthly instalments') }}</td><td class="n">{{ totalInstalments === null ? '—' : money(totalInstalments) }}</td></tr>
              </tbody></table>
              <h4><span class="fa fa-calculator" aria-hidden="true"></span> DBR</h4>
              <template v-if="share !== null && totalInstalments !== null">
                <p>{{ money(totalInstalments) }} ÷ {{ money(Number(form.monthlyIncomeAmount) || 0) }} ({{ tr('verified income') }}) × 100 = <b>{{ share.toFixed(1) }}%</b></p>
                <p v-if="check.limitPct != null">{{ tr('Limit') }}: {{ check.limitPct }}% →
                  <b :class="share > check.limitPct ? 'bad' : 'good'">{{ share > check.limitPct ? `${tr('over by')} ${(share - check.limitPct).toFixed(1)} ${tr('points')}` : tr('within the limit') }}</b></p>
                <p v-if="check.limitPct">{{ tr('Income needed for this total') }}: <b>{{ money(Math.round(totalInstalments / check.limitPct * 10000) / 100) }}</b></p>
              </template>
              <p v-else class="nf-muted">{{ tr('Enter the item, the term and the verified income to see the DBR.') }}</p>
            </div>
          </div>
          <div v-if="supplier" class="cfl-box">
            <h3>{{ tr('Supplier agreement') }}</h3>
            <table class="cfl-rows"><tbody>
              <tr><td class="cfl-l">{{ tr('Agreement') }}</td><td class="cfl-v" dir="ltr">{{ supplier.applicationRef }}</td></tr>
              <tr><td class="cfl-l">{{ tr('Min down payment') }}</td><td class="cfl-v">{{ supplier.minDownPaymentPct }}%</td></tr>
              <tr><td class="cfl-l">{{ tr('Down payment collected by') }}</td><td class="cfl-v">{{ tr(supplier.downPaymentCollectorCode === 'COMPANY' ? 'Us' : 'Supplier') }}</td></tr>
              <tr><td class="cfl-l">{{ tr('Commission') }}</td><td class="cfl-v">{{ supplier.commissionPct }}%</td></tr>
              <tr><td class="cfl-l">{{ tr('We pay after') }}</td><td class="cfl-v">{{ supplier.paymentDays }} {{ tr('days') }}</td></tr>
              <tr><td class="cfl-l">{{ tr('Delivers within') }}</td><td class="cfl-v">{{ supplier.deliveryDays }} {{ tr('days') }}</td></tr>
            </tbody></table>
          </div>
        </div>
      </div>
      <div class="nf-actions">
        <RouterLink :to="back" class="fx-btn"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</RouterLink>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="busy" @click="create">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Create Finance') }}
        </button>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
import CfRulesButton from '../components/CfRulesButton.vue'
import HelpTip from '@/shared/components/HelpTip.vue'
import '../components/cf-layout.css'
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ApiError } from '@/shared/api/http'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { formatDate } from '@/shared/format/datetime'
import { loansApi, type CfSupplierOption, type IncomeCheck, type LoanOption, type LoanPreview, type LoanRequest } from '../api/loans.api'
import { lendingWsApi } from '../api/workspace.api'

const egp = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const money = (n: number) => egp.format(n)

const route = useRoute()
const router = useRouter()

// from a customer (?clientId=): the customer is filled in and cannot be changed
const fixedClientId = Number(route.query.clientId) || null
const clientLabel = ref('')
const inactive = ref(false)
const back = computed(() => (fixedClientId ? { name: 'lnd-customer', params: { clientId: fixedClientId } } : { name: 'lnd-workspace' }))

const busy = ref(false)
const clients = ref<LoanOption[]>([])
const clientSearch = ref('')
const goods = ref<LoanOption[]>([])
const suppliers = ref<CfSupplierOption[]>([])
const supplier = computed(() => suppliers.value.find((s) => s.applicationId === form.supplierApplicationId) ?? null)
// only the goods the supplier may sell
const supplierGoods = computed(() => (supplier.value ? goods.value.filter((g) => supplier.value!.goodsCategoryCodes.includes(g.code)) : []))
// the supplier's least down payment for this price
const minDown = computed(() => {
  const price = Number(form.goodsPriceAmount) || 0
  return supplier.value && price > 0 ? Math.round(price * supplier.value.minDownPaymentPct) / 100 : null
})
const indicative = ref<LoanPreview | null>(null)
const errors = ref<Record<string, string[]>>({})
const bad = (f: string) => ({ 'c3-bad': !!errors.value[f] })

const form = reactive<LoanRequest>({
  clientId: fixedClientId, productId: null, principalAmount: null, termMonths: null, disbursementDate: null, firstDueDate: null, notes: null,
  goodsCategoryCode: null, goodsDescription: null, goodsBrandModel: null, merchantName: null, goodsPriceAmount: null, downPaymentAmount: null,
  supplierApplicationId: null, monthlyIncomeAmount: null, otherLendersInstalmentsAmount: null
})

// FRA income check: the customer's instalments with us come from the server; the share is worked out as the data is typed
const check = ref<IncomeCheck | null>(null)
const drill = ref(false)
const STATUS_LABELS: Record<string, string> = { ACTIVE: 'Active', APPROVED: 'Approved', IN_APPROVAL: 'In approval' }
const others = computed(() => (form.otherLendersInstalmentsAmount === null || form.otherLendersInstalmentsAmount === undefined || String(form.otherLendersInstalmentsAmount) === ''
  ? null : Number(form.otherLendersInstalmentsAmount) || 0))
const totalInstalments = computed(() => (check.value && indicative.value && others.value !== null
  ? Math.round((check.value.ourInstalments + others.value + indicative.value.installmentAmount) * 100) / 100 : null))
const share = computed(() => {
  const income = Number(form.monthlyIncomeAmount) || 0
  return totalInstalments.value !== null && income > 0 ? Math.round((totalInstalments.value / income) * 1000) / 10 : null
})
watch(() => form.clientId, async (id) => {
  check.value = null
  if (!id) return
  try {
    check.value = await loansApi.incomeCheck(id)
    // the customer record's figures are the start; the officer can change them and they are saved back with the finance
    form.monthlyIncomeAmount = check.value.monthlyIncomeAmount
    form.otherLendersInstalmentsAmount = check.value.otherLendersInstalmentsAmount
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}, { immediate: true })

const financeAmount = computed(() => {
  const price = Number(form.goodsPriceAmount) || 0
  if (price <= 0) return null
  return Math.round((price - (Number(form.downPaymentAmount) || 0)) * 100) / 100
})

// a product the new supplier does not sell is cleared
watch(() => form.supplierApplicationId, () => {
  if (form.goodsCategoryCode && !supplierGoods.value.some((g) => g.code === form.goodsCategoryCode)) form.goodsCategoryCode = null
})

// the indicative instalment, worked out (not saved) once the main data is in
let previewTimer: ReturnType<typeof setTimeout> | undefined
watch(() => ({ ...form, notes: null, monthlyIncomeAmount: null, otherLendersInstalmentsAmount: null }), () => {
  clearTimeout(previewTimer)
  indicative.value = null
  if (!form.supplierApplicationId || !form.goodsCategoryCode || !form.goodsDescription || !financeAmount.value || !(Number(form.termMonths) > 0)) return
  previewTimer = setTimeout(async () => {
    try {
      indicative.value = await loansApi.preview(body())
    } catch {
      indicative.value = null // the checks show on Create
    }
  }, 400)
}, { deep: true })

let timer: ReturnType<typeof setTimeout> | undefined
function findClients() {
  clearTimeout(timer)
  timer = setTimeout(async () => {
    try {
      clients.value = await loansApi.clients(clientSearch.value)
      if (clients.value.length === 1) form.clientId = clients.value[0]!.id
    } catch (err) {
      showError(err instanceof Error ? err.message : String(err))
    }
  }, 300)
}

const body = (): LoanRequest => ({
  ...form, productId: null, principalAmount: financeAmount.value, termMonths: Number(form.termMonths) || null, notes: form.notes || null,
  goodsDescription: form.goodsDescription || null, goodsBrandModel: form.goodsBrandModel || null, merchantName: null,
  downPaymentAmount: form.downPaymentAmount || 0, scenarioId: null, calculation: null, ratePct: null
})

async function call<T>(action: () => Promise<T>): Promise<T | null> {
  busy.value = true
  errors.value = {}
  try {
    return await action()
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) {
      errors.value = err.problem.errors
      showError(Object.values(err.problem.errors).flat().map((m) => tr(m)).join('\n'))
    } else showError(err instanceof Error ? err.message : String(err))
    return null
  } finally {
    busy.value = false
  }
}

async function create() {
  const loan = await call(() => loansApi.create(body()))
  if (!loan) return
  showSuccess(loan.statusCode === 'IN_APPROVAL' ? `${tr('Finance submitted for credit approval:')} ${loan.loanNumber}` : `${tr('Finance created:')} ${loan.loanNumber}`)
  // a finance in a workflow: New Finance is its first step, so back to the user's Inbox as after every step (Ahmed, 10 Dec 2026);
  // one without a workflow: to the customer's workspace, where it shows on the Finances tab
  router.push(loan.statusCode === 'IN_APPROVAL' ? { name: 'workflow-inbox' } : { name: 'lnd-customer', params: { clientId: loan.clientId } })
}

onMounted(async () => {
  try {
    const [g, sup] = await Promise.all([loansApi.goodsCategories(), loansApi.cfSuppliers()])
    goods.value = g
    suppliers.value = sup
    if (fixedClientId) {
      const ws = await lendingWsApi.customer(fixedClientId)
      clientLabel.value = `${ws.clientName} · ${ws.clientNumber}`
      inactive.value = ws.isActive === false
    }
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
})
</script>

<style scoped>
@import '@/modules/crm/components/crm360.css';
.nf-terms { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 12px; }
.nf-term { padding: 4px 10px; border-radius: 999px; background: #f2f4f6; color: #34495a; font-size: 12px; }
.nf-term b { color: var(--fin-ink); }
.nf-card { padding: 16px 20px; }
.nf-title { display: flex; align-items: center; gap: 8px; margin: 0 0 12px; font-size: 15px; font-weight: 800; }
.nf-title .fa { color: var(--fin-teal, #00636d); }
.nf-grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px 18px; }
.nf-ind { display: flex; align-items: center; gap: 6px; flex-wrap: wrap; margin: 12px 0 0; padding: 8px 10px; border-radius: var(--fin-radius-sm, 8px); background: var(--fin-teal-50, #eef9f8); font-size: 13px; color: #34495a; }
.nf-actions { display: flex; justify-content: flex-end; gap: 8px; margin-top: 16px; padding-top: 14px; border-top: 1px solid #eef1f3; }
.nf-cols { margin-top: 0; }
.nf-pick { margin-top: 6px; }
.nf-hint { display: block; margin-top: 3px; font-weight: 400; }
.nf-old { margin: 0; padding: 8px 14px; background: #fdf6ea; color: #9a5b13; font-weight: 600; }
.nf-from { margin: 0; padding: 8px 14px; }
.nf-drill { cursor: zoom-in; }
.nf-drill td { text-decoration: underline dotted #2b4c7e; text-underline-offset: 4px; }
.nf-drill:hover td, .nf-drill.on td { background: #eef2f8; }
.nf-drill.on { cursor: zoom-out; }
.nf-calc { margin: 0; padding: 12px 16px 14px; border-top: 2px solid #2b4c7e; background: #f7f9fc; color: #1f2937; }
.nf-calc h4 { margin: 4px 0 8px; color: #2b4c7e; font-size: 14px; }
.nf-calc table { width: 100%; border-collapse: collapse; margin-bottom: 10px; }
.nf-calc td { padding: 5px 0; border-bottom: 1px solid #e3e8f0; }
.nf-calc td.n { text-align: end; white-space: nowrap; font-variant-numeric: tabular-nums; }
.nf-calc tr.sub td { font-weight: 700; }
.nf-calc tr.tot td { font-weight: 800; border-top: 2px solid #2b4c7e; border-bottom: 0; }
.nf-calc p { margin: 4px 0; }
.nf-calc .bad { color: #b4231a; }
.nf-calc .good { color: #146b43; }
.nf-muted { color: #5b6472; }
.nf-share { display: inline-block; padding: 3px 10px; border-radius: 999px; font-weight: 700; }
.nf-share.ok { background: #e6f4ec; color: #146b43; }
.nf-share.over { background: #fdecea; color: #b4231a; }
@media (max-width: 900px) {
  .nf-grid { grid-template-columns: 1fr; }
}
</style>
