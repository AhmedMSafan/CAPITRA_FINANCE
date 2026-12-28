<template>
  <!-- Cancel a consumer finance after delivery, goods returned (28 Dec 2026, RFP 4.F.8 cooling-off, 4.G.7 merchant return): asked here with the
       supplier's return note, approved in the Inbox. The card shows once there is a request; the dialog says what the cancellation does. -->
  <section v-if="page && page.requests.length" class="fx-card">
    <header class="c3-panel-head"><h3><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Cancellation') }}</h3></header>
    <div class="fx-table-wrap">
      <table class="fx-table gs">
        <thead><tr><th>{{ tr('Goods returned on') }}</th><th>{{ tr('Reason') }}</th><th>{{ tr('Status') }}</th><th>{{ tr('Asked by') }}</th><th>{{ tr('Decided by') }}</th>
          <th class="fx-r">{{ tr('Supplier owes back') }}</th><th class="fx-r">{{ tr('Supplier paid back') }}</th><th>{{ tr('Return note') }}</th></tr></thead>
        <tbody>
          <tr v-for="r in page.requests" :key="r.cancellationId">
            <td>{{ formatDate(r.returnDate) }}</td>
            <td>{{ tr(CANCEL_REASONS[r.reasonCode] ?? r.reasonCode) }}<div v-if="r.notes" class="c3-muted">{{ r.notes }}</div></td>
            <td><span class="gs-st" :class="TONE[r.statusCode] ?? 'grey'">{{ tr(STATUS[r.statusCode] ?? r.statusCode) }}</span>
              <div v-if="r.waiting" class="c3-muted">{{ tr(r.waiting) }}</div><div v-if="r.decisionNotes" class="c3-muted">{{ r.decisionNotes }}</div></td>
            <td>{{ r.requestedBy }}<div class="c3-muted">{{ formatDateTime(r.requestedAt) }}</div></td>
            <td>{{ r.decidedBy ?? '—' }}<div v-if="r.decidedAt" class="c3-muted">{{ formatDateTime(r.decidedAt) }}</div></td>
            <td class="fx-r">{{ r.statusCode === 'APPROVED' ? formatAmount(r.supplierRefundAmount) : '—' }}</td>
            <td class="fx-r">{{ r.statusCode === 'APPROVED' ? formatAmount(r.supplierRefundPaidAmount) : '—' }}</td>
            <td><button v-if="r.fileName" type="button" class="fx-btn fx-btn--sm" @click="viewing = r"><span class="fa fa-file-pdf-o" aria-hidden="true"></span>{{ tr('Open') }}</button></td>
          </tr>
        </tbody>
      </table>
    </div>

    <!-- what the approved cancellation did (28 Dec 2026): the claim and the sources the money went back to, the finance's reversals, the supplier -->
    <template v-if="done">
      <div class="fc-tabs cx-tabs" role="tablist">
        <button v-for="t in DONE_TABS" :key="t.key" type="button" role="tab" class="fc-tab" :aria-selected="doneTab === t.key" @click="doneTab = t.key">
          <span class="fa" :class="t.icon" aria-hidden="true"></span>{{ tr(t.label) }}</button>
      </div>
      <div v-if="doneTab === 'customer'" class="cx-pane">
        <dl class="c3-facts">
          <div><dt>{{ tr('Insurance back') }}</dt><dd>{{ formatAmount(done.insuranceBack) }}</dd></div>
          <div><dt>{{ tr('Down payment back') }}</dt><dd>{{ formatAmount(done.downPaymentBack) }}</dd></div>
          <div><dt>{{ tr('Fees kept') }}</dt><dd>{{ formatAmount(done.feesKept) }}</dd></div>
          <div><dt>{{ tr('GL') }}</dt><dd>{{ done.claimGlTranSetId ?? '—' }}</dd></div>
          <template v-if="approved && approved.refundedAmount > 0">
            <div><dt>{{ tr('Paid to the customer') }}</dt><dd>{{ formatAmount(approved.refundedAmount) }}</dd></div>
            <div class="c3-wide"><dt>{{ tr('Paid to') }}</dt><dd>{{ approved.refundTo }}<small v-if="approved.refundGlTranSetId" class="c3-muted"> · {{ approved.refundGlTranSetId }}</small></dd></div>
          </template>
        </dl>
        <div class="fs-group">{{ tr('Back on these payment sources') }}</div>
        <div class="fx-table-wrap">
          <table class="fx-table gs">
            <thead><tr><th>{{ tr('Payment source') }}</th><th>{{ tr('Date') }}</th><th class="fx-r">{{ tr('Back') }}</th><th class="fx-r">{{ tr('Customer balance after') }}</th><th>{{ tr('Refund to the customer') }}</th></tr></thead>
            <tbody>
              <tr v-for="(x, i) in done.sources" :key="i">
                <td>{{ x.sourceNumber }}</td><td>{{ formatDate(x.date) }}</td><td class="fx-r">{{ formatAmount(x.amount) }}</td><td class="fx-r">{{ formatAmount(x.balanceAfter) }}</td>
                <td><span class="gs-st" :class="x.refundedAmount > 0 ? 'grey' : 'amber'">{{ x.refundedAmount > 0 ? `${tr('Refunded')} ${formatAmount(x.refundedAmount)}` : tr('Not refunded yet') }}</span></td>
              </tr>
            </tbody>
          </table>
          <div v-if="!done.sources.length" class="fx-empty"><span class="fa fa-money" aria-hidden="true"></span>{{ tr('Nothing was paid on the claim, so nothing went back.') }}</div>
        </div>
      </div>
      <div v-else-if="doneTab === 'finance'" class="cx-pane">
        <dl class="c3-facts">
          <div><dt>{{ tr('Booking reversed') }}</dt><dd>{{ done.bookingGlTranSetId ?? '—' }}</dd></div>
          <div><dt>{{ tr('Interest reversed') }}</dt><dd>{{ formatAmount(done.interestReversed) }}<small v-if="done.accrualGlTranSetId" class="c3-muted"> · {{ done.accrualGlTranSetId }}</small></dd></div>
          <div><dt>{{ tr('Late fees reversed') }}</dt><dd>{{ formatAmount(done.lateFeeReversed) }}</dd></div>
          <div><dt>{{ tr('Provision released') }}</dt><dd>{{ formatAmount(done.provisionReleased) }}<small v-if="done.provisionGlTranSetId" class="c3-muted"> · {{ done.provisionGlTranSetId }}</small></dd></div>
        </dl>
      </div>
      <div v-else class="cx-pane">
        <p v-if="!done.isSupplierPaid" class="c3-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('The supplier was not paid yet: its payment was cancelled and it owes nothing.') }}</p>
        <template v-else>
          <dl class="c3-facts">
            <div><dt>{{ tr('Commission clawed back') }}</dt><dd>{{ formatAmount(done.commissionClawedBack) }}<small v-if="done.commissionGlTranSetId" class="c3-muted"> · {{ done.commissionGlTranSetId }}</small></dd></div>
            <div><dt>{{ tr('Supplier owes back') }}</dt><dd>{{ formatAmount(approved?.supplierRefundAmount ?? 0) }}</dd></div>
            <div><dt>{{ tr('Supplier paid back') }}</dt><dd>{{ formatAmount(approved?.supplierRefundPaidAmount ?? 0) }}</dd></div>
            <div><dt>{{ tr('Left to pay') }}</dt><dd>{{ formatAmount((approved?.supplierRefundAmount ?? 0) - (approved?.supplierRefundPaidAmount ?? 0)) }}</dd></div>
          </dl>
          <div class="fs-group">{{ tr('Paid back from') }}</div>
          <div class="fx-table-wrap">
            <table class="fx-table gs">
              <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('Payment source') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th>{{ tr('GL') }}</th></tr></thead>
              <tbody><tr v-for="(x, i) in done.supplierPayments" :key="i"><td>{{ formatDate(x.date) }}</td><td>{{ x.sourceNumber }}</td><td class="fx-r">{{ formatAmount(x.amount) }}</td><td>{{ x.glTranSetId ?? '' }}</td></tr></tbody>
            </table>
            <div v-if="!done.supplierPayments.length" class="fx-empty"><span class="fa fa-money" aria-hidden="true"></span>{{ tr('Not paid back yet: Pay Customer Dues on the supplier.') }}</div>
          </div>
        </template>
      </div>
    </template>
  </section>

  <Crm360Dialog v-model:visible="asking" :title="tr('Cancel finance')" :subtitle="`${loanNumber} · ${tr('goods returned to the supplier')}`" icon="fa-undo" :busy="busy" :width="860">
    <div class="fs-group">{{ tr('The return') }}</div>
    <div class="cx-grid">
      <label class="fc-field" :class="bad('reasonCode')"><span>{{ tr('Reason') }}<b> *</b></span>
        <select v-model="form.reasonCode" class="fx-select"><option value="">{{ tr('Choose') }}</option><option v-for="(l, k) in CANCEL_REASONS" :key="k" :value="k">{{ tr(l) }}</option></select></label>
      <label class="fc-field" :class="bad('returnDate')"><span>{{ tr('Goods returned on') }}<b> *</b></span><input v-model="form.returnDate" type="date" class="fx-search" :max="today"></label>
      <label class="fc-field" :class="bad('notes')"><span>{{ tr('Notes') }}</span><input v-model="form.notes" class="fx-search" maxlength="1000"></label>
      <div class="fc-field cx-wide" :class="bad('file')"><span>{{ tr('Supplier\'s return note') }}<b> *</b></span><FileDrop v-model="file" :disabled="busy" /></div>
    </div>
    <template v-if="page?.figures">
      <div class="fs-group">{{ tr('On approval') }}</div>
      <div class="cx-grid cx-grid--2">
        <div class="fc-field"><span>{{ tr('Back to the customer\'s balance') }}</span><span class="fs-val">{{ formatAmount(page.figures.insuranceBack + page.figures.downPaymentBack) }}
          <small>{{ tr('insurance') }} {{ formatAmount(page.figures.insuranceBack) }} · {{ tr('down payment') }} {{ formatAmount(page.figures.downPaymentBack) }}</small></span></div>
        <div class="fc-field"><span>{{ tr('Fees kept') }}</span><span class="fs-val">{{ formatAmount(page.figures.feesKept) }}</span></div>
        <div class="fc-field"><span>{{ tr('Supplier owes back') }}</span><span class="fs-val">{{ page.figures.isSupplierPaid ? formatAmount(page.figures.supplierOwes) : tr('Nothing: not paid yet') }}
          <small v-if="page.figures.isSupplierPaid">{{ tr('commission clawed back') }} {{ formatAmount(page.figures.commissionClawedBack) }}</small></span></div>
        <div class="fc-field"><span>{{ tr('Interest reversed') }}</span><span class="fs-val">{{ formatAmount(page.figures.interestReversed) }}</span></div>
        <div class="fc-field"><span>{{ tr('Papers to hand back') }}</span><span class="fs-val">{{ page.figures.papersToHandBack }}</span></div>
      </div>
      <!-- the customer paid back at approval (29 Dec 2026): no separate refund -->
      <template v-if="page.refund">
        <div class="fs-group">{{ tr('Pay back to the customer') }} · {{ formatAmount(page.figures.insuranceBack + page.figures.downPaymentBack) }}</div>
        <div class="cx-grid">
          <label class="fc-field" :class="bad('payFromAccountId')"><span>{{ tr('Paid from our account') }}<b> *</b></span>
            <select v-model="form.payFromAccountId" class="fx-select"><option :value="null">{{ tr('Choose') }}</option>
              <option v-for="a in page.refund.payFrom" :key="a.accountId" :value="a.accountId">{{ a.label }}</option></select></label>
          <template v-if="page.refund.isIndividual">
            <label class="fc-field" :class="bad('toBankName')"><span>{{ tr('Customer\'s bank') }}<b> *</b></span>
              <select v-model="form.toBankName" class="fx-select"><option value="">{{ tr('Choose') }}</option><option v-for="b in page.refund.banks" :key="b" :value="b">{{ b }}</option></select></label>
            <label class="fc-field" :class="bad('toAccountNo')"><span>{{ tr('Customer\'s account number or IBAN') }}<b> *</b></span><input v-model="form.toAccountNo" class="fx-search" maxlength="60"></label>
          </template>
          <label v-else class="fc-field" :class="bad('customerBankAccountId')"><span>{{ tr('Customer\'s bank account') }}<b> *</b></span>
            <select v-model="form.customerBankAccountId" class="fx-select"><option :value="null">{{ tr('Choose') }}</option>
              <option v-for="a in page.refund.customerAccounts" :key="a.bankAccountId" :value="a.bankAccountId" :disabled="!a.canPay">{{ a.label }}{{ a.whyNot ? ` — ${tr(a.whyNot)}` : '' }}</option></select></label>
        </div>
      </template>
      <p class="c3-note cx-note"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('On approval the finance is cancelled, its booking reversed and the customer paid back. The supplier pays back in Pay Customer Dues.') }}</p>
    </template>
    <template #footer>
      <button type="button" class="fx-btn" :disabled="busy" @click="asking = false"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Close') }}</button>
      <button type="button" class="fx-btn fx-btn--primary" :disabled="busy" @click="send"><span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-paper-plane'" aria-hidden="true"></span>{{ tr('Send for approval') }}</button>
    </template>
  </Crm360Dialog>

  <ScrDocViewer v-if="viewing" :title="tr('Return note')" :file-name="viewing.fileName ?? ''" :mime-type="viewing.mimeType ?? ''"
                :subtitle="`${viewing.requestedBy} · ${formatDateTime(viewing.requestedAt)}`" :load="() => cancellationApi.file(loanId, viewing!.cancellationId)" @close="viewing = null" />
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { ApiError } from '@/shared/api/http'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate, formatDateTime, todayInCairo } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { tr } from '@/shared/layout/language'
import { CANCEL_REASONS, cancellationApi, type CfCancelPage, type CfCancellation } from '../api/cancellation.api'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import ScrDocViewer from '@/modules/scr/components/ScrDocViewer.vue'
import FileDrop from '@/shared/components/FileDrop.vue'
import '@/shared/styles/grid-style.css'

