<template>
  <!-- Finance summary page (14 Dec 2026: a page, not a popup; Back returns to the calling page). Agreed with Ahmed, 13 Dec 2026, fs-preview2): everything about a finance as of the business date, read only.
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
        <small v-if="s" class="fs-sub">{{ s.clientName }}<template v-if="s.goods"> · {{ s.goods }}</template> · {{ tr('as of') }} {{ formatDate(s.asOf) }}</small>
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
            <div class="fs-big">
              <div class="fs-k t"><small>{{ tr('Current balance (principal owed)') }}</small><b>{{ m(s.currentBalance) }}</b></div>
              <div class="fs-k"><small>{{ tr('Amortized balance (as of today)') }}</small><b>{{ m(s.amortizedBalance) }}</b></div>
              <div class="fs-k"><small>{{ tr('Payoff today') }}</small><b>{{ s.payoffToday == null ? '—' : m(s.payoffToday) }}</b></div>
              <div class="fs-k o"><small>{{ tr('Overdue now') }}</small><b>{{ m(s.overdueNow) }}</b></div>
            </div>
            <section class="fs-card"><h3>{{ tr('Interest') }}</h3>
              <div class="fs-row"><span>{{ tr('Yearly rate') }}</span><b>{{ s.annualRatePct.toFixed(2) }}%</b></div>
              <div class="fs-row"><span>{{ tr('Method · day basis') }}</span><b>{{ tr(METHOD[s.interestMethodCode] ?? s.interestMethodCode) }} · {{ BASIS[s.dayCountCode] ?? s.dayCountCode }}</b></div>
              <div class="fs-row"><span>{{ tr('Accrued to date') }}</span><b>{{ m(s.interestAccrued) }}</b></div>
              <div class="fs-row"><span>{{ tr('Accrued, not billed yet') }}</span><b>{{ m(s.interestAccruedNotBilled) }}</b></div>
              <div class="fs-row"><span>{{ tr('Interest paid') }}</span><b>{{ m(s.interestPaid) }}</b></div>
              <div class="fs-row"><span>{{ tr('In suspense') }}</span><b>{{ m(s.interestSuspense) }}</b></div>
              <div class="fs-row"><span>{{ tr('Last night batch') }}</span><b>{{ s.lastEodDate ? formatDate(s.lastEodDate) : '—' }}</b></div>
            </section>
            <section class="fs-card"><h3>{{ tr('Delinquency') }}</h3>
              <div class="fs-row"><span>{{ tr('Days late') }}</span><b>{{ s.daysLate }}</b></div>
              <div class="fs-row"><span>{{ tr('Bucket') }}</span><b>{{ tr(s.bucket) }}</b></div>
              <div class="fs-row"><span>{{ tr('Overdue instalments') }}</span><b>{{ s.overdueCount }} · {{ m(s.overdueAmount) }}</b></div>
              <div class="fs-row"><span>{{ tr('Late fees charged / paid') }}</span><b>{{ m(s.lateFeesCharged) }} / {{ m(s.lateFeesPaid) }}</b></div>
              <div class="fs-row"><span>{{ tr('Non-accrual') }}</span><b>{{ tr(s.isNonAccrual ? 'Yes' : 'No') }}</b></div>
              <div class="fs-row"><span>{{ tr('Proposed for write-off') }}</span><b>{{ tr(s.isWriteOffProposed ? 'Yes' : 'No') }}</b></div>
              <div class="fs-row"><span>{{ tr('Worst days late ever') }}</span><b>{{ s.worstDaysLate }}</b></div>
              <div class="fs-dpd">
                <div><small>1-29</small><b>{{ s.late1To29 }}</b></div><div><small>30+</small><b>{{ s.late30 }}</b></div><div><small>60+</small><b>{{ s.late60 }}</b></div>
                <div><small>90+</small><b>{{ s.late90 }}</b></div><div><small>120+</small><b>{{ s.late120 }}</b></div>
              </div>
              <div class="fs-note">{{ tr('times an instalment reached each delay') }}</div>
            </section>
            <section class="fs-card"><h3>{{ tr('Schedule') }}</h3>
              <div class="fs-bar"><i :style="{ width: (s.installmentCount ? 100 * s.installmentsPaid / s.installmentCount : 0) + '%' }"></i></div>
              <div class="fs-row"><span>{{ tr('Instalments paid / total') }}</span><b>{{ s.installmentsPaid }} / {{ s.installmentCount }}</b></div>
              <div class="fs-row"><span>{{ tr('Instalment') }}</span><b>{{ m(s.installmentAmount) }}</b></div>
              <div class="fs-row"><span>{{ tr('Next due') }}</span><b>{{ s.nextDueDate ? `${formatDate(s.nextDueDate)} · ${m(s.nextDueAmount ?? 0)}` : '—' }}</b></div>
              <div class="fs-row"><span>{{ tr('First due · maturity') }}</span><b>{{ formatDate(s.firstDueDate) }} · {{ formatDate(s.maturityDate) }}</b></div>
              <div class="fs-row"><span>{{ tr('Finance amount · term') }}</span><b>{{ m(s.financeAmount) }} · {{ s.termMonths }} {{ tr('months') }}</b></div>
              <div class="fs-row"><span>{{ tr('Total interest (schedule)') }}</span><b>{{ m(s.totalInterest) }}</b></div>
            </section>
            <section class="fs-card fs-wide"><h3>{{ tr('Payments') }}</h3>
              <div class="fs-row"><span>{{ tr('Payments · total paid') }}</span><b>{{ s.paymentsCount }} · {{ m(s.totalPaid) }}</b></div>
              <div class="fs-row"><span>{{ tr('Principal · interest · fees paid') }}</span><b>{{ m(s.principalPaid) }} · {{ m(s.interestPaidTotal) }} · {{ m(s.feesPaid) }}</b></div>
              <div class="fs-row"><span>{{ tr('Paid early · on time · late') }}</span><b>{{ s.paidEarly }} · {{ s.paidOnTime }} · {{ s.paidLate }}</b></div>
              <div class="fs-row"><span>{{ tr('Last payment') }}</span><b>{{ s.lastPaymentDate ? `${formatDate(s.lastPaymentDate)} · ${m(s.lastPaymentAmount ?? 0)}` : '—' }}<template v-if="s.lastPaymentRef"> · {{ tr('from') }} {{ s.lastPaymentRef }}</template></b></div>
            </section>
            <section class="fs-card"><h3>{{ tr('Booking') }}</h3>
              <div class="fs-row"><span>{{ tr('Delivered · booked') }}</span><b>{{ s.deliveryDate ? formatDate(s.deliveryDate) : '—' }}</b></div>
              <div class="fs-row"><span>{{ tr('Supplier paid') }}</span><b>{{ s.supplierPaid == null ? '—' : `${m(s.supplierPaid)} · ${tr(s.supplierPaidFrom ?? '')}` }}</b></div>
              <div class="fs-row"><span>{{ tr('Upfront claim') }}</span><b>{{ s.claimStatusCode ? `${tr(CLAIM_LABELS[s.claimStatusCode] ?? s.claimStatusCode)} · ${m(s.claimAmount ?? 0)}` : '—' }}</b></div>
              <div class="fs-row"><span>{{ tr('Holiday rule') }}</span><b>{{ tr(HOLIDAY[s.holidayRuleCode] ?? s.holidayRuleCode) }}</b></div>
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
import { useRouter } from 'vue-router'
import { showError } from '@/shared/feedback/feedback'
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

