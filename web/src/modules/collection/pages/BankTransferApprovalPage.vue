<template>
  <!-- A bank transfer (agreed with Ahmed, 11 Dec 2026). Its approval and its reversal's are decided in the Inbox (20 Dec 2026, Collection
       Settings > Approvals); this page shows who has it. A posted transfer nothing was paid from can be reversed with a reason. -->
  <div class="fx fc std">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-exchange"></span></span>
        <div>
          <h1>{{ tr('Bank Transfer') }} {{ view?.repaymentNumber ?? '' }}</h1>
          <p v-if="view"><span class="fa fa-user" aria-hidden="true"></span> {{ view.clientName }} <span class="gs-st" :class="TONE[view.statusCode] ?? 'grey'">{{ tr(STATUS[view.statusCode] ?? view.statusCode) }}</span></p>
        </div>
      </div>
      <div class="col-actions">
        <button v-if="canReverse" type="button" class="fx-btn bta-rev" :disabled="busy" @click="reversing = true"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Reverse') }}</button>
        <button type="button" class="fx-btn" @click="router.push({ name: 'collection-repayments' })">
          <span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back') }}</button>
      </div>
    </div>

    <div v-if="loading && !view" class="fx-card fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
    <template v-else-if="view">
      <p v-if="view.statusCode === 'PENDING_APPROVAL' || view.statusCode === 'REVERSAL_PENDING'" class="bta-wait">
        <span class="fa fa-inbox" aria-hidden="true"></span>
        {{ tr(view.statusCode === 'PENDING_APPROVAL' ? 'Waiting for approval in the Inbox' : 'Reversal waiting for approval in the Inbox') }}<template v-if="view.waitingWith"> · {{ tr('with') }} <b>{{ view.waitingWith }}</b></template>
      </p>
      <!-- the money: received, used and remaining (14 Dec 2026, bank-transfer-preview) -->
      <div class="bta-tiles">
        <div class="gs-tile"><small>{{ tr('Amount received') }}</small><b>{{ formatAmount(view.amount) }} {{ view.currencyCode }}</b></div>
        <template v-if="!['REVERSED', 'CANCELLED'].includes(view.statusCode)">
          <div class="gs-tile amber"><small>{{ tr('Used') }}</small><b>{{ formatAmount(view.usedAmount) }}</b>
            <div class="bta-bar"><i :style="{ width: usedPct + '%' }"></i></div></div>
          <div class="gs-tile brown"><small>{{ tr('Refunded') }}</small><b>{{ formatAmount(view.refundedAmount ?? 0) }}</b></div>
          <div class="gs-tile teal"><small>{{ tr('Left to use') }}</small><b>{{ formatAmount(view.amount - view.usedAmount - (view.refundedAmount ?? 0)) }}</b></div>
        </template>
      </div>
      <!-- the page in the CAPITRA style, on one screen (Ahmed, 20 Dec 2026) -->
      <section class="bta-card">
        <h2 class="bta-bar2 t-navy"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('Details') }}</h2>
        <div class="bta-kv">
          <div><i class="fa fa-university" aria-hidden="true"></i><span><small>{{ tr('Bank') }}</small><b>{{ view.bankName ?? '—' }}</b></span></div>
          <div><i class="fa fa-credit-card" aria-hidden="true"></i><span><small>{{ tr('Account') }}</small><b :title="view.accountName ?? ''">{{ view.accountNo ?? '—' }}</b></span></div>
          <div><i class="fa fa-calendar" aria-hidden="true"></i><span><small>{{ tr('Value date') }} · {{ tr('Transaction date') }}</small><b>{{ formatDate(view.valueDate) }} · {{ formatDate(view.transactionDate) }}</b></span></div>
          <div><i class="fa fa-hashtag" aria-hidden="true"></i><span><small>{{ tr('Bank statement ref.') }}</small><b>{{ view.bankStatementReference ?? '—' }}</b></span></div>
          <div><i class="fa fa-paperclip" aria-hidden="true"></i><span><small>{{ tr('Proof of payment') }}</small>
            <b v-if="view.proofFileName"><button type="button" class="bta-link" @click="openProof">{{ view.proofFileName }}</button></b><b v-else>—</b></span></div>
          <div><i class="fa fa-pencil" aria-hidden="true"></i><span><small>{{ tr('Saved by') }}</small><b>{{ view.savedBy }} · {{ formatDateTime(view.savedAt) }}</b></span></div>
          <div v-if="view.approvedBy"><i class="fa fa-check" aria-hidden="true"></i><span><small>{{ tr('Approved by') }}</small><b>{{ view.approvedBy }} · {{ formatDateTime(view.approvedAt) }}</b></span></div>
          <div v-if="view.rejectedBy"><i class="fa fa-ban" aria-hidden="true"></i><span><small>{{ tr('Rejected by') }}</small><b>{{ view.rejectedBy }} · {{ view.rejectReason }}</b></span></div>
          <div v-if="view.externalReference"><i class="fa fa-tag" aria-hidden="true"></i><span><small>{{ tr('External Reference') }}</small><b>{{ view.externalReference }}</b></span></div>
          <div v-if="view.notes"><i class="fa fa-sticky-note-o" aria-hidden="true"></i><span><small>{{ tr('Notes') }}</small><b>{{ view.notes }}</b></span></div>
          <div v-if="view.reversalRequestedBy"><i class="fa fa-undo" aria-hidden="true"></i><span><small>{{ tr('Reversal requested by') }}</small><b>{{ view.reversalRequestedBy }} · {{ formatDateTime(view.reversalRequestedAt) }}</b></span></div>
          <div v-if="view.reversedBy"><i class="fa fa-undo" aria-hidden="true"></i><span><small>{{ tr('Reversal approved by') }}</small><b>{{ view.reversedBy }} · {{ formatDateTime(view.reversedAt) }}</b></span></div>
          <div v-if="view.reversalReason" class="bta-wide"><i class="fa fa-comment-o" aria-hidden="true"></i><span><small>{{ tr('Reason') }}</small><b>{{ view.reversalReason }}</b></span></div>
        </div>
      </section>
    </template>

    <div v-if="view" class="bta-two">
      <section class="bta-card">
        <h2 class="bta-bar2 t-teal"><span class="fa fa-book" aria-hidden="true"></span>{{ tr('Payment Source Creation Data') }}</h2>
        <p class="bta-gl">{{ view.glTranSetId ?? tr('GL entry on approval') }}</p>
        <p v-if="view.glProblem" class="bta-bad"><span class="fa fa-exclamation-triangle" aria-hidden="true"></span> {{ view.glProblem }}</p>
        <div v-else class="fx-table-wrap">
          <table class="fx-table gs">
            <thead><tr><th>{{ tr('Account') }}</th><th class="fx-r">{{ tr('Debit') }}</th><th class="fx-r">{{ tr('Credit') }}</th></tr></thead>
            <tbody>
              <tr v-for="(l, i) in view.glLines" :key="i">
                <td>{{ l.account }} {{ l.accountName ?? '' }}</td>
                <td class="fx-r">{{ l.dr ? formatAmount(l.dr) : '' }}</td>
                <td class="fx-r">{{ l.cr ? formatAmount(l.cr) : '' }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>
      <section v-if="view.reversalGlLines.length" class="bta-card">
        <h2 class="bta-bar2 t-amber"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr(view.reversalGlTranSetId ? 'Reversal GL entry' : 'Reversal GL entry on approval') }} · {{ view.reversalGlTranSetId ?? 'CAP-COL-…' }}</h2>
        <div class="fx-table-wrap">
          <table class="fx-table gs">
            <thead><tr><th>{{ tr('Account') }}</th><th class="fx-r">{{ tr('Debit') }}</th><th class="fx-r">{{ tr('Credit') }}</th></tr></thead>
            <tbody>
              <tr v-for="(l, i) in view.reversalGlLines" :key="i">
                <td>{{ l.account }} {{ l.accountName ?? '' }}</td>
                <td class="fx-r">{{ l.dr ? formatAmount(l.dr) : '' }}</td>
                <td class="fx-r">{{ l.cr ? formatAmount(l.cr) : '' }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>
      <section v-else class="bta-card">
        <h2 class="bta-bar2 t-brown"><span class="fa fa-list-ul" aria-hidden="true"></span>{{ tr('Transactions') }}</h2>
        <div class="fx-table-wrap">
          <table class="fx-table gs">
            <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('Details') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th>GL</th></tr></thead>
            <tbody>
              <tr v-for="(x, i) in view.payments" :key="i">
                <td>{{ formatDate(x.paymentDate) }}</td><td><span class="gs-st" :class="x.kind === 'RETURN' ? 'bta-ret' : x.kind === 'INSTALMENT' || x.kind === 'REFUND' ? 'navy' : 'amber'">{{ tr(x.kind === 'INSTALMENT' ? 'Instalment' : x.kind === 'REFUND' ? 'Refund' : x.kind === 'RETURN' ? 'Returned' : 'Claim') }}</span> {{ x.paidFor }}<div v-if="claimSplit(x)" class="bta-split">{{ claimSplit(x) }}</div></td><td class="fx-r" :class="{ 'bta-ret-amt': x.kind === 'RETURN' }">{{ formatAmount(x.amount) }}</td><td>{{ x.glTranSetId ?? '—' }}</td>
              </tr>
              <tr v-if="!view.payments.length"><td colspan="4" class="bta-none">{{ tr('No payments yet') }}</td></tr>
            </tbody>
            <tfoot v-if="view.payments.length">
              <tr class="bta-total"><td colspan="4">{{ totalsLine }}</td></tr>
            </tfoot>
          </table>
        </div>
      </section>
    </div>

    <Crm360Dialog v-model:visible="reversing" :title="tr('Reverse bank transfer') + ' ' + (view?.repaymentNumber ?? '')" icon="fa-undo" :busy="busy" :width="540">
      <div v-if="view" class="bta-rows">
        <div><span>{{ tr('Amount') }}</span><b>{{ formatAmount(view.amount) }} {{ view.currencyCode }}</b></div>
        <div v-if="view.accountBalance !== null"><span>{{ view.accountLabel }} {{ tr('balance') }}</span><b>{{ formatAmount(view.accountBalance) }} → {{ formatAmount(view.accountBalance - view.amount) }}</b></div>
        <div v-if="view.customerBalance !== null"><span>{{ view.clientName }} · {{ tr('Customer account') }}</span><b>{{ formatAmount(view.customerBalance) }} → {{ formatAmount(view.customerBalance - view.amount) }}</b></div>
        <div v-if="debit && credit"><span>GL</span><b>Dr {{ debit }} · Cr {{ credit }} · {{ formatAmount(view.amount) }}</b></div>
      </div>
      <label class="fc-field bta-reason"><span>{{ tr('Reason') }}<b> *</b></span><textarea v-model="reverseReason" class="fx-search" rows="3" maxlength="1000"></textarea></label>
      <ApproverPick v-if="reversing && view?.isApprovalRequired" v-model="reverseApprover" type-code="COL_BANK_TRANSFER_REVERSE" />
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="reversing = false"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn bta-revbtn" :disabled="busy || !reverseReason.trim()" @click="reverse">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-undo'" aria-hidden="true"></span>{{ tr(view?.isApprovalRequired ? 'Send for approval' : 'Reverse') }}</button>
      </template>
    </Crm360Dialog>

  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import { claimSplit } from '@/shared/format/claimSplit'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import './collection.css'
import '@/shared/styles/grid-style.css'
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { tr } from '@/shared/layout/language'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate, formatDateTime } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { hasPermission } from '@/shared/auth/session'
import ApproverPick from '@/modules/wfe/components/ApproverPick.vue'
import { collectionApi, type BankTransferView } from '../api/collection.api'
import { messageOf } from './collection'

