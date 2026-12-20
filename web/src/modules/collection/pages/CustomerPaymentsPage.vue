<template>
  <!-- Customer Payments (agreed with Ahmed, 13 Dec 2026, alloc-preview): the customer's open dues, oldest first, and the customer's payment
       sources (money already received). One due at a time is paid from one or more sources, an amount from each: at most what is left on
       the source, together at most the due's outstanding; part payment allowed. Allocate full amount fills the boxes, oldest source first.
       One GL entry per payment. Pay on the Factoring Workspace's Claims tab or on a consumer finance claim opens it with that due chosen. -->
  <div class="fx fc std">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-money"></span></span>
        <div><h1>{{ tr('Pay Customer Dues') }}</h1></div>
      </div>
      <div class="col-actions">
        <RouterLink v-if="fromLending" class="fx-btn" :to="{ name: 'lnd-loan', params: { loanId: Number(route.query.cfLoanId ?? route.query.finLoanId) } }">
          <span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to the finance') }}</RouterLink>
        <RouterLink v-else-if="fromWorkspace" class="fx-btn" :to="{ name: 'FactoringCustomerWorkspace', params: { clientId: clientId }, query: { tab: 'claims', from: 'customer' } }">
          <span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back to Claims') }}</RouterLink>
        <RouterLink v-else class="fx-btn" to="/collection-repayments"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Collection and Repayments') }}</RouterLink>
      </div>
    </div>

    <section class="fx-card cp-top">
      <label class="cp-f">
        <small>{{ tr('Customer') }} <b>*</b></small>
        <select v-model="clientId" class="fx-select" :disabled="busy" @change="load">
          <option :value="null">{{ tr('- Select -') }}</option>
          <option v-for="c in customers" :key="c.value" :value="Number(c.value)">{{ c.label }}</option>
        </select>
      </label>
      <label class="cp-f cp-d"><small>{{ tr('Due from') }}</small><input v-model="from" class="fx-search" type="date" :disabled="busy" @change="load"></label>
      <label class="cp-f cp-d"><small>{{ tr('Due to') }}</small><input v-model="to" class="fx-search" type="date" :disabled="busy" @change="load"></label>
      <div v-if="data" class="cp-kp">
        <div><small>{{ tr('Overdue') }}</small><b class="cp-od">{{ formatAmount(overdueTotal) }}</b></div>
        <div><small>{{ tr('Due in the period') }}</small><b class="cp-due">{{ formatAmount(totalDue - overdueTotal) }}</b></div>
        <div><small>{{ tr('Payment sources available') }}</small><b class="cp-acc">{{ formatAmount(totalAvailable) }}</b></div>
      </div>
    </section>

    <div v-if="data" class="cp-grid">
      <section class="fx-card cp-dues">
        <div class="cp-h"><h2>{{ tr('Dues') }}</h2><span class="cp-sub">{{ tr('choose one · instalments are paid in order') }}</span></div>
        <div v-if="dueTabs.length > 1" class="cp-tabs" role="tablist">
          <button v-for="t in dueTabs" :key="t.key" type="button" role="tab" :class="{ on: dtabNow === t.key }" :aria-selected="dtabNow === t.key" @click="dtab = t.key">
            <span class="fa" :class="t.icon" aria-hidden="true"></span>{{ tr(t.label) }} · {{ t.count }}</button>
        </div>
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead>
              <tr>
                <th class="cp-tick"><span class="fx-sr">{{ tr('Pay') }}</span></th><th>{{ tr('Type') }}</th><th>{{ tr('Reference') }}</th><th>{{ tr('Due date') }}</th>
                <th class="fx-r">{{ tr(dtabNow === 'FIN' ? 'Payoff today' : 'Outstanding') }}</th>
              </tr>
            </thead>
            <tbody>
              <template v-for="r in tabRows" :key="r.key">
                <!-- a claim: chosen on its own -->
                <tr v-if="r.claim" :class="{ 'is-on': dueKey === r.key }" @click="choose(r.claim)">
                  <td class="cp-tick"><input type="radio" name="due" :checked="dueKey === r.key" :disabled="!canEdit || busy" :aria-label="tr('Pay') + ' ' + r.claim.reference" @click.stop="choose(r.claim)"></td>
                  <td><span class="cp-type" :class="'t-' + r.claim.kind.toLowerCase()">{{ tr(TYPES[r.claim.kind]) }}</span></td>
                  <td><b>{{ r.claim.reference }}</b><div v-if="r.claim.detail" class="cp-sub">{{ r.claim.detail }}</div></td>
                  <td>{{ formatDate(r.claim.dueDate) }}<div v-if="late(r.claim.dueDate) > 0" class="cp-late">{{ late(r.claim.dueDate) }} {{ tr(late(r.claim.dueDate) === 1 ? 'day overdue' : 'days overdue') }}</div>
                    <div v-else-if="late(r.claim.dueDate) === 0" class="cp-sub">{{ tr('due today') }}</div></td>
                  <td class="fx-r"><b>{{ formatAmount(r.claim.outstandingAmount) }}</b></td>
                </tr>
                <!-- a finance: chosen as a whole; its instalments are paid in order -->
                <template v-else>
                  <tr class="cp-fin" :class="{ 'is-on': dueKey === r.key }" @click="choose(r.first)">
                    <td class="cp-tick"><input type="radio" name="due" :checked="dueKey === r.key" :disabled="!canEdit || busy" :aria-label="tr('Pay') + ' ' + r.loanNo" @click.stop="choose(r.first)"></td>
                    <td><span class="cp-type t-inst">{{ tr('Finance') }}</span></td>
                    <td><b>{{ r.loanNo }}</b>
                      <button type="button" class="cp-drill" :title="tr('Details')" :aria-label="tr('Details') + ' ' + r.loanNo" @click.stop="detail = r">
                        <span class="fa fa-search-plus" aria-hidden="true"></span></button>
                      <span class="cp-sub">· {{ r.items.length }} {{ tr(r.items.length === 1 ? 'bill' : 'bills') }}</span>
                      <!-- Preview 13: an approved settlement (orange) or one waiting for approval (navy) -->
                      <div v-if="settlementOf(r.first)" class="cp-stl" :class="{ 'is-wait': settlementOf(r.first)?.statusCode !== 'APPROVED' }">
                        <span class="fa fa-balance-scale" aria-hidden="true"></span>
                        <template v-if="settlementOf(r.first)?.statusCode === 'APPROVED'">
                          <b>{{ tr('Settlement approved') }}</b> · {{ tr('pay off') }} <b>{{ formatAmount(settlementOf(r.first)?.settlementAmount ?? 0) }}</b>
                          {{ tr('by') }} {{ formatDate(settlementOf(r.first)?.payByDate ?? '') }} · <b>{{ formatAmount(settlementOf(r.first)?.waiveAmount ?? 0) }}</b> {{ tr('waived') }}
                        </template>
                        <template v-else><b>{{ tr('Settlement waiting for approval') }}</b></template>
                      </div>
                    </td>
                    <td>{{ tr('from') }} {{ formatDate(r.first.dueDate) }}</td>
                    <td class="fx-r"><b>{{ formatAmount(payoffOf(r.first) ?? r.total) }}</b></td>
                  </tr>
                </template>
              </template>
              <tr v-if="!data.dues.length"><td colspan="5" class="fx-empty">{{ tr('This customer has nothing due.') }}</td></tr>
            </tbody>
          </table>
        </div>
      </section>

      <section class="fx-card">
        <div v-if="isFinance" class="cp-h"><h2>{{ tr('Pay finance') }} {{ financeNo }}</h2></div>
        <div v-if="isFinance" class="cp-modes" role="radiogroup" :aria-label="tr('How the finance is paid')">
          <button v-for="m in MODES" :key="m.key" type="button" role="radio" class="cp-mode" :class="{ on: mode === m.key }" :aria-checked="mode === m.key"
                  :disabled="busy" @click="mode = m.key">
            <span class="cp-rad" aria-hidden="true"></span><span><b>{{ tr(m.label) }}</b><small>{{ tr(m.hint) }}</small></span></button>
        </div>
        <div v-else class="cp-h"><h2>{{ tr('Payment sources') }}</h2>
          <button v-if="canEdit" type="button" class="fx-btn cp-auto" :disabled="busy || !due || !data.sources.length" @click="allocateFull">
            <span class="fa fa-bolt" aria-hidden="true"></span>{{ tr('Allocate full amount') }}</button>
        </div>
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead><tr><th>{{ tr('Source') }}</th><th class="fx-r">{{ tr('Available') }}</th><th class="fx-r">{{ tr('Use') }}</th></tr></thead>
            <tbody>
              <tr v-for="s in data.sources" :key="s.repaymentSourceId" class="cp-nohand">
                <td><b>{{ s.repaymentNumber }}</b>
                  <div class="cp-sub">{{ tr(SOURCES[s.sourceType] ?? s.sourceType) }} · {{ formatDate(s.valueDate) }}</div></td>
                <td class="fx-r">{{ formatAmount(s.availableAmount) }}</td>
                <td class="fx-r"><input v-model.number="use[s.repaymentSourceId]" class="fx-search cp-amt" :class="{ 'is-bad': over(s) }" type="number" min="0" step="0.01"
                  inputmode="decimal" :max="s.availableAmount" :disabled="!canEdit || !due || busy" :aria-label="tr('Use') + ' ' + s.repaymentNumber"></td>
              </tr>
              <tr v-if="!data.sources.length"><td colspan="3" class="fx-empty">{{ tr('This customer has no payment source with balance.') }}</td></tr>
            </tbody>
          </table>
        </div>
        <!-- a finance: the plan worked out by the server for the amounts entered (15 Dec 2026, Preview 3) -->
        <div v-if="canEdit && due && isFinance" class="cp-pay">
          <div v-if="planBusy" class="cp-sub"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span> {{ tr('Working out...') }}</div>
          <template v-else-if="plan">
            <p v-if="plan.problem" class="cp-late">{{ tr(plan.problem) }}</p>
            <template v-if="plan.mode === 'BILLS' && !plan.problem">
              <div class="cp-bills"><FinanceBillsTable v-if="due?.loanId != null && billsOf[due.loanId]" :bills="billsOf[due.loanId]!" :pay="plan.bills" /></div>
              <div class="cp-row"><span>{{ tr('Schedule') }}</span><b>{{ tr('unchanged · accrual follows the schedule') }}</b></div>
            </template>
            <template v-else-if="plan.mode === 'RESCHEDULE' && !plan.problem">
              <h3 class="cp-does">{{ tr('What the payment does') }}</h3>
              <div class="cp-line"><span>{{ tr('Dues to today') }}</span><b>{{ formatAmount(plan.duesAmount) }}</b></div>
              <div class="cp-line"><span>{{ tr('Interest to date') }}<template v-if="plan.interestToDate < 0"> ({{ tr('paid in advance') }})</template></span>
                <b :class="{ 'cp-neg': plan.interestToDate < 0 }">{{ formatAmount(plan.interestToDate) }}</b></div>
              <div class="cp-line"><span>{{ tr('Pay & reschedule fee') }} ({{ plan.feePct }}%)</span><b>{{ formatAmount(plan.feeAmount) }}</b></div>
              <div class="cp-line"><span>{{ tr('Principal reduction') }}<template v-if="plan.interestCredit > 0"> ({{ formatAmount(round(plan.principalReduced - plan.interestCredit)) }} + {{ formatAmount(plan.interestCredit) }} {{ tr('credit') }})</template></span>
                <b>{{ formatAmount(plan.principalReduced) }}</b></div>
              <div class="cp-line cp-tot"><span>{{ tr('Principal for the new schedule') }}</span><b>{{ formatAmount(plan.principalAfter) }}</b></div>
            </template>
            <!-- an approved Collections settlement: what is still to pay on it, the rest is waived -->
            <template v-if="plan.mode === 'PAYOFF' && plan.settlementId">
              <div class="cp-line"><span>{{ tr('Settlement') }} ({{ tr('pay by') }} {{ formatDate(plan.settlementPayBy ?? '') }})</span><b>{{ formatAmount(plan.settlementAmount ?? 0) }}</b></div>
              <div class="cp-line"><span>{{ tr('Paid since it was proposed') }}</span><b>{{ formatAmount(plan.settlementPaid ?? 0) }}</b></div>
              <div class="cp-line"><span>{{ tr('Waived') }}</span><b>{{ formatAmount(plan.settlementWaived ?? 0) }}</b></div>
              <div class="cp-line cp-tot"><span>{{ tr('Pay now') }}</span><b>{{ formatAmount(plan.payoffTotal) }}</b></div>
            </template>
            <template v-else-if="plan.mode === 'PAYOFF'">
              <div class="cp-line"><span>{{ tr('Dues to today') }}</span><b>{{ formatAmount(plan.duesAmount) }}</b></div>
              <div class="cp-line"><span>{{ tr('Principal') }}</span><b>{{ formatAmount(plan.payoffPrincipal) }}</b></div>
              <div class="cp-line"><span>{{ tr('Interest to date') }}</span><b :class="{ 'cp-neg': plan.interestToDate < 0 }">{{ formatAmount(plan.interestToDate) }}</b></div>
              <div class="cp-line"><span>{{ tr('Early settlement fee') }} ({{ tr(plan.inWindow ? 'inside the window' : 'outside the window') }}, {{ plan.feePct }}%)</span><b>{{ formatAmount(plan.feeAmount) }}</b></div>
              <div v-if="(plan.payoffInsurance ?? 0) > 0" class="cp-line"><span>{{ tr('Insurance not yet due') }}</span><b>{{ formatAmount(plan.payoffInsurance ?? 0) }}</b></div>
              <div class="cp-line cp-tot"><span>{{ tr('Pay off') }}</span><b>{{ formatAmount(plan.payoffTotal) }}</b></div>
            </template>
          </template>
          <template v-if="mode !== 'RESCHEDULE'">
            <div v-if="mode === 'BILLS'" class="cp-row cp-sub"><span>{{ tr('GL') }}</span><span>{{ tr("one entry · Dr 230104 Customer receipts / Cr the finance's receivables") }}</span></div>
            <ApproverPick v-model="approver" type-code="COL_PAY_DUE" />
            <button type="button" class="fx-btn fx-btn--teal cp-go" :disabled="!canPayFinance" @click="payFinance">
              <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Pay') }} {{ formatAmount(allocated) }}{{ mode === 'PAYOFF' ? ' ' + tr('and close the finance') : '' }}</button>
          </template>
        </div>
        <div v-else-if="canEdit && due" class="cp-pay">
          <div class="cp-row"><span>{{ tr('Due') }} {{ due.reference }} {{ tr('outstanding') }}</span><b>{{ formatAmount(due.outstandingAmount) }}</b></div>
          <div class="cp-row"><span>{{ tr('Allocated from') }} {{ parts.length }} {{ tr(parts.length === 1 ? 'source' : 'sources') }}</span><b :class="{ 'cp-late': tooMuch }">{{ formatAmount(allocated) }}</b></div>
          <div class="cp-row cp-sub"><span>{{ tr('Left on the due after') }}</span><b>{{ formatAmount(round(due.outstandingAmount - allocated)) }}</b></div>
          <div class="cp-row cp-sub"><span>{{ tr('GL') }}</span><span>{{ tr('one entry · Dr 230104 Customer receipts / Cr the claim') }}</span></div>
          <ApproverPick v-model="approver" type-code="COL_PAY_DUE" />
          <button type="button" class="fx-btn fx-btn--teal cp-go" :disabled="!canPay" @click="pay">
            <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Pay') }} {{ formatAmount(allocated) }}</button>
        </div>
      </section>

      <!-- Pay & reschedule: the new schedule, as if the finance started today on the principal left (15 Dec 2026, Preview 3) -->
      <section v-if="canEdit && due && isFinance && mode === 'RESCHEDULE'" class="fx-card cp-ns">
        <div class="cp-h"><h2><span class="fa fa-calendar" aria-hidden="true"></span> {{ tr('New schedule') }}</h2></div>
        <div class="cp-nsf">
          <label class="cp-f"><small>{{ tr('Number of instalments') }} <b>*</b></small>
            <input v-model.number="shape.newCount" class="fx-search" type="number" min="1" max="600" step="1" :disabled="busy"></label>
          <div class="cp-f"><small>{{ tr('Repay every') }} <b>*</b></small>
            <div class="cp-pair">
              <input v-model.number="every" class="fx-search" type="number" min="1" step="1" :disabled="busy" :aria-label="tr('Repay every')">
              <select v-model="unit" class="fx-select" :disabled="busy" :aria-label="tr('Unit')">
                <option v-for="u in UNITS" :key="u[0]" :value="u[0]">{{ tr(u[1]) }}</option>
              </select>
            </div></div>
          <label class="cp-f"><small>{{ tr('Schedule type') }} <b>*</b></small>
            <select v-model="shape.newScheduleType" class="fx-select" :disabled="busy">
              <option v-for="(t, k) in SCHEDULE_TYPES" :key="k" :value="k">{{ tr(t) }}</option>
            </select></label>
          <label class="cp-f"><small>{{ tr('First due date') }} <b>*</b></small>
            <input v-model="shape.newFirstDue" class="fx-search" type="date" :disabled="busy"></label>
          <label class="cp-f"><small>{{ tr('Holiday rule') }} <b>*</b></small>
            <select v-model="shape.newHolidayRule" class="fx-select" :disabled="busy">
              <option v-for="h in HOLIDAY_RULES" :key="h[0]" :value="h[0]">{{ tr(h[1]) }}</option>
            </select></label>
          <div class="cp-f"><small>{{ tr('Yearly rate (contract)') }}</small>
            <div class="cp-lock"><b>{{ plan ? plan.ratePct.toFixed(2) : '—' }}%</b><span class="fa fa-lock" aria-hidden="true"></span></div></div>
        </div>
        <div v-if="plan && !plan.problem && plan.newSchedule.length" class="fx-table-wrap">
          <table class="fx-table">
            <thead><tr><th>#</th><th>{{ tr('Due date') }}</th><th class="fx-r">{{ tr('Principal') }}</th><th class="fx-r">{{ tr('Interest') }}</th><th class="fx-r">{{ tr('Instalment') }}</th></tr></thead>
            <tbody>
              <tr v-for="l in plan.newSchedule" :key="l.no" class="cp-nohand"><td>{{ l.no }}</td><td>{{ formatDate(l.dueDate) }}</td>
                <td class="fx-r">{{ formatAmount(l.principal) }}</td><td class="fx-r">{{ formatAmount(l.interest) }}</td><td class="fx-r">{{ formatAmount(l.total) }}</td></tr>
            </tbody>
          </table>
        </div>
        <div class="cp-pay">
          <p class="cp-note">{{ tr('The old unpaid instalments stay in history as') }} <b>{{ tr('Rescheduled') }}</b>. {{ tr('Age limit checked. Print the new schedule for the customer to sign.') }}</p>
          <p v-if="plan && !plan.problem" class="cp-note">{{ glText }}</p>
          <ApproverPick v-model="approver" type-code="COL_PAY_DUE" />
          <button type="button" class="fx-btn fx-btn--teal cp-go" :disabled="!canPayFinance" @click="payFinance">
            <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Pay') }} {{ formatAmount(allocated) }} {{ tr('and reschedule') }}</button>
        </div>
      </section>
    </div>
    <div v-else-if="loading" class="fx-card fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
    <!-- Preview 15 (17 Dec 2026): the finance's bills and its settlement -->
    <Teleport to="body">
      <div v-if="detail" class="cp-ov" @click.self="detail = null">
        <div class="cp-pop" role="dialog" :aria-label="tr('Finance') + ' ' + detail.loanNo">
          <div class="cp-pop-h">
            <div class="cp-pop-i"><span class="fa fa-file-text-o" aria-hidden="true"></span></div>
            <div><b>{{ tr('Finance') }} {{ detail.loanNo }}</b><div class="cp-sub">{{ customerName }}<template v-if="productOf(detail.first)"> · {{ productOf(detail.first) }}</template></div></div>
            <button type="button" class="cp-pop-x" :aria-label="tr('Close')" @click="detail = null"><span class="fa fa-times" aria-hidden="true"></span></button>
          </div>
          <div class="cp-pop-b">
            <div class="cp-pop-t"><span class="fa fa-list" aria-hidden="true"></span>{{ tr('Bills') }}</div>
            <div class="cp-bills"><FinanceBillsTable v-if="detail.first.loanId != null && billsOf[detail.first.loanId]" full :bills="billsOf[detail.first.loanId]!" />
              <div v-else class="cp-sub"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span> {{ tr('Loading...') }}</div></div>
            <div v-if="settlementOf(detail.first)" class="cp-ps" :class="{ 'is-wait': settlementOf(detail.first)?.statusCode !== 'APPROVED' }">
              <div class="cp-ps-h"><span class="fa fa-balance-scale" aria-hidden="true"></span>
                {{ tr(settlementOf(detail.first)?.statusCode === 'APPROVED' ? 'Settlement approved' : 'Settlement waiting for approval') }}
                <span class="cp-ps-by">{{ tr('pay by') }} {{ formatDate(settlementOf(detail.first)?.payByDate ?? '') }}</span></div>
              <div class="cp-ps-g">
                <div><span>{{ tr('Proposed') }}</span> · {{ formatDate(settlementOf(detail.first)?.proposedDate ?? '') }} · {{ settlementOf(detail.first)?.proposedByName }}</div>
                <div v-if="settlementOf(detail.first)?.decidedByName"><span>{{ tr('Approved') }}</span> · {{ formatDate((settlementOf(detail.first)?.decidedAt ?? '').slice(0, 10)) }} · {{ settlementOf(detail.first)?.decidedByName }}</div>
                <div><span>{{ tr('Paid in') }}</span> · {{ tr(settlementOf(detail.first)?.paidInCode === 'UP_TO_3' ? 'Up to 3 payments by the date' : 'One payment') }}</div>
                <div><span>{{ tr('Reason') }}</span> · {{ settlementOf(detail.first)?.reason }}</div>
              </div>
              <table class="cp-pt">
                <thead><tr><th>{{ tr('Part') }}</th><th class="fx-r">{{ tr('Due') }}</th><th class="fx-r">{{ tr('Waived') }}</th><th class="fx-r">{{ tr('To pay') }}</th></tr></thead>
                <tbody>
                  <tr v-for="p in stlParts(detail.first)" :key="p.name">
                    <td>{{ tr(p.name) }}</td><td class="fx-r">{{ formatAmount(p.due) }}</td>
                    <td class="fx-r" :class="{ 'cp-wv': p.waive > 0 }">{{ formatAmount(p.waive) }}</td><td class="fx-r">{{ formatAmount(round(p.due - p.waive)) }}</td>
                  </tr>
                  <tr class="cp-pt-tot"><td>{{ tr('Total') }}</td>
                    <td class="fx-r">{{ formatAmount(round(stlParts(detail.first).reduce((t, p) => t + p.due, 0))) }}</td>
                    <td class="fx-r cp-wv">{{ formatAmount(settlementOf(detail.first)?.waiveAmount ?? 0) }}</td>
                    <td class="fx-r">{{ formatAmount(settlementOf(detail.first)?.settlementAmount ?? 0) }}</td></tr>
                </tbody>
              </table>
            </div>
          </div>
        </div>
      </div>
    </Teleport>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/grid-style.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import './collection.css'
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { tr } from '@/shared/layout/language'
import { hasPermission } from '@/shared/auth/session'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { eodApi } from '@/modules/eod/api/eod.api'
import { SCHEDULE_TYPES, joinCode, splitCode } from '@/modules/lnd/frequency'
import { claimPaymentApi, type ClaimSource, type Due, type Dues, type FinanceBill, type FinancePlan, type NewShape, type Option } from '../api/collection.api'
import FinanceBillsTable from './FinanceBillsTable.vue'
import { messageOf } from './collection'
import ApproverPick from '@/modules/wfe/components/ApproverPick.vue'

