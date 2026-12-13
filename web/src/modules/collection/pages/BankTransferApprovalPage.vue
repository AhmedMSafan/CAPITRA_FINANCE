<template>
  <!-- A bank transfer (agreed with Ahmed, 11 Dec 2026): any user other than the one who saved it approves it here (posts the GL and
       adds the money to the account) or rejects it with a reason (posts nothing). Both go back to Repayment Transactions.
       A posted transfer nothing was paid from can be reversed with a reason (12 Dec 2026, reverse-preview); another user approves the
       reversal when Collection Settings ask for a second user. -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-exchange"></span></span>
        <div>
          <h1>{{ tr('Bank Transfer') }} {{ view?.repaymentNumber ?? '' }}</h1>
          <p v-if="view"><span class="fa fa-user" aria-hidden="true"></span> {{ view.clientName }} <span class="bta-st" :class="'s-' + view.statusCode.toLowerCase()">{{ tr(STATUS[view.statusCode] ?? view.statusCode) }}</span></p>
        </div>
      </div>
      <div class="col-actions">
        <button v-if="canDecide" type="button" class="fx-btn bta-reject" :disabled="busy" @click="rejecting = true"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Reject') }}</button>
        <button v-if="canDecide" type="button" class="fx-btn bta-approve" :disabled="busy || !!view?.glProblem" @click="decide('ACCEPT')">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Approve and post') }}</button>
        <button v-if="canDecideReversal" type="button" class="fx-btn bta-reject" :disabled="busy" @click="decide('REJECT')"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Reject') }}</button>
        <button v-if="canDecideReversal" type="button" class="fx-btn bta-revbtn" :disabled="busy" @click="decide('ACCEPT')">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-undo'" aria-hidden="true"></span>{{ tr('Approve reversal') }}</button>
        <button v-if="canReverse" type="button" class="fx-btn bta-rev" :disabled="busy" @click="reversing = true"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr('Reverse') }}</button>
        <button type="button" class="fx-btn" @click="router.push({ name: 'collection-repayments' })">
          <span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back') }}</button>
      </div>
    </div>

    <div v-if="loading && !view" class="fx-card fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
    <template v-else-if="view">
      <!-- the money: received, used and remaining (14 Dec 2026, bank-transfer-preview) -->
      <div class="bta-tiles">
        <div class="bta-tile"><i class="fa fa-money t1" aria-hidden="true"></i><div><small>{{ tr('Amount received') }}</small><b>{{ formatAmount(view.amount) }} {{ view.currencyCode }}</b></div></div>
        <template v-if="!['REVERSED', 'CANCELLED'].includes(view.statusCode)">
          <div class="bta-tile"><i class="fa fa-check-circle t2" aria-hidden="true"></i><div><small>{{ tr('Used') }}</small><b>{{ formatAmount(view.usedAmount) }}</b>
            <div class="bta-bar"><i :style="{ width: usedPct + '%' }"></i></div></div></div>
          <div class="bta-tile"><i class="fa fa-hourglass-half t3" aria-hidden="true"></i><div><small>{{ tr('Remaining') }}</small><b class="bta-left">{{ formatAmount(view.amount - view.usedAmount) }}</b></div></div>
        </template>
      </div>
      <section class="col-sec">
        <h2 class="bta-h"><span class="fa fa-info-circle" aria-hidden="true"></span>{{ tr('Details') }}</h2>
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
      <section class="col-sec">
        <h2 class="bta-h"><span class="fa fa-book" aria-hidden="true"></span>{{ tr(view.glTranSetId ? 'GL entry' : 'GL entry on approval') }} · {{ view.glTranSetId ?? 'CAP-COL-…' }}</h2>
        <p v-if="view.glProblem" class="bta-bad"><span class="fa fa-exclamation-triangle" aria-hidden="true"></span> {{ view.glProblem }}</p>
        <div v-else class="fx-table-wrap">
          <table class="fx-table">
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
      <section v-if="view.reversalGlLines.length" class="col-sec">
        <h2 class="bta-h"><span class="fa fa-undo" aria-hidden="true"></span>{{ tr(view.reversalGlTranSetId ? 'Reversal GL entry' : 'Reversal GL entry on approval') }} · {{ view.reversalGlTranSetId ?? 'CAP-COL-…' }}</h2>
        <div class="fx-table-wrap">
          <table class="fx-table">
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
      <section v-else class="col-sec">
        <h2 class="bta-h"><span class="fa fa-list-ul" aria-hidden="true"></span>{{ tr('Payments from this transfer') }}</h2>
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('Paid for') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th>GL</th></tr></thead>
            <tbody>
              <tr v-for="(x, i) in view.payments" :key="i">
                <td>{{ formatDate(x.paymentDate) }}</td><td><span class="bta-k" :class="x.kind === 'INSTALMENT' ? 'k-i' : 'k-c'">{{ tr(x.kind === 'INSTALMENT' ? 'Instalment' : 'Claim') }}</span> {{ x.paidFor }}</td><td class="fx-r">{{ formatAmount(x.amount) }}</td><td>{{ x.glTranSetId ?? '—' }}</td>
              </tr>
              <tr v-if="!view.payments.length"><td colspan="4" class="bta-none">{{ tr('No payments yet') }}</td></tr>
            </tbody>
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
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="reversing = false"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn bta-revbtn" :disabled="busy || !reverseReason.trim()" @click="reverse">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-undo'" aria-hidden="true"></span>{{ tr(view?.isApprovalRequired ? 'Send for approval' : 'Reverse') }}</button>
      </template>
    </Crm360Dialog>

    <Crm360Dialog v-model:visible="rejecting" :title="tr('Reject bank transfer')" :subtitle="view?.repaymentNumber ?? ''" icon="fa-times" :busy="busy" :width="520">
      <label class="fc-field bta-reason"><span>{{ tr('Why is it rejected?') }}<b> *</b></span><textarea v-model="reason" class="fx-search" rows="3" maxlength="1000"></textarea></label>
      <template #footer>
        <button type="button" class="fx-btn" :disabled="busy" @click="rejecting = false"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Cancel') }}</button>
        <button type="button" class="fx-btn bta-reject" :disabled="busy || !reason.trim()" @click="decide('REJECT')"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Reject') }}</button>
      </template>
    </Crm360Dialog>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import './collection.css'
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { tr } from '@/shared/layout/language'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate, formatDateTime } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import Crm360Dialog from '@/modules/crm/components/Crm360Dialog.vue'
import { getUser, hasPermission } from '@/shared/auth/session'
import { collectionApi, type BankTransferView } from '../api/collection.api'
import { messageOf } from './collection'

