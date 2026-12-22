<template>
  <!-- A finance's customer documents (9 Dec 2026, APH Consumer Finance RFP 4.B.6, 4.F.1, 5.A.5, 5.C.5, 5.H.1): key facts, early settlement
       quote, statement and clearance letter. In the screen's language; printed or saved as PDF from the print dialog. -->
  <div class="fx fc ld-page">
    <div class="fx-head ld-no-print">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink :to="{ name: 'lnd-workspace' }">{{ tr('Consumer Finance Workspace') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink v-if="loan" :to="{ name: 'lnd-loan', params: { loanId: loan.loanId } }">{{ loan.loanNumber }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr(TITLES[kind] ?? kind) }}</b>
        </nav>
      </div>
      <div class="fx-actions">
        <RouterLink v-for="(t, k) in TITLES" :key="k" :to="{ name: 'lnd-document', params: { loanId, kind: k } }" class="fx-btn fx-btn--sm" :class="{ 'fx-btn--teal': k === kind }">{{ tr(t) }}</RouterLink>
        <button type="button" class="fx-btn fx-btn--primary" @click="print"><span class="fa fa-print" aria-hidden="true"></span>{{ tr('Print / PDF') }}</button>
      </div>
    </div>

    <p v-if="problem" class="ld-problem ld-no-print"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr(problem) }}</p>

    <article v-if="loan && !problem" class="fx-card ld-doc">
      <header class="ld-head">
        <div><div class="ld-brand">CAPITRA</div><small>{{ tr('Consumer Finance') }}</small></div>
        <div class="ld-title"><h1>{{ tr(TITLES[kind] ?? kind) }}</h1><b dir="ltr">{{ loan.loanNumber }}</b><small>{{ tr('Issued') }} {{ today }}</small></div>
      </header>
      <section class="ld-meta">
        <div><span>{{ tr('Customer') }}</span><b>{{ loan.clientName }}</b></div>
        <div v-if="loan.goods"><span>{{ tr('Item') }}</span><b>{{ loan.goods.description }}</b><small v-if="loan.goods.merchantName">{{ loan.goods.merchantName }}</small></div>
        <div><span>{{ tr('Finance amount') }}</span><b dir="ltr">{{ money(loan.principalAmount) }} {{ loan.currencyCode }}</b></div>
        <div><span>{{ tr('Status') }}</span><b>{{ tr(STATUS[loan.statusCode] ?? loan.statusCode) }}</b></div>
      </section>

      <!-- Key facts: the cost of the finance before signature -->
      <template v-if="kind === 'key-facts' && facts">
        <p v-if="facts.isIndicative" class="ld-note">{{ tr('Indicative: the schedule is not built yet, so the dates run from today. The figures are confirmed when the schedule is built.') }}</p>
        <div class="ld-big">
          <div><span>{{ tr('Monthly instalment') }}</span><b>{{ money(facts.instalmentAmount) }}</b><small>{{ facts.instalmentCount }} {{ tr('instalments') }}</small></div>
          <div><span>{{ tr('Total you pay') }}</span><b>{{ money(facts.totalPayableAmount) }}</b><small>{{ tr('instalments, upfront fees and insurance') }}</small></div>
          <div><span>{{ tr('Cost of the finance') }}</span><b>{{ money(facts.costOfCreditAmount) }}</b><small>{{ tr('interest and fees') }}</small></div>
          <div class="hl"><span>{{ tr('Effective annual rate') }}</span><b>{{ facts.effectiveAnnualRatePct }}%</b><small>{{ tr('Flat rate') }} {{ facts.flatRatePct }}% {{ tr('a year') }}</small></div>
        </div>
        <table class="ld-rows"><tbody>
          <tr><td>{{ tr('Price') }}</td><td>{{ money(facts.priceAmount) }}</td></tr>
          <tr><td>{{ tr('Down payment') }}</td><td>{{ money(facts.downPaymentAmount) }}</td></tr>
          <tr><td>{{ tr('Financed') }}</td><td>{{ money(facts.financedAmount) }}</td></tr>
          <tr><td>{{ tr('Fees paid upfront') }}</td><td>{{ money(facts.upfrontFeesAmount) }}</td></tr>
          <tr><td>{{ tr('Fees added to the finance') }}</td><td>{{ money(facts.addedFeesAmount) }}</td></tr>
          <tr><td>{{ tr('Total interest') }}</td><td>{{ money(facts.totalInterestAmount) }}</td></tr>
          <tr><td>{{ tr('Term') }}</td><td>{{ facts.termMonths }} {{ tr('months') }}, {{ facts.firstDueDate }} → {{ facts.lastDueDate }}</td></tr>
          <tr><td>{{ tr('Rate') }}</td><td>{{ facts.annualRatePct }}% {{ tr('a year') }} · {{ tr('Fixed for the whole term') }} · {{ tr(SCHEDULE_TYPES[facts.interestMethodCode] ?? facts.interestMethodCode) }}</td></tr>
          <tr><td>{{ tr('Late payment') }}</td><td>{{ tr(facts.lateFeeText) }}</td></tr>
          <tr><td>{{ tr('Early settlement') }}</td><td>{{ facts.isPrepaymentAllowed ? `${tr('Allowed')}: ${tr('fee')} ${facts.earlySettlementFeePct}% · ${tr('part prepayment fee')} ${facts.prepaymentFeePct}%` : tr('Not allowed') }}</td></tr>
        </tbody></table>
        <h2>{{ tr('Schedule') }}</h2>
        <div class="fx-table-wrap"><table class="fx-table ld-sched">
          <thead><tr><th>#</th><th>{{ tr('Due date') }}</th><th>{{ tr('Principal') }}</th><th>{{ tr('Interest') }}</th><th>{{ tr('Instalment') }}</th><th>{{ tr('Balance') }}</th></tr></thead>
          <tbody><tr v-for="l in facts.schedule" :key="l.no"><td>{{ l.no }}</td><td>{{ l.dueDate }}</td><td>{{ money(l.principal) }}</td><td>{{ money(l.interest) }}</td><td>{{ money(l.total) }}</td><td>{{ money(l.balance) }}</td></tr></tbody>
        </table></div>
        <p class="ld-sign">{{ tr('I have read the key facts of this finance before signing.') }}<span>{{ tr('Customer signature') }}: ____________________</span></p>
      </template>

      <!-- Early settlement quote -->
      <template v-if="kind === 'payoff' && quote">
        <p class="ld-lead">{{ tr('To settle this finance in full on') }} <b>{{ quote.date }}</b>, {{ tr('the amount due is') }}:</p>
        <table class="ld-rows"><tbody>
          <tr><td>{{ tr('Instalments due and unpaid') }}</td><td>{{ money(quote.duesAmount) }}</td></tr>
          <tr><td>{{ tr('Remaining principal') }}</td><td>{{ money(quote.principalAmount) }}</td></tr>
          <tr><td>{{ tr('Interest to date') }}</td><td>{{ money(quote.interestToDate) }}</td></tr>
          <tr><td>{{ tr('Early settlement fee') }} ({{ quote.feePct }}%)</td><td>{{ money(quote.feeAmount) }}</td></tr>
          <tr class="tot"><td>{{ tr('Total to settle') }}</td><td>{{ money(quote.totalAmount) }} {{ loan.currencyCode }}</td></tr>
        </tbody></table>
        <p class="ld-note">{{ tr('Valid for payment on the date above. Interest runs daily, so a later payment needs a new quote.') }}</p>
      </template>

      <!-- Statement: every instalment, what was due and what was paid -->
      <template v-if="kind === 'statement'">
        <div class="ld-big">
          <div><span>{{ tr('Total due') }}</span><b>{{ money(sum('totalDue')) }}</b></div>
          <div><span>{{ tr('Paid') }}</span><b>{{ money(sum('totalPaid')) }}</b></div>
          <div class="hl"><span>{{ tr('Remaining') }}</span><b>{{ money(sum('totalDue') - sum('totalPaid')) }}</b><small>{{ paidCount }} / {{ loan.installments.length }} {{ tr('instalments paid') }}</small></div>
          <div><span>{{ tr('Days late') }}</span><b>{{ loan.daysLate }}</b></div>
        </div>
        <div class="fx-table-wrap"><table class="fx-table ld-sched">
          <thead><tr><th>#</th><th>{{ tr('Due date') }}</th><th>{{ tr('Principal') }}</th><th>{{ tr('Interest') }}</th><th>{{ tr('Late fee') }}</th><th>{{ tr('Due') }}</th><th>{{ tr('Paid') }}</th><th>{{ tr('Status') }}</th></tr></thead>
          <tbody><tr v-for="i in loan.installments" :key="i.installmentNo"><td>{{ i.installmentNo }}</td><td>{{ i.dueDate }}</td><td>{{ money(i.principalDue) }}</td><td>{{ money(i.interestDue) }}</td>
            <td>{{ money(i.lateFeeDue) }}</td><td>{{ money(i.totalDue) }}</td><td>{{ money(i.totalPaid) }}</td><td>{{ tr(STATUS[i.statusCode] ?? i.statusCode) }}</td></tr></tbody>
        </table></div>
      </template>

      <!-- New schedule after a Pay & reschedule (15 Dec 2026): printed for the customer to sign; the signed copy is added to the documents -->
      <template v-if="kind === 'schedule'">
        <div class="fx-table-wrap"><table class="fx-table ld-sched">
          <thead><tr><th>#</th><th>{{ tr('Due date') }}</th><th>{{ tr('Principal') }}</th><th>{{ tr('Interest') }}</th><th>{{ tr('Instalment') }}</th><th>{{ tr('Balance') }}</th></tr></thead>
          <tbody><tr v-for="(i, k) in newSchedule" :key="i.installmentNo"><td>{{ k + 1 }}</td><td>{{ i.dueDate }}</td><td>{{ money(i.principalDue) }}</td><td>{{ money(i.interestDue) }}</td>
            <td>{{ money(i.principalDue + i.interestDue) }}</td><td>{{ money(i.closingPrincipal) }}</td></tr></tbody>
        </table></div>
        <p class="ld-sign">{{ tr('I agree to the new schedule of this finance.') }}<span>{{ tr('Customer signature') }}: ____________________</span></p>
      </template>

      <!-- Clearance letter: only once cleared by a second user (22 Dec 2026); its number; prints after the first say Copy -->
      <template v-if="kind === 'clearance'">
        <p v-if="clr?.clearanceNo" class="ld-clr-no"><span>{{ tr('Clearance No.') }} <b dir="ltr">{{ clr.clearanceNo }}</b></span>
          <span v-if="clr.clearedAt">{{ tr('Date') }}: <b>{{ clr.clearedAt.slice(0, 10) }}</b></span><span v-if="copy" class="ld-copy">{{ tr('Copy') }}</span></p>
        <p class="ld-lead">{{ tr('To whom it may concern,') }}</p>
        <p class="ld-lead">{{ tr('We confirm that') }} <b>{{ loan.clientName }}</b> {{ tr('has paid finance') }} <b dir="ltr">{{ loan.loanNumber }}</b>
          {{ tr('in full, and that nothing is due to us on it.') }}<template v-if="closedOn"> {{ tr('The finance was closed on') }} <b>{{ closedOn }}</b>.</template></p>
        <p v-if="loan.goods" class="ld-lead">{{ tr('Financed item') }}: {{ loan.goods.description }}<template v-if="loan.delivery?.serialNo"> · {{ loan.delivery.serialNo }}</template>.
          {{ tr('Any security held for it is released, and its cheques are returned to the customer.') }}</p>
        <p class="ld-sign">{{ tr('Consumer Finance Operations') }}<span>{{ tr('Signature and stamp') }}: ____________________</span></p>
      </template>
    </article>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { computed, nextTick, ref, watch } from 'vue'
