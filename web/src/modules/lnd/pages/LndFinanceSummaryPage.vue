<template>
  <!-- Finance summary page (14 Dec 2026: a page, not a popup; Back returns to the calling page). Agreed with Ahmed, 13 Dec 2026, fs-preview2; redesigned 14 Dec 2026, Finance summary preview): everything about a finance as of the business date, read only.
       Overview: balances, interest, delinquency with the times past due, schedule, payments, booking. Schedule: every instalment with its
       due and interest dates, what was due and paid, when, and how early or late. -->
  <div class="fx fs">
    <div class="fx-head">
      <div>
        <nav class="fs-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink :to="{ name: 'lnd-loan', params: { loanId } }">{{ s?.loanNumber ?? tr('Finance') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr('Finance summary') }}</b>
        </nav>
        <h1>{{ tr('Finance summary') }} · {{ s?.loanNumber ?? '' }}
          <span v-if="s" class="fs-chip" :class="'st-' + s.statusCode.toLowerCase()">{{ s.statusCode === 'DELINQUENT' ? `${tr('Delinquent')} · ${s.daysLate} ${tr('days')}` : tr(s.statusLabel) }}</span></h1>
        <div v-if="s" class="fs-sub">{{ s.clientName }}<template v-if="s.goods"> · {{ s.goods }}</template> · {{ tr('as of') }} {{ formatDate(s.asOf) }}
          <span class="fs-batch"><span class="fa fa-moon-o" aria-hidden="true"></span>{{ tr('Last night batch') }}: {{ s.lastEodDate ? formatDate(s.lastEodDate) : '—' }}</span></div>
      </div>
      <div class="fx-actions">
        <button type="button" class="fx-btn" @click="back"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back') }}</button>
      </div>
    </div>
      <div class="fs-dlg">
        <div v-if="!s" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
        <template v-else>
          <div class="fs-tabs" role="tablist">
            <button type="button" role="tab" class="fs-tab" :class="{ on: tab === 'o' }" :aria-selected="tab === 'o'" @click="tab = 'o'">{{ tr('Overview') }}</button>
            <button type="button" role="tab" class="fs-tab" :class="{ on: tab === 's' }" :aria-selected="tab === 's'" @click="tab = 's'">{{ tr('Schedule') }} ({{ s.installments.length }})</button>
          </div>

          <div v-if="tab === 'o'" class="fs-body">
            <!-- a written-off finance (24 Dec 2026): nothing is due in the books any more; the cards show what was written off -->
            <div v-if="s.statusCode === 'WRITTEN_OFF'" class="fs-big">
              <div class="fs-k o"><i class="fa fa-ban k3" aria-hidden="true"></i><span><small>{{ tr('Written off on') }} {{ wo?.decidedAt ? formatDate(wo.decidedAt.slice(0, 10)) : '—' }}</small><b>{{ wo ? m(wo.figures.totalAmount) : '—' }}</b></span></div>
              <div class="fs-k"><i class="fa fa-balance-scale k1" aria-hidden="true"></i><span><small>{{ tr('Principal written off') }}</small><b>{{ wo ? m(wo.figures.principalAmount) : '—' }}</b></span></div>
              <div class="fs-k"><i class="fa fa-percent k2" aria-hidden="true"></i><span><small>{{ tr('Interest, late fees and charges written off') }}</small><b>{{ wo ? m(wo.figures.totalAmount - wo.figures.principalAmount) : '—' }}</b></span></div>
            </div>
            <div v-else class="fs-big">
              <div class="fs-k"><i class="fa fa-balance-scale k1" aria-hidden="true"></i><span><small :title="help('Current balance (principal due)')">{{ tr('Current balance (principal due)') }}</small><b>{{ m(s.currentBalance) }}</b></span></div>
              <div class="fs-k"><i class="fa fa-line-chart k2" aria-hidden="true"></i><span><small :title="help('Amortized balance (as of today)')">{{ tr('Amortized balance (as of today)') }}</small><b>{{ m(s.amortizedBalance) }}</b></span></div>
              <div class="fs-k o"><i class="fa fa-exclamation-circle k3" aria-hidden="true"></i><span><small :title="help('Overdue now')">{{ tr('Overdue now') }}</small><b>{{ m(s.overdueNow) }}</b></span></div>
            </div>
            <!-- Financing Balances (Ahmed, 14 Dec 2026): what the customer owes today, its parts adding up to the payoff -->
            <section class="fs-card fs-hl"><h3><span class="fa fa-calculator" aria-hidden="true"></span>{{ tr('Financing Balances') }}</h3>
              <div class="fs-row"><span :title="help('Principal due')">{{ tr('Principal due') }}</span><b>{{ n(s.payoffPrincipal) }}</b></div>
              <div class="fs-row"><span :title="help('Interest due')">{{ tr('Interest due') }}</span><b :class="{ 'fs-neg': (s.payoffInterest ?? 0) < 0 }">{{ n(s.payoffInterest) }}</b></div>
              <div class="fs-row"><span :title="help('Charges due')">{{ tr('Charges due') }}</span><b>{{ n(s.payoffCharges) }}</b></div>
              <div class="fs-row"><span :title="help('Late fees due')">{{ tr('Late fees due') }}</span><b>{{ n(s.payoffLateFees) }}</b></div>
              <div v-if="(s.payoffSettlementFee ?? 0) > 0" class="fs-row"><span :title="help('Early settlement fee')">{{ tr('Early settlement fee') }}</span><b>{{ n(s.payoffSettlementFee) }}</b></div>
              <div class="fs-pay"><span :title="help('Pay off')">{{ tr('Pay off') }}</span><span>{{ n(s.payoffToday) }}</span></div>
            </section>
            <!-- the upfront claim (15 Dec 2026): charges, insurance and the down payment we take, paid apart from the bills -->
            <section v-if="s.claimStatusCode && s.claimStatusCode !== 'NONE'" class="fs-card"><h3><span class="fa fa-flag-o" aria-hidden="true"></span>{{ tr('Upfront Claim') }}
              <small class="fs-claim-st">{{ tr(CLAIM_LABELS[s.claimStatusCode] ?? s.claimStatusCode) }}</small></h3>
              <div class="fs-row"><span :title="help('Claim charges')">{{ tr('Charges') }}</span><b>{{ m(s.claimCharges) }}</b></div>
              <div class="fs-row"><span :title="help('Claim insurance')">{{ tr('Insurance') }}</span><b>{{ m(s.claimInsurance) }}</b></div>
              <div class="fs-row"><span :title="help('Claim down payment')">{{ tr('Down payment') }}</span><b>{{ m(s.claimDownPayment) }}</b></div>
              <div class="fs-row"><span :title="help('Claim paid')">{{ tr('Paid') }}</span><b>{{ m(s.claimPaid) }}</b></div>
              <div class="fs-row"><span :title="help('Claim outstanding')">{{ tr('Outstanding') }}</span><b>{{ m((s.claimAmount ?? 0) - s.claimPaid) }}</b></div>
            </section>
            <section class="fs-card"><h3><span class="fa fa-percent" aria-hidden="true"></span>{{ tr('Interest Information') }}</h3>
              <div class="fs-row"><span :title="help('Yearly rate')">{{ tr('Yearly rate') }}</span><b>{{ s.annualRatePct.toFixed(2) }}%</b></div>
              <div class="fs-row"><span :title="help('Schedule type')">{{ tr('Schedule type') }}</span><b>{{ tr(SCHEDULE_TYPES[s.interestMethodCode] ?? s.interestMethodCode) }}</b></div>
              <div class="fs-row"><span :title="help('Day basis')">{{ tr('Day basis') }}</span><b>{{ BASIS[s.dayCountCode] ?? s.dayCountCode }}</b></div>
              <div class="fs-row"><span :title="help('Accrued to date')">{{ tr('Accrued to date') }}</span><b>{{ m(s.interestAccrued) }}</b></div>
              <div class="fs-row"><span :title="help('In suspense')">{{ tr('In suspense') }}</span><b>{{ m(s.interestSuspense) }}</b></div>
            </section>
            <section class="fs-card"><h3><span class="fa fa-money" aria-hidden="true"></span>{{ tr('Payments') }}</h3>
              <div class="fs-row"><span :title="help('Total paid')">{{ tr('Total paid') }}</span><b>{{ m(s.totalPaid) }}</b></div>
              <div class="fs-row"><span :title="help('Principal paid')">{{ tr('Principal paid') }}</span><b>{{ m(s.principalPaid) }}</b></div>
              <div class="fs-row"><span :title="help('Interest paid')">{{ tr('Interest paid') }}</span><b>{{ m(s.interestPaidTotal) }}</b></div>
              <div class="fs-row"><span :title="help('Fees paid')">{{ tr('Fees paid') }}</span><b>{{ m(s.feesPaid) }}</b></div>
              <div class="fs-row"><span :title="help('Last payment date')">{{ tr('Last payment date') }}</span><b>{{ s.lastPaymentDate ? formatDate(s.lastPaymentDate) : '—' }}</b></div>
              <div class="fs-row"><span :title="help('Last payment amount')">{{ tr('Last payment amount') }}</span><b>{{ s.lastPaymentAmount == null ? '—' : m(s.lastPaymentAmount) }}</b></div>
            </section>
            <section class="fs-card"><h3><span class="fa fa-clock-o" aria-hidden="true"></span>{{ tr(s.statusCode === 'WRITTEN_OFF' ? 'Delinquency at write-off' : 'Delinquency') }}</h3>
              <div class="fs-row"><span :title="help('Days late')">{{ tr('Days late') }}</span><b>{{ s.daysLate }}</b></div>
              <div class="fs-row"><span :title="help('Bucket')">{{ tr('Bucket') }}</span><b>{{ tr(s.bucket) }}</b></div>
              <div class="fs-row"><span :title="help('Delinquent amount')">{{ tr('Delinquent amount') }}</span><b>{{ m(s.overdueAmount) }}</b></div>
              <div class="fs-row fs-subrow"><span :title="help('Delinquent principal')">{{ tr('Delinquent principal') }}</span><b>{{ m(s.delinquentPrincipal) }}</b></div>
              <div class="fs-row fs-subrow"><span :title="help('Delinquent interest')">{{ tr('Delinquent interest') }}</span><b>{{ m(s.delinquentInterest) }}</b></div>
              <div class="fs-row fs-subrow"><span :title="help('Delinquent late fees')">{{ tr('Delinquent late fees') }}</span><b>{{ m(s.delinquentLateFees) }}</b></div>
              <div v-if="s.delinquentOther" class="fs-row fs-subrow"><span>{{ tr('Delinquent charges & insurance') }}</span><b>{{ m(s.delinquentOther) }}</b></div>
              <div class="fs-row"><span :title="help('Delinquent instalments')">{{ tr('Delinquent instalments') }}</span><b>{{ s.overdueCount }}</b></div>
              <div class="fs-row"><span :title="help('Non-accrual')">{{ tr('Non-accrual') }}</span><b>{{ tr(s.isNonAccrual ? 'Yes' : 'No') }}</b></div>
              <div class="fs-row"><span :title="help('Proposed for write-off')">{{ tr('Proposed for write-off') }}</span><b>{{ tr(s.isWriteOffProposed ? 'Yes' : 'No') }}</b></div>
              <div class="fs-row"><span :title="help('Worst days late ever')">{{ tr('Worst days late ever') }}</span><b>{{ s.worstDaysLate }}</b></div>
              <div class="fs-dpd">
                <div><small>1-29</small><b>{{ s.late1To29 }}</b></div><div><small>30+</small><b>{{ s.late30 }}</b></div><div><small>60+</small><b>{{ s.late60 }}</b></div>
                <div><small>90+</small><b>{{ s.late90 }}</b></div><div><small>120+</small><b>{{ s.late120 }}</b></div>
              </div>
            </section>
            <section class="fs-card"><h3><span class="fa fa-calendar" aria-hidden="true"></span>{{ tr('Schedule') }}</h3>
              <div class="fs-bar"><i :style="{ width: (s.installmentCount ? 100 * s.installmentsPaid / s.installmentCount : 0) + '%' }"></i></div>
              <div class="fs-row"><span :title="help('Instalments paid')">{{ tr('Instalments paid') }}</span><b>{{ s.installmentsPaid }}</b></div>
              <div class="fs-row"><span :title="help('Instalments')">{{ tr('Instalments') }}</span><b>{{ s.installmentCount }}</b></div>
              <div class="fs-row"><span :title="help('Instalment')">{{ tr('Instalment') }}</span><b>{{ m(s.installmentAmount) }}</b></div>
              <div class="fs-row"><span :title="help('Next due date')">{{ tr('Next due date') }}</span><b>{{ s.nextDueDate ? formatDate(s.nextDueDate) : '—' }}</b></div>
              <div class="fs-row"><span :title="help('Next due amount')">{{ tr('Next due amount') }}</span><b>{{ s.nextDueDate ? m(s.nextDueAmount ?? 0) : '—' }}</b></div>
              <div class="fs-row"><span :title="help('First due')">{{ tr('First due') }}</span><b>{{ formatDate(s.firstDueDate) }}</b></div>
              <div class="fs-row"><span :title="help('Maturity')">{{ tr('Maturity') }}</span><b>{{ formatDate(s.maturityDate) }}</b></div>
              <div class="fs-row"><span :title="help('Financed amount')">{{ tr('Financed amount') }}</span><b>{{ m(s.financeAmount) }}</b></div>
              <div class="fs-row"><span :title="help('Term')">{{ tr('Term') }}</span><b>{{ s.termMonths }} {{ tr('months') }}</b></div>
              <div class="fs-row"><span :title="help('Total interest (schedule)')">{{ tr('Total interest (schedule)') }}</span><b>{{ m(s.totalInterest) }}</b></div>
            </section>
            <section class="fs-card"><h3><span class="fa fa-truck" aria-hidden="true"></span>{{ tr('Booking') }}</h3>
              <div class="fs-row"><span :title="help('Delivered and booked on')">{{ tr('Delivered and booked on') }}</span><b>{{ s.deliveryDate ? formatDate(s.deliveryDate) : '—' }}</b></div>
              <div class="fs-row"><span :title="help('Net paid to supplier')">{{ tr('Net paid to supplier') }}</span><b>{{ s.supplierPaid == null ? '—' : m(s.supplierPaid) }}</b></div>
              <div class="fs-row"><span :title="help('Paid from')">{{ tr('Paid from') }}</span><b>{{ s.supplierPaidFrom ? tr(s.supplierPaidFrom) : '—' }}</b></div>
              <div class="fs-row"><span :title="help('Upfront claim amount')">{{ tr('Upfront claim amount') }}</span><b>{{ s.claimStatusCode ? m(s.claimAmount ?? 0) : '—' }}</b></div>
              <div class="fs-row"><span :title="help('Upfront claim status')">{{ tr('Upfront claim status') }}</span><b>{{ s.claimStatusCode ? tr(CLAIM_LABELS[s.claimStatusCode] ?? s.claimStatusCode) : '—' }}</b></div>
              <div class="fs-row"><span :title="help('Holiday rule')">{{ tr('Holiday rule') }}</span><b>{{ tr(HOLIDAY[s.holidayRuleCode] ?? s.holidayRuleCode) }}</b></div>
            </section>
          </div>

          <div v-else class="fs-sched">
            <table class="fx-table fs-table">
              <thead><tr><th>#</th><th>{{ tr('Due date') }}</th><th>{{ tr('Interest date') }}</th><th class="fx-r">{{ tr('Principal') }}</th><th class="fx-r">{{ tr('Interest') }}</th>
                <th class="fx-r">{{ tr('Late fee') }}</th><th class="fx-r">{{ tr('Total due') }}</th><th class="fx-r">{{ tr('Paid') }}</th><th>{{ tr('Paid on') }}</th>
                <th class="fx-r">{{ tr('Days') }}</th><th>{{ tr('Status') }}</th></tr></thead>
              <tbody>
                <tr v-for="i in s.installments" :key="i.installmentNo">
                  <td>{{ i.installmentNo }}</td><td>{{ formatDate(i.dueDate) }}</td><td>{{ formatDate(i.interestDate) }}</td>
                  <td class="fx-r">{{ m(i.principal) }}</td><td class="fx-r">{{ m(i.interest) }}</td><td class="fx-r">{{ m(i.lateFee) }}</td>
                  <td class="fx-r">{{ m(i.totalDue) }}</td><td class="fx-r">{{ m(i.paid) }}</td><td>{{ i.paidDate ? formatDate(i.paidDate) : '—' }}</td>
                  <td class="fx-r" :class="i.days == null ? '' : i.days < 0 ? 'fs-e' : i.days > 0 ? 'fs-l' : ''">{{ days(i.days) }}</td>
                  <td><span class="fs-st" :class="'s-' + i.statusCode.toLowerCase()">{{ tr(ST[i.statusCode]) }}</span></td>
                </tr>
              </tbody>
              <tfoot><tr><td colspan="11">{{ tr('Totals') }}: {{ tr('principal') }} {{ m(sum('principal')) }} · {{ tr('interest') }} {{ m(sum('interest')) }} ·
                {{ tr('late fees') }} {{ m(sum('lateFee')) }} · {{ tr('paid') }} {{ m(sum('paid')) }}</td></tr></tfoot>
            </table>
          </div>
        </template>
      </div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { onMounted, ref } from 'vue'