// the approver, when paying dues needs approval and the maker picks (Collection Settings > Approvals, 20 Dec 2026)
const approver = ref<string | null>(null)

const route = useRoute()
const canEdit = hasPermission('COLLECTION.EDIT')
// Pay on the Factoring Workspace's Claims tab passes the customer and the claim; Pay on a consumer finance claim the finance
const fromLending = route.query.cfLoanId != null || route.query.finLoanId != null
const fromWorkspace = route.query.clientId != null && !fromLending

const TYPES: Record<string, string> = { FCT: 'Factoring claim', CF: 'Consumer finance claim', INST: 'Instalment', CHQ: 'Returned cheque charge', LGL: 'Legal fee' }
type Mode = 'BILLS' | 'RESCHEDULE' | 'PAYOFF'
const MODES: { key: Mode; label: string; hint: string }[] = [
  { key: 'BILLS', label: 'Pay bills', hint: 'Bills in date order, exact amounts; the schedule does not change.' },
  { key: 'RESCHEDULE', label: 'Pay & reschedule', hint: 'Dues and interest to date; the rest reduces the principal; a new schedule starts.' },
  { key: 'PAYOFF', label: 'Pay off', hint: 'Pays everything due today and closes the finance.' },
]
const UNITS: [string, string][] = [['WEEK', 'Week'], ['MONTH', 'Month'], ['YEAR', 'Year']]
const HOLIDAY_RULES: [string, string][] = [['MODIFIED_FORWARD', 'Next business day (same month)'], ['FORWARD', 'Next business day'],
  ['BACKWARD', 'Business day before'], ['NONE', 'Keep the date']]