const props = defineProps<{ loanId: number; loanNumber: string }>()
const emit = defineEmits<{ state: [canRequest: boolean]; changed: [] }>()
const STATUS: Record<string, string> = { PENDING: 'Waiting for approval', APPROVED: 'Cancelled', REJECTED: 'Rejected' }
const TONE: Record<string, string> = { PENDING: 'navy', APPROVED: 'grey', REJECTED: 'grey' }
const today = todayInCairo()
const DONE_TABS = [{ key: 'customer', label: 'Customer and payment sources', icon: 'fa-user' }, { key: 'finance', label: 'Finance reversed', icon: 'fa-undo' },
  { key: 'supplier', label: 'Supplier', icon: 'fa-truck' }]
const doneTab = ref('customer')
const approved = computed(() => page.value?.requests.find((r) => r.statusCode === 'APPROVED') ?? null)
const done = computed(() => approved.value?.done ?? null)
const page = ref<CfCancelPage | null>(null)
const asking = ref(false)
const busy = ref(false)
const file = ref<File | null>(null)
const viewing = ref<CfCancellation | null>(null)
const errors = ref<Record<string, string[]>>({})
const form = reactive({ reasonCode: '', returnDate: today, notes: '', payFromAccountId: null as number | null, customerBankAccountId: null as number | null, toBankName: '', toAccountNo: '' })
const bad = (k: string) => ({ 'c3-bad': !!errors.value[k] })