const props = defineProps<{ repaymentTxnId: number }>()
const router = useRouter()
// the Transactions card's total line (29 Dec 2026): paid, returned (a finance rejected or cancelled), refunded, and what is used
const totalsLine = computed(() => {
  const ps = view.value?.payments ?? []
  const sum = (f: (k: string) => boolean) => ps.filter((x) => f(x.kind)).reduce((a, x) => a + Math.abs(x.amount), 0)
  const parts = [`${tr('Paid')} ${formatAmount(sum((k) => k !== 'RETURN' && k !== 'REFUND'))}`, `${tr('Returned')} ${formatAmount(sum((k) => k === 'RETURN'))}`]
  const refunded = sum((k) => k === 'REFUND')
  if (refunded) parts.push(`${tr('Refunded')} ${formatAmount(refunded)}`)
  parts.push(`${tr('Used')} ${formatAmount(view.value?.usedAmount ?? 0)}`)
  return parts.join(' · ')
})
const view = ref<BankTransferView | null>(null)
const loading = ref(false)
const busy = ref(false)
const reversing = ref(false)
const reverseReason = ref('')
const reverseApprover = ref<string | null>(null)

// the status badge's colour (no green)
const TONE: Record<string, string> = { PENDING_APPROVAL: 'navy', REVERSAL_PENDING: 'navy', UNALLOCATED: 'teal', PARTIALLY_ALLOCATED: 'amber', ALLOCATED: 'grey',
  CANCELLED: 'grey', REVERSED: 'grey' }