import { SCHEDULE_TYPES } from '../frequency'
import { showError } from '@/shared/feedback/feedback'
import { tr } from '@/shared/layout/language'
import { todayIso } from '@/shared/format/datetime'
import { loansApi, type Clearance, type Disclosure, type Installment, type Loan, type PrepaymentQuote } from '../api/loans.api'

const props = defineProps<{ loanId: number; kind: string }>()
const TITLES: Record<string, string> = { 'key-facts': 'Key facts', payoff: 'Early settlement quote', statement: 'Statement', clearance: 'Clearance letter', schedule: 'New schedule' }
const STATUS: Record<string, string> = {
  ACTIVE: 'Active', CLOSED: 'Closed', APPROVED: 'Approved', IN_APPROVAL: 'In approval', WRITTEN_OFF: 'Written off', PAID: 'Paid', PARTIALLY_PAID: 'Partly paid', PARTIAL: 'Partly paid',
  DUE: 'Due', RESCHEDULED: 'Rescheduled', OVERDUE: 'Overdue', PENDING: 'Not due yet', REJECTED: 'Rejected', CANCELLED: 'Cancelled'
}
const loan = ref<Loan | null>(null)
const facts = ref<Disclosure | null>(null)
const quote = ref<PrepaymentQuote | null>(null)
const today = todayIso()
const money = (n: number) => new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(n)
const sum = (k: keyof Pick<Installment, 'totalDue' | 'totalPaid'>) => (loan.value?.installments ?? []).reduce((s, i) => s + i[k], 0)
/** The schedule in force: the instalments after the last Pay & reschedule. */
const newSchedule = computed(() => {
  const all = loan.value?.installments ?? []
  const last = all.reduce((m, i, k) => (i.statusCode === 'RESCHEDULED' ? k : m), -1)
  return all.slice(last + 1)
})
const paidCount = computed(() => (loan.value?.installments ?? []).filter((i) => i.statusCode === 'PAID').length)
const closedOn = computed(() => {
  const closed = (loan.value?.history ?? []).filter((h) => h.toStatusCode === 'CLOSED')
  return closed.length ? closed[closed.length - 1]!.at.slice(0, 10) : null
})
/** Why this document cannot be issued for this finance now. */
const problem = computed(() => {
  const l = loan.value
  if (!l) return null
  if (props.kind === 'clearance' && (l.statusCode !== 'CLOSED' || l.installments.some((i) => i.statusCode !== 'PAID' && i.statusCode !== 'RESCHEDULED')))
    return 'A clearance letter is issued only once the finance is fully paid and closed.'
  if (props.kind === 'clearance' && clr.value?.statusCode !== 'CLEARED') return 'The clearance letter prints once the finance is cleared: Ask for clearance on the finance.'
  if (props.kind === 'payoff' && l.statusCode !== 'ACTIVE') return 'An early settlement quote is for an active finance.'
  if (props.kind === 'payoff' && quote.value?.problem) return quote.value.problem
  if (props.kind === 'statement' && !l.installments.length) return 'The finance has no schedule yet.'
  return null
})