const SOURCES: Record<string, string> = { CHEQUE: 'Collected cheques', BANK_TRANSFER: 'Bank transfer', CREDIT_BALANCE: 'Credit balance' }

const customers = ref<Option[]>([])
const clientId = ref<number | null>(route.query.clientId ? Number(route.query.clientId) : null)
const data = ref<Dues | null>(null)
const dueKey = ref<string | null>(null)
// the amount used from each source, by source id
const use = ref<Record<number, number | null>>({})
const loading = ref(false)
const busy = ref(false)
const businessDate = ref<string | null>(null)
const from = ref('')
const to = ref('')
// a finance (15 Dec 2026): Pay bills, Pay & reschedule (with the new schedule's shape) or Pay off, and the server's plan for the amounts entered
const mode = ref<Mode>('BILLS')
const EMPTY: NewShape = { newCount: null, newFrequency: null, newScheduleType: null, newFirstDue: null, newHolidayRule: null }
const shape = ref<NewShape>({ ...EMPTY })
const every = computed<number | null>({
  get: () => splitCode(shape.value.newFrequency, 'MONTH').n,
  set: (n) => { shape.value.newFrequency = joinCode(n, unit.value) || null },
})
const unit = computed<string>({
  get: () => splitCode(shape.value.newFrequency, 'MONTH').unit,
  set: (u) => { shape.value.newFrequency = joinCode(every.value ?? 1, u) },
})
const plan = ref<FinancePlan | null>(null)
const planBusy = ref(false)

