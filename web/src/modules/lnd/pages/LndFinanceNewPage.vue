<template>
  <!-- Retail Lending > New Finance (consumer finance): step 1 of CF_FINANCE, the main data only (Ahmed, 26 Nov 2026): customer, supplier,
       product, item, price, down payment and term. The instalment shown is indicative, at the product rate: Credit decides the charges,
       and the schedule is built at the Schedule and contract step. From a customer, the customer comes filled in and fixed. -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'lnd-workspace' }">{{ tr('Consumer Finance Workspace') }}</RouterLink><span aria-hidden="true">›</span>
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
    <!-- the layout of Preview 51 (Ahmed, 20 Dec 2026): the customer on a navy bar, the form on the left in three numbered sections with the
         titles above the boxes, the finance and the DBR on the right, staying in view -->
    <template v-else>
      <div v-if="fixedClientId" class="nf-cust">
        <span class="nf-av" aria-hidden="true"><span class="fa fa-user"></span></span>
        <div><small>{{ tr('Customer') }}</small><b>{{ clientLabel }}</b></div>
        <div v-if="check?.incomeVerifiedDate"><small>{{ tr('Income verified on') }}</small><b>{{ formatDate(check.incomeVerifiedDate) }}</b></div>
      </div>
      <div class="nf-grid2">
        <div>
          <section class="cfl-box nf-sec">
            <h3><span class="nf-n"><i>1</i></span>{{ tr('Supplier and product') }}</h3>
            <div class="nf-fs">
              <label v-if="!fixedClientId" class="nf-f nf-w3" :class="bad('clientId')"><span>{{ tr('Customer') }} <b>*</b></span>
                <input v-model="clientSearch" class="fx-search" :placeholder="tr('Type a name, number or national ID')" @input="findClients">
                <select v-if="clients.length" v-model="form.clientId" class="fx-select nf-pick" :size="clients.length > 1 ? Math.min(clients.length, 5) : undefined">
                  <option v-for="c in clients" :key="c.id" :value="c.id">{{ c.name }} · {{ c.code }}</option>
                </select></label>
              <!-- the supplier the goods are bought from (Ahmed, 26 Nov 2026): active suppliers only; its agreement decides the goods and the down payment -->
              <label class="nf-f" :class="bad('supplierApplicationId')"><span>{{ tr('Supplier') }} <b>*</b></span>
                <select v-model="form.supplierApplicationId" class="fx-select">
                  <option :value="null" disabled>{{ suppliers.length ? tr('Choose the supplier') : tr('No active supplier') }}</option>
                  <option v-for="sup in suppliers" :key="sup.applicationId" :value="sup.applicationId">{{ sup.supplierName }} · {{ sup.clientNumber }}</option>
                </select>
                <small v-if="supplier" class="nf-hint">{{ tr('Agreement') }} <span dir="ltr">{{ supplier.applicationRef }}</span> · {{ tr('commission') }} {{ supplier.commissionPct }}% ·
                  {{ tr('we pay after') }} {{ supplier.paymentDays }} {{ tr('days') }} · {{ tr('delivers within') }} {{ supplier.deliveryDays }} {{ tr('days') }}</small></label>
              <label class="nf-f" :class="bad('goodsCategoryCode')"><span>{{ tr('Product') }} <b>*</b></span>
                <select v-model="form.goodsCategoryCode" class="fx-select" :disabled="!supplier">
                  <option :value="null" disabled>{{ supplier ? tr('Choose the product') : tr('Choose the supplier first') }}</option>
                  <option v-for="g in supplierGoods" :key="g.code" :value="g.code">{{ tr(g.name) }}</option>
                </select></label>
              <div class="nf-f"><span>{{ tr('Down payment taken by') }}</span>
                <span class="fs-val">{{ supplier ? tr(supplier.downPaymentCollectorCode === 'COMPANY' ? 'Us' : 'Supplier') : '—' }}</span>
                <small v-if="supplier" class="nf-hint">{{ tr('From the agreement') }}</small></div>
              <label class="nf-f nf-w3"><span>{{ tr('Notes') }}</span><input v-model="form.notes" class="fx-search" maxlength="2000"></label>
            </div>
          </section>

          <section class="cfl-box t-teal nf-sec">
            <h3><span class="nf-n"><i>2</i></span>{{ tr('Financed item') }}</h3>
            <div class="nf-fs">
              <label class="nf-f nf-w2" :class="bad('goodsDescription')"><span>{{ tr('Item description') }} <b>*</b></span>
                <input v-model="form.goodsDescription" class="fx-search" maxlength="300" :placeholder="tr('e.g. Samsung 55 inch TV')"></label>
              <label class="nf-f" :class="bad('goodsBrandModel')"><span>{{ tr('Brand / model') }}</span><input v-model="form.goodsBrandModel" class="fx-search" maxlength="200"></label>
              <label class="nf-f" :class="bad('goodsPriceAmount')"><span>{{ tr('Item price') }} ({{ tr('EGP') }}) <b>*</b></span>
                <input v-model.number="form.goodsPriceAmount" type="number" min="0" step="any" class="fx-search"></label>
              <label class="nf-f" :class="bad('downPaymentAmount')"><span>{{ tr('Down payment') }} ({{ tr('EGP') }})<b v-if="minDown"> *</b></span>
                <input v-model.number="form.downPaymentAmount" type="number" min="0" step="any" class="fx-search">
                <small v-if="minDown !== null" class="nf-hint">{{ tr('At least') }} {{ supplier!.minDownPaymentPct }}% = {{ money(minDown) }}</small></label>
              <label class="nf-f" :class="bad('termMonths')"><span>{{ tr('Term (months)') }} <b>*</b></span>
                <input v-model.number="form.termMonths" type="number" min="1" step="1" class="fx-search"></label>
            </div>
          </section>

          <!-- FRA income check (Ahmed, 15 Dec 2026): all monthly instalments cannot be over the limit of the verified income -->
          <section class="cfl-box t-brown nf-sec">
            <h3><span class="nf-n"><i>3</i></span>{{ tr('Income') }}</h3>
            <div class="nf-fs">
              <label class="nf-f" :class="bad('monthlyIncomeAmount')"><span>{{ tr('Verified monthly income') }} ({{ tr('EGP') }}) <b>*</b></span>
                <input v-model.number="form.monthlyIncomeAmount" type="number" min="0" step="any" class="fx-search">
                <small v-if="check?.isVerificationOld" class="nf-hint nf-old">{{ tr('Income verified more than') }} {{ check.verifyMonths }} {{ tr('months ago, please verify again.') }}</small></label>
              <label class="nf-f" :class="bad('otherLendersInstalmentsAmount')"><span>{{ tr("Other lenders' instalments / month") }} ({{ tr('EGP') }}) <b>*</b></span>
                <input v-model.number="form.otherLendersInstalmentsAmount" type="number" min="0" step="any" class="fx-search"></label>
            </div>
          </section>

          <div class="nf-actions">
            <RouterLink :to="back" class="fx-btn"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Cancel') }}</RouterLink>
            <button type="button" class="fx-btn fx-btn--primary" :disabled="busy" @click="create">
              <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Create Finance') }}
            </button>
          </div>
        </div>

        <div class="nf-side">
          <div class="cfl-key">
            <!-- New Finance posts nothing: its Rules and GL shows this step only -->
            <h3>{{ tr('Finance') }}<small>{{ tr('indicative') }}</small><CfRulesButton :loan-id="null" step="CF_NEW" :title="tr('New Finance')" /></h3>
            <div class="cfl-tiles">
              <div class="cfl-tile"><small>{{ tr('Item price') }}</small><b>{{ form.goodsPriceAmount ? money(Number(form.goodsPriceAmount)) : '—' }}</b></div>
              <div class="cfl-tile"><small>{{ tr('Down payment') }}</small><b>{{ form.downPaymentAmount ? money(Number(form.downPaymentAmount)) : '—' }}</b></div>
              <div class="cfl-tile" :class="bad('principalAmount')"><small>{{ tr('Finance amount') }}</small><b>{{ financeAmount === null ? '—' : money(financeAmount) }}</b></div>
              <div class="cfl-tile"><small>{{ tr('About, per instalment') }}</small><b>{{ indicative ? money(indicative.installmentAmount) : '—' }}</b></div>
            </div>
            <p v-if="indicative" class="cfl-note">{{ indicative.installmentCount }} × {{ money(indicative.installmentAmount) }} {{ tr('at the product rate') }} {{ indicative.annualRatePct }}%</p>
          </div>
          <DbrBox class="t-brown" :check="check" :income="income" :others="others" :this-instalment="indicative ? indicative.installmentAmount : null"
                  :this-text="indicative ? `${indicative.installmentCount} × ${money(indicative.installmentAmount)} ${tr('at')} ${indicative.annualRatePct}%` : null" />
        </div>
      </div>
    </template>
  </div>