const props = defineProps<{ repaymentTxnId: number }>()
const router = useRouter()
const view = ref<BankTransferView | null>(null)
const loading = ref(false)
const busy = ref(false)
const rejecting = ref(false)
const reason = ref('')
const reversing = ref(false)
const reverseReason = ref('')

const STATUS: Record<string, string> = { PENDING_APPROVAL: 'Waiting for approval', UNALLOCATED: 'Not used', ALLOCATED: 'Fully used', PARTIALLY_ALLOCATED: 'Partly used',
  CANCELLED: 'Rejected', REVERSAL_PENDING: 'Reversal pending', REVERSED: 'Reversed' }
// maker-checker: any user with Collection edit rights except the one who saved it
const me = (getUser()?.userName ?? '').toLowerCase()
const canDecide = computed(() => view.value?.statusCode === 'PENDING_APPROVAL' && hasPermission('COLLECTION.EDIT') && view.value.savedBy.toLowerCase() !== me)
// a reversal: asked for on a posted transfer nothing was paid from; approved by anyone but the one who asked
const canReverse = computed(() => view.value?.statusCode === 'UNALLOCATED' && !!view.value.glTranSetId && view.value.usedAmount === 0 && hasPermission('COLLECTION.EDIT'))
const canDecideReversal = computed(() => view.value?.statusCode === 'REVERSAL_PENDING' && hasPermission('COLLECTION.EDIT')
  && (view.value.reversalRequestedBy ?? '').toLowerCase() !== me)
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

async function decide(action: 'ACCEPT' | 'REJECT') {
  busy.value = true
  const reversal = view.value?.statusCode === 'REVERSAL_PENDING'
  try {
    const v = await collectionApi.decideBankTransfer(props.repaymentTxnId, action, action === 'REJECT' && !reversal ? reason.value.trim() : null)
    rejecting.value = false
    showSuccess(reversal
      ? (action === 'ACCEPT' ? `${tr('Bank transfer reversed')} (${v.reversalGlTranSetId ?? ''}).` : tr('Reversal rejected. The transfer stays as it was.'))
      : action === 'ACCEPT'
        ? `${tr('Bank transfer approved and posted')} (${v.glTranSetId ?? ''}).`
        : tr('Bank transfer rejected. Nothing was posted.'))
    await router.push({ name: 'collection-repayments' })
  } catch (err) {
    showError(messageOf(err))
    await load()
  } finally {
    busy.value = false
  }
}