const key = (d: Due) => (d.kind === 'INST' && d.loanId != null ? `FIN:${d.loanId}` : `${d.kind}:${d.id}`)
// claims one row each; a finance one row with its instalments under it, in date order (paid in that order)
type Row = { key: string; first: Due; claim?: Due; loanNo: string; items: Due[]; total: number }
const rows = computed<Row[]>(() => {
  const out: Row[] = []
  for (const d of data.value?.dues ?? []) {
    if (d.kind !== 'INST' || d.loanId == null) { out.push({ key: key(d), first: d, claim: d, loanNo: '', items: [], total: 0 }); continue }
    const k = key(d)
    let g = out.find((r) => r.key === k)
    if (!g) { g = { key: k, first: d, loanNo: d.reference.split(' · ')[0] ?? d.reference, items: [], total: 0 }; out.push(g) }
    g.items.push(d)
    g.total = round(g.total + d.outstandingAmount)
  }
  for (const r of out) {
    r.items.sort((x, y) => x.dueDate.localeCompare(y.dueDate))
    r.first = r.items[0] ?? r.first
  }
  return out
})
const round = (n: number) => Math.round(n * 100) / 100
// the Dues list on tabs (18 Dec 2026): finances, legal fees, other dues; a tab shows only when it has dues
type DueTab = 'FIN' | 'LGL' | 'OTHER'
const tabOf = (r: Row): DueTab => (!r.claim ? 'FIN' : r.claim.kind === 'LGL' ? 'LGL' : 'OTHER')
const dtab = ref<DueTab | null>(null)
const dueTabs = computed(() => ([
  { key: 'FIN' as DueTab, label: 'Finances', icon: 'fa-file-text-o' },
  { key: 'LGL' as DueTab, label: 'Legal fees', icon: 'fa-gavel' },
  { key: 'OTHER' as DueTab, label: 'Other dues', icon: 'fa-list' },
]).map((t) => ({ ...t, count: rows.value.filter((r) => tabOf(r) === t.key).length })).filter((t) => t.count > 0))
const dtabNow = computed<DueTab | null>(() => (dueTabs.value.some((t) => t.key === dtab.value) ? dtab.value : dueTabs.value[0]?.key ?? null))
const tabRows = computed(() => (dueTabs.value.length > 1 ? rows.value.filter((r) => tabOf(r) === dtabNow.value) : rows.value))
const totalDue = computed(() => (data.value?.dues ?? []).reduce((t, d) => t + d.outstandingAmount, 0))
const totalAvailable = computed(() => (data.value?.sources ?? []).reduce((t, s) => t + s.availableAmount, 0))
const due = computed(() => { const r = rows.value.find((x) => x.key === dueKey.value); return r?.first ?? null })
const dueTotal = computed(() => { const r = rows.value.find((x) => x.key === dueKey.value); return r ? (r.claim?.outstandingAmount ?? r.total) : 0 })
const isFinance = computed(() => due.value?.kind === 'INST' && due.value.loanId != null)
const financeNo = computed(() => due.value?.reference.split(' · ')[0] ?? '')
const overdueTotal = computed(() => (data.value?.dues ?? []).filter((d) => late(d.dueDate) > 0).reduce((t, d) => t + d.outstandingAmount, 0))
const parts = computed(() => (data.value?.sources ?? [])
  .map((s) => ({ repaymentSourceId: s.repaymentSourceId, amount: round(Number(use.value[s.repaymentSourceId]) || 0) }))
  .filter((p) => p.amount > 0))