</template>

<script setup lang="ts">
import CfRulesButton from '../components/CfRulesButton.vue'
import DbrBox from '../components/DbrBox.vue'
import '../components/cf-layout.css'
import '@/shared/styles/form-style.css'
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ApiError } from '@/shared/api/http'
import { askConfirm, showError, showSuccess } from '@/shared/feedback/feedback'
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
const income = computed(() => (Number(form.monthlyIncomeAmount) || null))
const others = computed(() => (form.otherLendersInstalmentsAmount === null || form.otherLendersInstalmentsAmount === undefined || String(form.otherLendersInstalmentsAmount) === ''
  ? null : Number(form.otherLendersInstalmentsAmount) || 0))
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
  downPaymentAmount: form.downPaymentAmount || 0, scenarioId: null, calculation: null, ratePct: null,
  // an emptied number box is '' (not a number): sent as nothing, so the API says the field is required
  monthlyIncomeAmount: num(form.monthlyIncomeAmount), otherLendersInstalmentsAmount: num(form.otherLendersInstalmentsAmount)
})
const num = (v: unknown): number | null => (v === '' || v === null || v === undefined || Number.isNaN(Number(v)) ? null : Number(v))

async function call<T>(action: () => Promise<T>): Promise<T | null> {
  busy.value = true
  errors.value = {}
  try {
    return await action()
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) {
      errors.value = err.problem.errors
      // the banned goods warning is asked as a question, not shown as an error
      if (!err.problem.errors.bannedConfirmed) showError(Object.values(err.problem.errors).flat().map((m) => tr(m)).join('\n'))
    } else showError(err instanceof Error ? err.message : String(err))
    return null
  } finally {
    busy.value = false
  }
}