const STATUS: Record<string, string> = { PENDING_APPROVAL: 'Waiting for approval', UNALLOCATED: 'Not used', ALLOCATED: 'Fully used', PARTIALLY_ALLOCATED: 'Partly used',
  CANCELLED: 'Rejected', REVERSAL_PENDING: 'Reversal pending', REVERSED: 'Reversed' }
// a reversal: asked for on a posted transfer nothing was paid from; approved by anyone but the one who asked
const canReverse = computed(() => view.value?.statusCode === 'UNALLOCATED' && !!view.value.glTranSetId && view.value.usedAmount === 0 && hasPermission('COLLECTION.EDIT'))
// the reversal's GL in one line: the opposite of the transfer's entry
const usedPct = computed(() => (view.value && view.value.amount > 0 ? Math.min(100, Math.round(view.value.usedAmount / view.value.amount * 100)) : 0))
const debit = computed(() => view.value?.glLines.find((l) => l.cr)?.account)
const credit = computed(() => view.value?.glLines.find((l) => l.dr)?.account)

async function load() {
  loading.value = true
  try {
    view.value = await collectionApi.bankTransfer(props.repaymentTxnId)
  } catch (err) {
    showError(messageOf(err))
  } finally {
    loading.value = false
  }
}

async function openProof() {
  try {
    const file = await collectionApi.bankTransferProof(props.repaymentTxnId)
    window.open(URL.createObjectURL(file), '_blank', 'noopener')
  } catch (err) {
    showError(messageOf(err))
  }
}