const allocated = computed(() => round(parts.value.reduce((t, p) => t + p.amount, 0)))
const over = (s: ClaimSource) => (Number(use.value[s.repaymentSourceId]) || 0) > s.availableAmount || (Number(use.value[s.repaymentSourceId]) || 0) < 0
const tooMuch = computed(() => !!due.value && allocated.value > due.value.outstandingAmount)
const canPay = computed(() => !busy.value && !!due.value && allocated.value > 0 && !tooMuch.value && !(data.value?.sources ?? []).some(over))
const canPayFinance = computed(() => !busy.value && !planBusy.value && isFinance.value && allocated.value > 0 && !!plan.value && !plan.value.problem
  && Math.abs(plan.value.used - allocated.value) < 0.01 && !(data.value?.sources ?? []).some(over))

/** "GL · one entry: Dr 230104 Customer receipts … / Cr 120801 Principal …" for a Pay & reschedule */
const glText = computed(() => {
  const p = plan.value
  if (!p) return ''
  const dr = [`Dr 230104 ${tr('Customer receipts')} ${formatAmount(p.used)}`]
  if (p.interestCredit > 0) dr.push(`Dr 120804 ${tr('Interest receivable')} ${formatAmount(p.interestCredit)}`)
  const cr = [`Cr 120801 ${tr('Principal')} ${formatAmount(p.principalReduced)}`]
  if (p.interestToDate > 0) cr.push(`Cr 120804 ${tr('Interest receivable')} ${formatAmount(p.interestToDate)}`)
  if (p.duesAmount > 0) cr.push(`Cr ${tr('the bills due')} ${formatAmount(p.duesAmount)}`)
  if (p.feeAmount > 0) cr.push(`Cr 410805 ${tr('Fee income')} ${formatAmount(p.feeAmount)}`)
  return `${tr('GL')} · ${tr('one entry')}: ${dr.join(' · ')} / ${cr.join(' · ')}`
})