async function load() {
  try {
    page.value = await cancellationApi.get(props.loanId)
    emit('state', page.value.canRequest)
  } catch (err) {
    showError(err instanceof Error ? err.message : String(err))
  }
}
function openAsk() {
  errors.value = {}
  file.value = null
  Object.assign(form, { reasonCode: '', returnDate: today, notes: '', payFromAccountId: null, customerBankAccountId: null, toBankName: '', toAccountNo: '' })
  asking.value = true
}
async function send() {
  busy.value = true
  errors.value = {}
  try {
    page.value = await cancellationApi.ask(props.loanId, { ...form }, file.value)
    asking.value = false
    showSuccess(tr('Sent for approval.'))
    emit('state', page.value.canRequest)
    emit('changed')
  } catch (err) {
    if (err instanceof ApiError && err.problem?.errors) {
      errors.value = err.problem.errors
      showError(Object.values(err.problem.errors).flat().map((m) => tr(m)).join('\n'))
    } else showError(err instanceof Error ? err.message : String(err))
  } finally {
    busy.value = false
  }
}
defineExpose({ openAsk, load })
onMounted(load)
watch(() => props.loanId, load)
</script>

<style scoped>
@import '@/modules/crm/components/crm360.css';
.cx-grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px 14px; margin-block-end: 14px; }
.cx-grid .fc-field { flex: none; }
.cx-wide { grid-column: 1 / -1; }
.cx-grid--2 { grid-template-columns: repeat(2, minmax(0, 1fr)); }
.cx-grid .fs-val { flex-wrap: wrap; max-width: 100%; }
.cx-note { margin-block-start: 4px; }
.cx-tabs { padding-inline: 0; margin-block: 16px 12px; }
.cx-pane { display: grid; gap: 12px; }
@media (max-width: 700px) { .cx-grid { grid-template-columns: 1fr; } }
</style>