async function reverse() {
  busy.value = true
  try {
    const v = await collectionApi.reverseBankTransfer(props.repaymentTxnId, reverseReason.value.trim())
    reversing.value = false
    view.value = v
    showSuccess(v.statusCode === 'REVERSED'
      ? `${tr('Bank transfer reversed')} (${v.reversalGlTranSetId ?? ''}).`
      : tr('Reversal sent for approval. Nothing is posted until another user approves it.'))
  } catch (err) {
    showError(messageOf(err))
  } finally {
    busy.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.bta-st { display: inline-block; border-radius: 999px; padding: 2px 10px; font-weight: 700; font-size: 12.5px; background: #eef1f4; color: #2b3d4f; }
.bta-st.s-pending_approval { background: #fff1e6; color: #b4570e; }
.bta-st.s-unallocated, .bta-st.s-allocated, .bta-st.s-partially_allocated { background: #e7f6ef; color: #146b43; }
.bta-st.s-cancelled { background: #fdecea; color: #b4231a; }
.bta-tiles { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 14px; margin-bottom: 14px; }
.bta-tile { display: flex; gap: 12px; align-items: center; background: #fff; border: 1px solid #e3e8ec; border-radius: 12px; padding: 14px 16px; }
.bta-tile > i { width: 40px; height: 40px; border-radius: 10px; display: grid; place-items: center; font-size: 18px; flex: none; }
.bta-tile .t1 { background: #e6f3f3; color: #0f6e6e; }
.bta-tile .t2 { background: #fff1e6; color: #b4570e; }
.bta-tile .t3 { background: #e7f5ee; color: #146b43; }
.bta-tile small { display: block; color: #2b3d4f; font-size: 13px; }
.bta-tile b { font-size: 22px; color: #10223a; }
.bta-tile b.bta-left { color: #146b43; }
.bta-bar { height: 8px; width: min(260px, 100%); background: #e9eef1; border-radius: 6px; overflow: hidden; margin-top: 6px; }
.bta-bar i { display: block; height: 100%; background: #0f6e6e; }
.bta-kv { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px 20px; }
.bta-kv > div { display: flex; gap: 10px; min-width: 0; }
.bta-kv > div > i { color: #0f6e6e; width: 18px; margin-top: 3px; text-align: center; flex: none; }
.bta-kv small { display: block; color: #2b3d4f; font-size: 12.5px; }
.bta-kv b { font-size: 14.5px; color: #10223a; overflow-wrap: anywhere; }
@media (max-width: 900px) { .bta-kv, .bta-tiles { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
.bta-h { margin: 0 0 10px; font-size: 15px; color: #0b5c5c; display: flex; gap: 8px; align-items: center; }
.bta-k { border-radius: 6px; padding: 2px 8px; font-size: 12px; font-weight: 700; margin-inline-end: 4px; }
.bta-k.k-c { background: #efe9fb; color: #5b3cc4; }
.bta-k.k-i { background: #e6f3f3; color: #0f6e6e; }
.bta-two { display: grid; grid-template-columns: 1fr 1.3fr; gap: 14px; margin-top: 14px; }
@media (max-width: 900px) { .bta-two { grid-template-columns: 1fr; } }
.bta-none { color: #2b3d4f; }
.bta-bad { color: #b4231a; font-weight: 700; }
.bta-link { background: none; border: 0; padding: 0; color: #0f6e6e; font: inherit; font-weight: 700; cursor: pointer; text-decoration: underline; text-align: start; }
.bta-st.s-reversal_pending { background: #fff1e6; color: #b4570e; }
.bta-st.s-reversed { background: #fdecea; color: #b4231a; }
.bta-wide { grid-column: span 2; }
.bta-rev { border-color: #e6b3ae !important; color: #b4231a !important; }
.bta-revbtn { background: #b4231a !important; border-color: #b4231a !important; color: #fff !important; }
.bta-rows > div { display: flex; justify-content: space-between; gap: 12px; padding: 7px 0; border-bottom: 1px solid #e3e8ec; }
.bta-rows b { color: #10223a; }
.bta-approve { background: #146b43 !important; border-color: #146b43 !important; color: #fff !important; }
.bta-reject { color: #b4231a !important; border-color: #f1c2bd !important; }
.bta-reason { display: block; padding: 14px 18px; }
</style>