// the plan follows the finance, the mode, the new schedule's shape and the amounts (a short pause after typing)
let planTimer: ReturnType<typeof setTimeout> | undefined
watch([dueKey, mode, shape, allocated], () => {
  clearTimeout(planTimer)
  plan.value = null
  if (!isFinance.value || (allocated.value <= 0 && mode.value !== 'PAYOFF')) return
  planBusy.value = true
  planTimer = setTimeout(async () => {
    try {
      const p = await claimPaymentApi.financePlan(due.value!.loanId!, mode.value, allocated.value, shape.value)
      plan.value = p
      // the shape starts as the finance's own; Pay off fills the sources with the payoff when nothing is entered
      if (p.mode === 'RESCHEDULE' && shape.value.newCount == null)
        shape.value = { newCount: p.newCount, newFrequency: p.newFrequency, newScheduleType: p.newScheduleType, newFirstDue: p.newFirstDue, newHolidayRule: p.newHolidayRule }
      if (p.mode === 'PAYOFF' && allocated.value <= 0 && p.payoffTotal > 0) fill(p.payoffTotal)
    } catch (e) {
      showError(messageOf(e))
    } finally {
      planBusy.value = false
    }
  }, 350)
}, { deep: true })

async function payFinance() {
  if (clientId.value == null || !due.value?.loanId || !canPayFinance.value) return
  busy.value = true
  try {
    const r = await claimPaymentApi.payFinance(clientId.value, due.value.loanId, mode.value, parts.value, mode.value === 'RESCHEDULE' ? shape.value : EMPTY, approver.value)
    showSuccess(r.message)
    dueKey.value = null
    use.value = {}
    await load()
  } catch (e) {
    showError(messageOf(e))
  } finally {
    busy.value = false
  }
}

// days overdue against the business date
function late(d: string) {
  const today = businessDate.value
  if (!today) return -1
  return Math.round((Date.parse(`${today}T00:00:00Z`) - Date.parse(`${d}T00:00:00Z`)) / 86400000)
}

// Preview 15 (17 Dec 2026): the details popup of a finance
const detail = ref<Row | null>(null)
// every bill of a finance (18 Dec 2026), read once per finance for the details popup and Pay bills
const billsOf = ref<Record<number, FinanceBill[]>>({})
async function loadBills(loanId: number | null | undefined) {
  if (loanId == null || billsOf.value[loanId]) return
  try { billsOf.value = { ...billsOf.value, [loanId]: await claimPaymentApi.financeBills(loanId) } } catch (e) { showError(messageOf(e)) }
}
watch(detail, (d) => { void loadBills(d?.first.loanId) })
watch(() => (isFinance.value ? due.value?.loanId : null), (id) => { void loadBills(id) })
const customerName = computed(() => customers.value.find((c) => c.value === String(clientId.value))?.label ?? '')
// a finance's line shows its payoff today (18 Dec 2026): what closes it now, the same figure as Pay off
const payoffOf = (d: Due) => data.value?.finances?.find((f) => f.loanId === d.loanId)?.payoffToday ?? null
const productOf = (d: Due) => data.value?.finances?.find((f) => f.loanId === d.loanId)?.productName ?? ''
function stlParts(d: Due) {
  const x = settlementOf(d)
  if (!x) return []
  return [
    { name: 'Principal', due: x.principalDue ?? 0, waive: x.principalWaive ?? 0 }, { name: 'Interest due', due: x.interestDue ?? 0, waive: x.interestWaive ?? 0 },
    { name: 'Late fees', due: x.lateFeeDue ?? 0, waive: x.lateFeeWaive ?? 0 }, { name: 'Charges and insurance', due: x.chargesDue ?? 0, waive: x.chargesWaive ?? 0 }
  ]
}

/** the finance's settlement waiting for approval or approved, if any (17 Dec 2026) */
const settlementOf = (d: Due) => (d.kind === 'INST' && d.loanId != null ? data.value?.settlements?.find((x) => x.loanId === d.loanId) ?? null : null)

function choose(d: Due) {
  if (!canEdit || busy.value) return
  dueKey.value = key(d)
  use.value = {}
  // Preview 14: a finance with an approved settlement is paid off at the settlement's amount
  mode.value = settlementOf(d)?.statusCode === 'APPROVED' ? 'PAYOFF' : 'BILLS'
  shape.value = { ...EMPTY }
}

// the due's outstanding, oldest source first
function allocateFull() {
  if (due.value) fill(dueTotal.value)
}