const METHOD: Record<string, string> = { DECLINING: 'Declining', FLAT: 'Flat' }
const BASIS: Record<string, string> = { ACT_365: 'Actual/365', ACT_360: 'Actual/360', ACT_ACT: 'Actual/Actual', '30_360': '30/360', '30_365': '30/365', '30_ACT': '30/Actual' }
const HOLIDAY: Record<string, string> = { MODIFIED_FORWARD: 'Next business day (same month)', FORWARD: 'Next business day', BACKWARD: 'Business day before', NONE: 'Keep the date' }
const ST: Record<FinanceSummaryInstallment['statusCode'], string> = {
  PAID_EARLY: 'Paid early', PAID_ON_TIME: 'Paid on time', PAID_LATE: 'Paid late', PART_PAID: 'Part paid', OVERDUE: 'Overdue', NOT_DUE: 'Not due',
}
const s = ref<FinanceSummary | null>(null)
const tab = ref<'o' | 's'>('o')
const m = (n: number) => formatAmount(Math.round(n * 100) / 100)
const days = (d: number | null) => (d == null ? '—' : d < 0 ? `${-d} ${tr('early')}` : d > 0 ? `${d} ${tr('late')}` : '0')
const sum = (k: 'principal' | 'interest' | 'lateFee' | 'paid') => (s.value?.installments ?? []).reduce((t, i) => t + i[k], 0)

onMounted(async () => {
  try {
    s.value = await loansApi.summary(props.loanId)
  } catch (e) {
    showError(e instanceof Error ? e.message : String(e))
  }
})
</script>