import { SCHEDULE_TYPES } from '../frequency'
import { useRouter } from 'vue-router'
import { showError } from '@/shared/feedback/feedback'
import { writeOffsApi, type WriteOff } from '../api/writeOffs.api'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { tr } from '@/shared/layout/language'
import { CLAIM_LABELS, loansApi, type FinanceSummary, type FinanceSummaryInstallment } from '../api/loans.api'

const props = defineProps<{ loanId: number }>()
const router = useRouter()
// back to the page it was opened from; opened directly, the finance
function back() {
  if (window.history.state?.back) router.back()
  else void router.push({ name: 'lnd-loan', params: { loanId: props.loanId } })
}

const BASIS: Record<string, string> = { ACT_365: 'Actual/365', ACT_360: 'Actual/360', ACT_ACT: 'Actual/Actual', '30_360': '30/360', '30_365': '30/365', '30_ACT': '30/Actual' }
const HOLIDAY: Record<string, string> = { MODIFIED_FORWARD: 'Next business day (same month)', FORWARD: 'Next business day', BACKWARD: 'Business day before', NONE: 'Keep the date' }
const ST: Record<FinanceSummaryInstallment['statusCode'], string> = {
  PAID_EARLY: 'Paid early', PAID_ON_TIME: 'Paid on time', PAID_LATE: 'Paid late', PART_PAID: 'Part paid', OVERDUE: 'Overdue', NOT_DUE: 'Not due', RESCHEDULED: 'Rescheduled',
}
const s = ref<FinanceSummary | null>(null)
const tab = ref<'o' | 's'>('o')
const m = (n: number) => formatAmount(Math.round(n * 100) / 100)
// quick help on each balance (Ahmed, 14 Dec 2026): shown when the mouse is over the label
const HELP: Record<string, string> = {
  'Current balance (principal due)': 'All principal not paid yet, due or not.',
  'Amortized balance (as of today)': 'Principal still due on the instalments whose period has not ended.',
  'Overdue now': 'Everything unpaid on instalments past their due date.',
  'Principal due': 'All principal not paid yet; the customer pays it in full to settle.',
  'Interest due': 'Interest overdue plus interest earned to today, less interest paid ahead; below zero when paid in advance.',
  'Fees due': 'Late fees, charges and insurance overdue, plus the early settlement fee.',
  'Charges due': 'Charges and insurance on the bills due and not paid.',
  'Late fees due': 'Late fees charged and not paid.',
  'Early settlement fee': 'The fee if the customer pays off today (none inside the early payment window).',
  'Claim charges': 'The upfront charges in the claim.',
  'Claim insurance': 'The life and disability insurance premium in the claim, due to the insurer.',
  'Claim down payment': 'The down payment we take, held for the supplier.',
  'Claim paid': 'What the customer has paid of the claim.',
  'Claim outstanding': 'What is still to be paid of the claim, in Collection › Pay Customer Dues.',
  'Pay off': 'What the customer pays to settle the finance in full today.',
  'Yearly rate': 'The yearly interest rate of the finance.',
  'Schedule type': 'How the instalments are built: equal instalments on the declining balance, equal principal and interest, or fixed principal with interest on the balance.',
  'Day basis': 'Days in the year used for daily interest: 360 or 365.',
  'Accrued to date': 'Interest the night batch has accrued so far.',
  'In suspense': 'Interest of a non-accrual finance kept out of income until paid.',
  'Total paid': 'All the customer paid on the instalments.',
  'Principal paid': 'Principal the customer paid.',
  'Interest paid': 'Interest the customer paid, including interest paid in advance.',
  'Fees paid': 'Late fees, charges and insurance the customer paid.',
  'Last payment date': 'The day of the latest payment.',
  'Last payment amount': 'The amount of the latest payment.',
  'Days late': 'Days since the oldest unpaid instalment fell due.',
  'Bucket': 'Delinquency group by days late: Current, 1-30, 31-60, 61-90, 90+.',
  'Delinquent amount': 'Everything unpaid on instalments past their due date.',
  'Delinquent principal': 'Principal unpaid on instalments past their due date.',
  'Delinquent interest': 'Interest unpaid on instalments past their due date.',
  'Delinquent late fees': 'Late fees charged and not paid.',
  'Delinquent charges & insurance': 'Charges and insurance unpaid on instalments past their due date.',
  'Delinquent instalments': 'Number of instalments past their due date and not paid in full.',
  'Non-accrual': 'Yes when interest is no longer taken to income (long overdue).',
  'Proposed for write-off': 'Yes when the finance is proposed to be written off.',
  'Worst days late ever': 'The most days late this finance has ever reached.',
  'Instalments paid': 'Instalments paid in full.',
  'Instalments': 'All instalments of the schedule.',
  'Instalment': 'The regular instalment amount.',
  'Next due date': 'The due date of the next instalment.',
  'Next due amount': 'What is due on the next instalment.',
  'First due': 'The due date of the first instalment.',
  'Maturity': 'The due date of the last instalment.',
  'Financed amount': 'Goods price less the down payment; the schedule is built on it.',
  'Term': 'The finance period in months.',
  'Total interest (schedule)': 'All interest of the schedule as created.',
  'Delivered and booked on': 'The day the goods were delivered and the finance was booked.',
  'Net paid to supplier': 'Financed amount less the supplier commission.',
  'Paid from': 'Where the supplier payment came from.',
  'Upfront claim amount': 'Charges (and down payment, when we collect it) the customer pays before delivery.',
  'Upfront claim status': 'Whether the upfront claim is paid.',
  'Holiday rule': 'How a due date on a holiday is moved.'
}
const help = (k: string) => tr(HELP[k] ?? '')
const n = (v: number | null) => (v == null ? '—' : m(v))
const days = (d: number | null) => (d == null ? '—' : d < 0 ? `${-d} ${tr('early')}` : d > 0 ? `${d} ${tr('late')}` : '0')
const sum = (k: 'principal' | 'interest' | 'lateFee' | 'paid') => (s.value?.installments ?? []).reduce((t, i) => t + i[k], 0)