// an amount over the sources, oldest source first
function fill(amount: number) {
  if (!data.value) return
  let left = amount
  const next: Record<number, number | null> = {}
  for (const s of data.value.sources) {
    const take = round(Math.min(left, s.availableAmount))
    next[s.repaymentSourceId] = take > 0 ? take : null
    left = round(left - Math.max(take, 0))
  }
  use.value = next
}

async function load() {
  data.value = null
  billsOf.value = {}
  dueKey.value = null
  use.value = {}
  if (clientId.value == null) return
  loading.value = true
  try {
    data.value = await claimPaymentApi.dues(clientId.value, from.value || null, to.value || null)
    // only one finance and nothing else: it is opened
    const only = rows.value.length === 1 ? rows.value[0] : undefined
    if (only && !only.claim) choose(only.first)
  } catch (e) {
    showError(messageOf(e))
  } finally {
    loading.value = false
  }
}

async function pay() {
  if (clientId.value == null || !due.value || !canPay.value) return
  busy.value = true
  try {
    const r = await claimPaymentApi.payDue(clientId.value, due.value.kind, due.value.id, parts.value, approver.value)
    showSuccess(r.message)
    data.value = r.dues
    dueKey.value = null
    use.value = {}
  } catch (e) {
    showError(messageOf(e))
  } finally {
    busy.value = false
  }
}

onMounted(async () => {
  try {
    const [c, d] = await Promise.all([claimPaymentApi.customers(), eodApi.businessDate()])
    customers.value = c
    businessDate.value = d.businessDate
    // due from the business date to three months later
    from.value = d.businessDate
    const t = new Date(`${d.businessDate}T00:00:00Z`)
    t.setUTCMonth(t.getUTCMonth() + 3)
    to.value = t.toISOString().slice(0, 10)
  } catch (e) {
    showError(messageOf(e))
  }
  if (clientId.value == null) return
  // the customer passed in is listed even when nothing is due
  if (!customers.value.some((c) => Number(c.value) === clientId.value))
    customers.value = [...customers.value, { value: String(clientId.value), label: String(clientId.value) }]
  await load()
  // the due it was opened for is ticked
  // a finance opened from its page (15 Dec 2026): its row
  const want = route.query.finLoanId ? `FIN:${route.query.finLoanId}` : route.query.cfLoanId ? `CF:${route.query.cfLoanId}` : route.query.claimId ? `FCT:${route.query.claimId}` : null
  const d = data.value?.dues.find((x) => key(x) === want)
  if (d) choose(d)
})
</script>