async function reverse() {
  busy.value = true
  try {
    const v = await collectionApi.reverseBankTransfer(props.repaymentTxnId, reverseReason.value.trim(), reverseApprover.value)
    reversing.value = false
    view.value = v
    showSuccess(v.statusCode === 'REVERSED'
      ? `${tr('Bank transfer reversed')} (${v.reversalGlTranSetId ?? ''}).`
      : tr('Reversal sent to the Inbox for approval. Nothing is posted until it is approved.'))
  } catch (err) {
    showError(messageOf(err))
  } finally {
    busy.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.bta-wait { display: flex; align-items: center; gap: 8px; margin: 0 0 12px; padding: 9px 14px; border: 1px solid #f6c79f; border-left: 6px solid #c27a12;
  border-radius: 8px; background: #fff8ec; color: #8a5a0c; font-size: 14.5px; }
.bta-wait b { color: #10223a; font-weight: 500; }
.bta-split { margin-top: 2px; font-size: 13px; color: #5b6b7b; }
.bta-tiles { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px; margin-bottom: 12px; }
.bta-bar { height: 6px; width: min(220px, 100%); background: #eef1f4; border-radius: 3px; overflow: hidden; margin-top: 5px; }
.bta-bar i { display: block; height: 100%; background: #c27a12; }
/* a card with a coloured title bar */
.bta-card { background: #fff; border: 1px solid #a9b6c3; border-radius: 10px; overflow: hidden; }
.bta-card > :not(.bta-bar2) { margin: 12px 14px; }
.bta-card > .fx-table-wrap { margin: 0; }
.bta-bar2 { display: flex; align-items: center; gap: 8px; margin: 0; padding: 8px 14px; border-bottom: 1px solid #a9b6c3; font-size: 15px; font-weight: 500; }
.bta-bar2.t-navy { background: #e6edf7; color: #2b4c7e; }
.bta-bar2.t-teal { background: #e1f0f0; color: #0f6e6e; }
.bta-bar2.t-amber { background: #fbefdc; color: #8a5a0c; }
.bta-bar2.t-brown { background: #f5e9dc; color: #7a4510; }
.bta-kv { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px 20px; }
.bta-kv > div { display: flex; gap: 10px; min-width: 0; }
.bta-kv > div > i { color: #2b4c7e; width: 18px; margin-top: 3px; text-align: center; flex: none; }
.bta-kv small { display: block; color: #5b6b7b; font-size: 13px; }
.bta-kv b { font-size: 15px; font-weight: 500; color: #10223a; overflow-wrap: anywhere; }
@media (max-width: 900px) { .bta-kv, .bta-tiles { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
.bta-two { display: grid; grid-template-columns: 1fr 1.3fr; gap: 12px; margin-top: 12px; }
@media (max-width: 900px) { .bta-two { grid-template-columns: 1fr; } }
.bta-none { color: #5b6b7b; }
.bta-bad { color: #c0392b; font-weight: 500; }
.bta-link { background: none; border: 0; padding: 0; color: #2b4c7e; font: inherit; font-weight: 500; cursor: pointer; text-decoration: underline; text-align: start; }
.bta-wide { grid-column: span 2; }
.bta-rev { border-color: #c27a12 !important; color: #9a5b13 !important; }
.bta-gl { margin: 8px 14px 6px; text-align: end; font-size: 14px; color: #10223a; }
.gs-st.bta-ret { background: #e6f0fb; color: #1f5fa8; border-color: #b9d2f0; }
.fx-table td.bta-ret-amt { color: #1f5fa8 !important; }
.bta-total td { font-weight: 600; color: #10223a; text-align: end; }
.bta-revbtn { background: #e87722 !important; border-color: #e87722 !important; color: #fff !important; }
.bta-revbtn:hover:not(:disabled) { background: #d0661a !important; border-color: #d0661a !important; }
.bta-rows > div { display: flex; justify-content: space-between; gap: 12px; padding: 7px 0; border-bottom: 1px solid #eef1f4; }
.bta-rows span { color: #5b6b7b; }
.bta-rows b { color: #10223a; font-weight: 500; }
.bta-reason { display: block; padding: 14px 18px; }
</style>