// the approved write-off of a written-off finance: its date and amounts
const wo = ref<WriteOff | null>(null)
onMounted(async () => {
  try {
    s.value = await loansApi.summary(props.loanId)
    if (s.value.statusCode === 'WRITTEN_OFF')
      wo.value = (await writeOffsApi.get(props.loanId)).requests.find((r) => r.statusCode === 'APPROVED') ?? null
  } catch (e) {
    showError(e instanceof Error ? e.message : String(e))
  }
})
</script>

<style scoped>
.fs-dlg { background: #f6f8f9; border: 1px solid #e3e8ec; border-radius: 14px; color: #10223a; font-size: 14px; }
.fs-crumbs { display: flex; gap: 6px; align-items: center; font-size: 13px; color: #2b3d4f; }
.fs-crumbs a { color: #0f6e6e; text-decoration: none; }
.fs-sub { color: #2b3d4f; font-size: 14px; display: flex; flex-wrap: wrap; align-items: center; gap: 4px; }
.fs h1 { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; }
.fs-chip { border-radius: 999px; padding: 3px 10px; font-size: 13px; font-weight: 600; background: #e8eef6; color: #2b4c7e; }
.fs-chip.st-delinquent { background: #fff1e6; color: #9a4a08; }
.fs-chip.st-non_accrual, .fs-chip.st-written_off { background: #fdeceb; color: #b42318; }
.fs-chip.st-closed { background: #eef1f3; color: #34495a; }
.fs-tabs { display: flex; gap: 6px; padding: 12px 20px 0; }
.fs-tab { padding: 8px 16px; border: 1px solid transparent; border-bottom: 0; border-radius: 8px 8px 0 0; background: #e9eef1; color: #2b3d4f; font: 500 14px inherit; cursor: pointer; }
.fs-tab.on { background: #fff; color: #0f6e6e; border-color: #e3e8ec; }
.fs-body { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 14px; padding: 16px 20px; }
@media (max-width: 900px) { .fs-body { grid-template-columns: 1fr; } .fs-big { grid-template-columns: 1fr 1fr !important; } .fs-wide { grid-column: auto !important; } }
.fs-big { grid-column: 1 / -1; display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 14px; }
.fs-k { background: #fff; border: 1px solid #e3e8ec; border-radius: 12px; padding: 12px 16px; display: flex; gap: 12px; align-items: center; }
.fs-k > i { width: 38px; height: 38px; border-radius: 10px; display: grid; place-items: center; font-size: 17px; flex: none; }
.fs-k .k1 { background: #e6f3f3; color: #0f6e6e; }
.fs-k .k2 { background: #eef1f4; color: #2b3d4f; }
.fs-k .k3 { background: #fff1e6; color: #b4570e; }
.fs-batch { display: inline-flex; gap: 6px; align-items: center; margin-inline-start: 10px; background: #fff; border: 1px solid #d5dde3; border-radius: 999px; padding: 2px 12px; font-size: 13px; font-weight: 500; color: #10223a; }
.fs-batch .fa { color: #0f6e6e; }
.fs-card.fs-hl { border: 2px solid #0f6e6e; }
.fs-neg { color: #b42318; }
.fs-pay { display: flex; justify-content: space-between; border-top: 2px solid #10223a; margin-top: 6px; padding-top: 8px; font-size: 18px; font-weight: 600; color: #2b4c7e; }
.fs-k small { display: block; color: #2b3d4f; font-size: 12.5px; }
.fs-k b { font-size: 22px; font-weight: 600; }
.fs-k.t b { color: #0f6e6e; }
.fs-k.o b { color: #b4570e; }
.fs-card { background: #fff; border: 1px solid #e3e8ec; border-radius: 12px; padding: 12px 14px; }
.fs-card h3 { margin: 0 0 8px; font-size: 15px; font-weight: 600; letter-spacing: 0; text-transform: none; color: #2b4c7e; display: flex; gap: 8px; align-items: center; }
.fs-claim-st { margin-inline-start: auto; font-size: 12px; letter-spacing: 0; text-transform: none; color: #10223a; font-weight: 600; }
.fs-wide { grid-column: 1 / 3; }
.fs-row { display: flex; justify-content: space-between; gap: 10px; padding: 6px 0; border-bottom: 1px dashed #eef1f3; }
.fs-row:last-child { border: 0; }
.fs-row span { color: #2b3d4f; cursor: help; }
.fs-row.fs-subrow span { padding-inline-start: 16px; }
.fs-row.fs-subrow b { font-weight: 600; }
.fs-row b { text-align: end; font-weight: 500; }
.fs-dpd { display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 8px; margin-top: 6px; }
.fs-dpd div { border: 1px solid #e3e8ec; border-radius: 8px; padding: 6px; text-align: center; }
.fs-dpd small { display: block; font-size: 11.5px; color: #2b3d4f; }
.fs-dpd b { font-size: 16px; }
.fs-note { margin-top: 4px; font-size: 11.5px; color: #2b3d4f; }
.fs-bar { height: 8px; border-radius: 6px; background: #e9eef1; overflow: hidden; margin: 6px 0 8px; }
.fs-bar i { display: block; height: 100%; background: #0f6e6e; }
.fs-sched { padding: 0 20px 16px; overflow-x: auto; }
.fs-table { width: 100%; border-collapse: collapse; background: #fff; border: 1px solid #e3e8ec; border-radius: 12px; overflow: hidden; }
/* the agreed list: navy header, white titles, no capitals, zebra rows, amber hover */
.fs-table th { text-align: start; font-size: 13px; font-weight: 500; letter-spacing: 0; text-transform: none; color: #fff; background: #2b4c7e; padding: 10px; white-space: nowrap; }
.fs-table tbody tr:nth-child(even) td { background: #f7f9fb; }
.fs-table tbody tr:hover td { background: #fff7ec; }
.fs-table td { padding: 8px 10px; border-bottom: 1px solid #eef1f3; font-size: 13.5px; white-space: nowrap; }
.fs-table .fx-r { text-align: end; }
.fs-table tfoot td { color: #2b3d4f; border-bottom: 0; }
.fs-e { color: #2b4c7e; font-weight: 600; }
.fs-l { color: #b42318; font-weight: 600; }
.fs-st { border-radius: 6px; padding: 2px 8px; font-size: 12px; font-weight: 600; white-space: nowrap; background: #eef1f3; color: #34495a; }
.fs-st.s-paid_early, .fs-st.s-paid_on_time { background: #e8eef6; color: #2b4c7e; }
.fs-st.s-paid_late, .fs-st.s-part_paid { background: #fff1e6; color: #9a4a08; }
.fs-st.s-overdue { background: #fdeceb; color: #b42318; }
</style>