<style scoped>
.fs-dlg { background: #f6f8f9; border: 1px solid #e3e8ec; border-radius: 14px; color: #10223a; font-size: 14px; }
.fs-crumbs { display: flex; gap: 6px; align-items: center; font-size: 13px; color: #2b3d4f; }
.fs-crumbs a { color: #0f6e6e; text-decoration: none; }
.fs-sub { color: #2b3d4f; }
.fs h1 { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; }
.fs-chip { border-radius: 999px; padding: 3px 10px; font-size: 13px; font-weight: 700; background: #d9f2e6; color: #146b43; }
.fs-chip.st-delinquent { background: #fff1e6; color: #9a4a08; }
.fs-chip.st-non_accrual, .fs-chip.st-written_off { background: #fdeceb; color: #b42318; }
.fs-chip.st-closed { background: #eef1f3; color: #34495a; }
.fs-tabs { display: flex; gap: 6px; padding: 12px 20px 0; }
.fs-tab { padding: 8px 16px; border: 1px solid transparent; border-bottom: 0; border-radius: 8px 8px 0 0; background: #e9eef1; color: #2b3d4f; font: 700 14px inherit; cursor: pointer; }
.fs-tab.on { background: #fff; color: #0f6e6e; border-color: #e3e8ec; }
.fs-body { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 14px; padding: 16px 20px; }
@media (max-width: 900px) { .fs-body { grid-template-columns: 1fr; } .fs-big { grid-template-columns: 1fr 1fr !important; } .fs-wide { grid-column: auto !important; } }
.fs-big { grid-column: 1 / -1; display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px; }
.fs-k { background: #fff; border: 1px solid #e3e8ec; border-radius: 12px; padding: 12px 14px; }
.fs-k small { display: block; color: #2b3d4f; font-size: 12.5px; }
.fs-k b { font-size: 20px; }
.fs-k.t b { color: #0f6e6e; }
.fs-k.o b { color: #b4570e; }
.fs-card { background: #fff; border: 1px solid #e3e8ec; border-radius: 12px; padding: 12px 14px; }
.fs-card h3 { margin: 0 0 8px; font-size: 12.5px; letter-spacing: .06em; text-transform: uppercase; color: #0b5c5c; }
.fs-wide { grid-column: 1 / 3; }
.fs-row { display: flex; justify-content: space-between; gap: 10px; padding: 4px 0; border-bottom: 1px dashed #eef1f3; }
.fs-row:last-child { border: 0; }
.fs-row span { color: #2b3d4f; }
.fs-row b { text-align: end; }
.fs-dpd { display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 8px; margin-top: 6px; }
.fs-dpd div { border: 1px solid #e3e8ec; border-radius: 8px; padding: 6px; text-align: center; }
.fs-dpd small { display: block; font-size: 11.5px; color: #2b3d4f; }
.fs-dpd b { font-size: 16px; }
.fs-note { margin-top: 4px; font-size: 11.5px; color: #2b3d4f; }
.fs-bar { height: 8px; border-radius: 6px; background: #e9eef1; overflow: hidden; margin: 6px 0 8px; }
.fs-bar i { display: block; height: 100%; background: #0f6e6e; }
.fs-sched { padding: 0 20px 16px; overflow-x: auto; }
.fs-table { width: 100%; border-collapse: collapse; background: #fff; border: 1px solid #e3e8ec; border-radius: 12px; overflow: hidden; }
.fs-table th { text-align: start; font-size: 11.5px; letter-spacing: .04em; text-transform: uppercase; color: #2b3d4f; background: #fafbfc; padding: 8px 10px; border-bottom: 1px solid #e3e8ec; white-space: nowrap; }
.fs-table td { padding: 8px 10px; border-bottom: 1px solid #eef1f3; font-size: 13.5px; white-space: nowrap; }
.fs-table .fx-r { text-align: end; }
.fs-table tfoot td { color: #2b3d4f; border-bottom: 0; }
.fs-e { color: #146b43; font-weight: 700; }
.fs-l { color: #b42318; font-weight: 700; }
.fs-st { border-radius: 6px; padding: 2px 8px; font-size: 12px; font-weight: 700; white-space: nowrap; background: #eef1f3; color: #34495a; }
.fs-st.s-paid_early, .fs-st.s-paid_on_time { background: #e7f5ee; color: #146b43; }
.fs-st.s-paid_late, .fs-st.s-part_paid { background: #fff1e6; color: #9a4a08; }
.fs-st.s-overdue { background: #fdeceb; color: #b42318; }
</style>