// the clearance letter: the first print is the original, later ones say Copy (22 Dec 2026)
const clr = ref<Clearance | null>(null)
const copy = ref(false)
async function print() {
  if (props.kind === 'clearance') {
    try {
      copy.value = (await loansApi.printClearance(props.loanId)).isCopy
    } catch (err) {
      showError(err instanceof Error ? err.message : String(err))
      return
    }
    await nextTick()
  }
  window.print()
}

async function load() {
  facts.value = null
  quote.value = null
  try {
    loan.value = await loansApi.get(props.loanId)
    if (props.kind === 'key-facts') facts.value = await loansApi.disclosure(props.loanId)
    if (props.kind === 'clearance') clr.value = loan.value.statusCode === 'CLOSED' ? await loansApi.clearance(props.loanId) : null
    if (props.kind === 'payoff' && loan.value.statusCode === 'ACTIVE') quote.value = await loansApi.prepaymentQuote(props.loanId, 'SETTLE', null)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}

watch(() => [props.loanId, props.kind], load, { immediate: true })
</script>

<style scoped>
.ld-doc { max-width: 900px; margin: 16px auto; padding: 28px 34px; color: #1f2d3a; }
.ld-head { display: flex; justify-content: space-between; gap: 16px; padding-bottom: 14px; border-bottom: 2px solid var(--fin-teal-700, #0f6e6e); }
.ld-brand { font-size: 22px; font-weight: 800; letter-spacing: .5px; color: var(--fin-teal-700, #0f6e6e); }
.ld-title { text-align: end; }
.ld-title h1 { margin: 0 0 4px; font-size: 22px; }
.ld-title small, .ld-head small { display: block; color: #34495a; font-size: 13px; }
.ld-meta { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px; margin: 18px 0; }
.ld-meta div, .ld-big div { display: flex; flex-direction: column; gap: 2px; padding: 10px 12px; border-radius: 8px; background: #f2f5f7; }
.ld-meta span, .ld-big span { font-size: 12.5px; color: #34495a; }
.ld-meta b { font-size: 15px; }
.ld-meta small, .ld-big small { font-size: 12.5px; color: #34495a; }
.ld-big { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px; margin: 14px 0; }
.ld-big b { font-size: 20px; }
.ld-big .hl { background: #e3f4f1; }
.ld-rows { width: 100%; border-collapse: collapse; margin: 8px 0 16px; font-size: 14.5px; }
.ld-rows td { padding: 8px 4px; border-bottom: 1px solid #e3e8ec; }
.ld-rows td:last-child { text-align: end; font-weight: 600; }
.ld-rows tr.tot td { font-size: 16px; font-weight: 800; border-top: 2px solid #1f2d3a; }
.ld-sched td, .ld-sched th { font-size: 13.5px; white-space: nowrap; }
.ld-doc h2 { margin: 18px 0 8px; font-size: 16px; }
.ld-lead { font-size: 15px; line-height: 1.8; }
.ld-note { padding: 8px 12px; border-radius: 8px; background: #fff7e6; color: #5a4300; font-size: 13.5px; }
.ld-problem { max-width: 900px; margin: 16px auto; padding: 12px 16px; border-radius: 8px; background: #fff7e6; color: #5a4300; display: flex; gap: 8px; }
.ld-sign { display: flex; justify-content: space-between; flex-wrap: wrap; gap: 12px; margin-top: 36px; font-size: 14px; }
@media (max-width: 800px) { .ld-meta, .ld-big { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
@media print {
  .t-Header, .ld-no-print, .fx-devtools { display: none !important; }
  .ld-page { padding: 0 !important; background: #fff; }
  .ld-doc { box-shadow: none; border: 0; max-width: none; margin: 0; padding: 0; }
  .ld-meta div, .ld-big div { -webkit-print-color-adjust: exact; print-color-adjust: exact; }
}
.ld-clr-no { display: flex; gap: 18px; align-items: center; font-size: 13px; color: #5b6b7b; }
.ld-copy { margin-inline-start: auto; padding: 2px 10px; border: 1px solid #8ea4c2; border-radius: 6px; color: #2b4c7e; letter-spacing: 1px; }
</style>