async function create() {
  let loan = await call(() => loansApi.create(body()))
  // the item mentions a banned good (22 Dec 2026): a warning; the user confirms to continue or goes back to change it
  const warning = errors.value.bannedConfirmed?.[0]
  if (!loan && warning && await askConfirm(tr(warning), { ok: tr('Continue'), cancel: tr('Go back') })) {
    loan = await call(() => loansApi.create({ ...body(), bannedConfirmed: true }))
  }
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
.nf-actions { display: flex; justify-content: flex-end; gap: 10px; margin-top: 4px; }
.nf-cust { display: flex; align-items: center; flex-wrap: wrap; gap: 12px 32px; padding: 12px 20px; margin-bottom: 16px; border-radius: 10px; background: #2b4c7e; color: #fff; }
.nf-cust small { display: block; font-size: 12.5px; color: #c9d6e8; }
.nf-cust b { font-size: 16px; font-weight: 600; }
.nf-av { display: grid; place-items: center; width: 40px; height: 40px; border-radius: 50%; background: rgba(255, 255, 255, .18); }
.nf-grid2 { display: grid; grid-template-columns: minmax(0, 1fr) 400px; gap: 16px; align-items: start; }
.nf-side { position: sticky; top: 12px; display: grid; gap: 16px; }
.nf-sec { margin-bottom: 16px; }
.nf-n { display: inline-grid; place-items: center; width: 22px; height: 22px; border-radius: 50%; background: currentColor; font-size: 12px; }
.nf-n i { color: #fff; font-style: normal; font-weight: 600; }
.nf-fs { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 16px 18px; padding: 16px 18px; }
.nf-f { display: flex; flex-direction: column; min-width: 0; }
.nf-f > span { margin-bottom: 6px; font-size: 13px; color: #34495e; }
.nf-f > span b { color: #c0392b; font-weight: 400; }
.nf-f .fx-search, .nf-f .fx-select { width: 100%; max-width: none; height: 40px; flex: none; }
.nf-w2 { grid-column: span 2; }
.nf-w3 { grid-column: 1 / -1; }
.nf-cols { margin-top: 0; }
.nf-pick { margin-top: 6px; }
.nf-hint { display: block; margin-top: 5px; font-size: 12.5px; color: #34495e; }
.nf-old { color: #9a5b13; font-weight: 600; }
.nf-from { margin: 0; padding: 8px 14px; }
@media (max-width: 1100px) { .nf-grid2 { grid-template-columns: 1fr; } .nf-side { position: static; } }
@media (max-width: 800px) { .nf-fs { grid-template-columns: 1fr; } .nf-w2, .nf-w3 { grid-column: auto; } }
</style>