<style scoped>
.cp-tabs { display: flex; gap: 4px; border-bottom: 2px solid #e6e2dc; padding: 0 8px; background: #fbfaf8; flex-wrap: wrap; }
.cp-tabs > button { border: 0; background: none; padding: 10px 14px; font: inherit; font-size: 14px; font-weight: 600; color: #4a5a6a; border-bottom: 3px solid transparent;
  margin-bottom: -2px; cursor: pointer; display: inline-flex; gap: 7px; align-items: center; }
.cp-tabs > button.on { color: #2b4c7e; border-bottom-color: #2b4c7e; }
.cp-top { display: flex; align-items: flex-end; gap: 16px; padding: 12px 16px; flex-wrap: wrap; }
.cp-f { display: flex; flex-direction: column; gap: 3px; }
.cp-f small { font-size: 12px; font-weight: 600; color: #2b3d4f; }
.cp-f small b { color: #b4231a; }
.cp-f .fx-search, .cp-f .fx-select { flex: none; height: 36px; width: 100%; min-width: 0; }
.cp-top .cp-f { width: min(340px, 100%); }
.cp-kp { display: flex; gap: 26px; margin-inline-start: auto; }
.cp-kp small { display: block; font-size: 12px; color: #2b3d4f; }
.cp-kp b { font-size: 18px; }
.cp-due { color: #b4570e; }
.cp-od { color: #b42318; }
.cp-top .cp-d { width: 150px; }
.cp-modes { display: grid; grid-template-columns: 1fr 1fr 1fr; gap: 10px; padding: 12px 16px 4px; }
.cp-mode { display: flex; gap: 9px; align-items: flex-start; padding: 9px 12px; border: 2px solid #e3e8ec; border-radius: 10px; background: #fff; text-align: start; font: inherit; color: #10223a; cursor: pointer; }
.cp-mode.on { border-color: #0f6e6e; background: #E6F3F4; }
.cp-mode small { display: block; color: #2b3d4f; font-size: 12.5px; }
.cp-rad { flex: none; width: 16px; height: 16px; margin-top: 2px; border-radius: 50%; border: 2px solid #8796a2; }
.cp-mode.on .cp-rad { border: 5px solid #0f6e6e; }
.cp-opts { display: grid; grid-template-columns: 1fr 1fr; gap: 6px; margin: 4px 0 8px; }
.cp-o { display: flex; align-items: center; gap: 8px; border: 1px solid #e3e8ec; border-radius: 8px; padding: 6px 10px; background: #fff; font-size: 13.5px; }
.cp-o.on { border-color: #0f6e6e; background: #E6F3F4; font-weight: 600; }
.cp-o.off { color: #5d6b78; }
.cp-o small { color: #2b3d4f; font-weight: 400; }
.cp-o input { accent-color: #0f6e6e; }
.cp-plan { width: 100%; border-collapse: collapse; }
.cp-plan td { padding: 4px 0; font-size: 13px; border-bottom: 1px dashed #e3e8ec; }
.cp-acc { color: #0f6e6e; }
.cp-dues { grid-row: span 2; }
.cp-does { margin: 4px 0 2px; font-size: 15px; color: #0f6e6e; }
.cp-line { display: flex; justify-content: space-between; gap: 12px; padding: 6px 0; border-bottom: 1px dashed #dfe5ea; font-size: 14px; color: #10223a; }
.cp-line.cp-tot { border-top: 2px solid #10223a; border-bottom: 0; margin-top: 4px; font-size: 16px; font-weight: 600; }
.cp-neg { color: #b42318; }
.cp-nsf { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px; padding: 12px 16px; }
.cp-pair { display: grid; grid-template-columns: 1fr 1.2fr; gap: 8px; }
.cp-pair .fx-search, .cp-pair .fx-select { height: 36px; width: 100%; min-width: 0; }
.cp-lock { display: flex; align-items: center; justify-content: space-between; height: 36px; padding: 0 10px; border: 1px solid #dfe5ea; border-radius: 8px; background: #f1f4f6; color: #10223a; }
.cp-note { margin: 0; font-size: 13px; color: #2b3d4f; }
.cp-grid { display: grid; grid-template-columns: minmax(0, 1.2fr) minmax(0, 1fr); gap: 12px; align-items: start; margin-top: 12px; }
@media (max-width: 1100px) { .cp-grid { grid-template-columns: 1fr; } }
.cp-h { display: flex; align-items: baseline; gap: 10px; padding: 12px 16px; border-bottom: 1px solid var(--fin-line, #e3e8ec); }
.cp-h h2 { margin: 0; font-size: 17px; }
.cp-sub { color: #2b3d4f; font-size: 12.5px; }
.cp-late { color: #b4231a; font-weight: 600; font-size: 12px; }
.cp-tick { width: 40px; }
.cp-tick input { width: 17px; height: 17px; accent-color: #0f6e6e; }
.cp-type { display: inline-block; border-radius: 6px; padding: 2px 8px; font-size: 12px; font-weight: 600; white-space: nowrap; }
.cp-type.t-fct { background: #e6f3f3; color: #0f6e6e; }
.cp-type.t-cf { background: #fff1e6; color: #b4560c; }
.cp-type.t-inst { background: #e6f3f3; color: #0f6e6e; }
.cp-type.t-chq { background: #fdf6ea; color: #9a5b13; }
.cp-type.t-lgl { background: #f6eee6; color: #9a5b13; }
tbody tr { cursor: pointer; }
tr.is-on td { background: #eef7f6; }
tr.cp-fin td { border-top: 2px solid #0f6e6e; font-weight: 600; cursor: pointer; }
tr.cp-inst td { font-size: 13.5px; color: #10223a; cursor: default; }
.cp-stl { margin-top: 8px; display: block; width: fit-content; background: #fff1e6; color: #b4560c; border: 1px solid #f6c79f; border-radius: 12px; padding: 7px 12px; font-size: 13px; font-weight: 500; }
.cp-stl .fa { margin-inline-end: 7px; }
.cp-stl.is-wait { background: #eef2f8; color: #2b4c7e; border-color: #c9d5e8; }
.cp-drill { border: 0; background: none; color: #2b4c7e; cursor: pointer; padding: 0 4px; font-size: 15px; }
.cp-ov { position: fixed; inset: 0; background: rgba(16, 34, 58, .45); display: flex; align-items: flex-start; justify-content: center; padding: 70px 16px; z-index: 2000; overflow: auto; }
.cp-bills { overflow-x: auto; }
.cp-pop { background: #fff; border-radius: 16px; width: 1080px; max-width: 100%; box-shadow: 0 20px 50px rgba(0, 0, 0, .25); overflow: hidden; color: #10223a; }
.cp-pop-h { display: flex; align-items: center; gap: 12px; padding: 16px 20px; border-bottom: 1px solid #e6ecf2; }
.cp-pop-h b { font-size: 17px; font-weight: 600; }
.cp-pop-i { width: 38px; height: 38px; border-radius: 10px; background: #eef2f8; color: #2b4c7e; display: flex; align-items: center; justify-content: center; }
.cp-pop-x { margin-inline-start: auto; border: 0; background: none; color: #5b6b7a; font-size: 18px; cursor: pointer; }
.cp-pop-b { padding: 14px 20px 18px; }
.cp-pop-t { font-weight: 600; color: #2b4c7e; margin-bottom: 6px; }
.cp-pop-t .fa { margin-inline-end: 6px; }
.cp-pt { width: 100%; border-collapse: collapse; font-size: 13.5px; }
.cp-pt th { padding: 7px 10px; font-size: 11.5px; letter-spacing: .5px; color: #5b6b7a; text-transform: uppercase; text-align: left; border-bottom: 1px solid #d9e1ea; }
.cp-pt th.fx-r, .cp-pt td.fx-r { text-align: right; }
.cp-pt td { padding: 7px 10px; border-bottom: 1px solid #e6ecf2; }
.cp-pt-tot td { font-weight: 600; border-bottom: 0; }
.cp-red { color: #b4231a; }
.cp-ps { margin-top: 14px; border: 1px solid #f6c79f; background: #fff8f2; border-radius: 14px; overflow: hidden; }
.cp-ps-h { padding: 10px 14px; background: #fff1e6; color: #b4560c; font-weight: 600; display: flex; gap: 8px; align-items: center; }
.cp-ps-by { margin-inline-start: auto; font-weight: 600; font-size: 13px; }
.cp-ps-g { display: grid; grid-template-columns: 1fr 1fr; gap: 6px 18px; padding: 10px 14px; font-size: 13px; }
.cp-ps-g span { color: #5b6b7a; }
.cp-ps .cp-pt { width: calc(100% - 28px); margin: 0 14px 12px; }
.cp-wv { color: #b4560c; font-weight: 600; }
.cp-ps.is-wait { border-color: #c9d5e8; background: #f7f9fc; }
.cp-ps.is-wait .cp-ps-h { background: #eef2f8; color: #2b4c7e; }
.cp-ps.is-wait .cp-wv { color: #2b4c7e; }
.cp-first { margin-inline-start: 8px; background: #0f6e6e; color: #fff; font-size: 11px; font-weight: 600; padding: 1px 7px; border-radius: 5px; }
.cp-h .cp-auto { margin-inline-start: auto; }
tr.cp-nohand { cursor: default; }
.cp-amt { flex: none; width: 130px; height: 34px; text-align: right; }
.cp-amt.is-bad { border-color: #b4231a; }
.cp-pay { padding: 12px 16px; background: #fafbfc; border-top: 1px solid var(--fin-line, #e3e8ec); border-radius: 0 0 12px 12px; display: flex; flex-direction: column; gap: 6px; }
.cp-row { display: flex; justify-content: space-between; gap: 12px; }
.cp-go { justify-content: center; margin-top: 6px; width: 100%; }
.fx-sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
</style>
