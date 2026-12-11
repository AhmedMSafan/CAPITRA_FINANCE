<template>
  <!-- A bank transfer (agreed with Ahmed, 11 Dec 2026): any user other than the one who saved it approves it here (posts the GL and
       adds the money to the account) or rejects it with a reason (posts nothing). Both go back to Repayment Transactions. -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-exchange"></span></span>
        <div>
          <h1>{{ tr('Bank Transfer') }} {{ view?.repaymentNumber ?? '' }}</h1>
          <p v-if="view">{{ view.clientName }} · <span class="bta-st" :class="'s-' + view.statusCode.toLowerCase()">{{ tr(STATUS[view.statusCode] ?? view.statusCode) }}</span></p>
        </div>
      </div>
      <div class="col-actions">
        <button v-if="canDecide" type="button" class="fx-btn bta-reject" :disabled="busy" @click="rejecting = true"><span class="fa fa-times" aria-hidden="true"></span>{{ tr('Reject') }}</button>
        <button v-if="canDecide" type="button" class="fx-btn bta-approve" :disabled="busy || !!view?.glProblem" @click="decide('ACCEPT')">
          <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Approve and post') }}</button>
        <button type="button" class="fx-btn" @click="router.push({ name: 'collection-repayments' })">
          <span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Back') }}</button>
      </div>
    </div>

    <div v-if="loading && !view" class="fx-card fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
    <section v-else-if="view" class="col-sec">
      <div class="bta-kv">
        <div><small>{{ tr('Amount') }}</small><b>{{ formatAmount(view.amount) }} {{ view.currencyCode }}</b></div>
        <div><small>{{ tr('Used') }} · {{ tr('Remaining') }}</small><b>{{ formatAmount(view.usedAmount) }} · {{ formatAmount(view.amount - view.usedAmount) }}</b></div>
        <div><small>{{ tr('Bank') }}</small><b>{{ view.bankName ?? '—' }}</b></div>
        <div><small>{{ tr('Account') }}</small><b>{{ view.accountNo ? tr('No.') + ' ' + view.accountNo : '—' }}<template v-if="view.accountName"> · {{ view.accountName }}</template></b></div>
        <div><small>{{ tr('Value date') }}</small><b>{{ formatDate(view.valueDate) }}</b></div>
        <div><small>{{ tr('Transaction date') }}</small><b>{{ formatDate(view.transactionDate) }}</b></div>
        <div><small>{{ tr('Bank statement ref.') }}</small><b>{{ view.bankStatementReference ?? '—' }}</b></div>
        <div><small>{{ tr('Proof of payment') }}</small>
          <b v-if="view.proofFileName"><button type="button" class="bta-link" @click="openProof"><span class="fa fa-file-o" aria-hidden="true"></span> {{ view.proofFileName }}</button></b>
          <b v-else>—</b></div>
        <div><small>{{ tr('Saved by') }}</small><b>{{ view.savedBy }} · {{ formatDateTime(view.savedAt) }}</b></div>
        <div v-if="view.approvedBy"><small>{{ tr('Approved by') }}</small><b>{{ view.approvedBy }} · {{ formatDateTime(view.approvedAt) }}</b></div>
        <div v-if="view.rejectedBy"><small>{{ tr('Rejected by') }}</small><b>{{ view.rejectedBy }} · {{ view.rejectReason }}</b></div>
        <div v-if="view.externalReference"><small>{{ tr('External Reference') }}</small><b>{{ view.externalReference }}</b></div>
        <div v-if="view.notes"><small>{{ tr('Notes') }}</small><b>{{ view.notes }}</b></div>
      </div>
    </section>

    <div v-if="view" class="bta-two">
      <section class="col-sec">
        <h2 class="bta-h">{{ tr(view.glTranSetId ? 'GL entry' : 'GL entry on approval') }} · {{ view.glTranSetId ?? 'CAP-COL-…' }}</h2>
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
      <section class="col-sec">
        <h2 class="bta-h">{{ tr('Payments from this transfer') }}</h2>
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead><tr><th>{{ tr('Date') }}</th><th>{{ tr('Paid for') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th>{{ tr('GL tran set') }}</th></tr></thead>
            <tbody>
              <tr v-for="(x, i) in view.payments" :key="i">
                <td>{{ formatDate(x.paymentDate) }}</td><td>{{ x.paidFor }}</td><td class="fx-r">{{ formatAmount(x.amount) }}</td><td>{{ x.glTranSetId ?? '—' }}</td>
              </tr>
              <tr v-if="!view.payments.length"><td colspan="4" class="bta-none">{{ tr('No payments yet') }}</td></tr>
            </tbody>
          </table>
        </div>
      </section>
    </div>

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

const STATUS: Record<string, string> = { PENDING_APPROVAL: 'Waiting for approval', UNALLOCATED: 'Not allocated', ALLOCATED: 'Allocated', PARTIALLY_ALLOCATED: 'Partly allocated', CANCELLED: 'Rejected' }
// maker-checker: any user with Collection edit rights except the one who saved it
const me = (getUser()?.userName ?? '').toLowerCase()
const canDecide = computed(() => view.value?.statusCode === 'PENDING_APPROVAL' && hasPermission('COLLECTION.EDIT') && view.value.savedBy.toLowerCase() !== me)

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
  try {
    const v = await collectionApi.decideBankTransfer(props.repaymentTxnId, action, action === 'REJECT' ? reason.value.trim() : null)
    rejecting.value = false
    showSuccess(action === 'ACCEPT'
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

onMounted(load)
</script>

<style scoped>
.bta-st { display: inline-block; border-radius: 999px; padding: 2px 10px; font-weight: 700; font-size: 12.5px; background: #eef1f4; color: #2b3d4f; }
.bta-st.s-pending_approval { background: #fff1e6; color: #b4570e; }
.bta-st.s-unallocated, .bta-st.s-allocated, .bta-st.s-partially_allocated { background: #e7f6ef; color: #146b43; }
.bta-st.s-cancelled { background: #fdecea; color: #b4231a; }
.bta-kv { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px 18px; }
.bta-kv small { display: block; color: #2b3d4f; font-size: 12.5px; }
.bta-kv b { font-size: 15px; color: #10223a; }
@media (max-width: 900px) { .bta-kv { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
.bta-h { margin: 0 0 8px; font-size: 16px; color: #06404a; }
.bta-two { display: grid; grid-template-columns: 1fr 1fr; gap: 14px; margin-top: 14px; }
@media (max-width: 900px) { .bta-two { grid-template-columns: 1fr; } }
.bta-none { color: #2b3d4f; }
.bta-bad { color: #b4231a; font-weight: 700; }
.bta-link { background: none; border: 0; padding: 0; color: #0f6e6e; font: inherit; font-weight: 700; cursor: pointer; text-decoration: underline; }
.bta-approve { background: #146b43 !important; border-color: #146b43 !important; color: #fff !important; }
.bta-reject { color: #b4231a !important; border-color: #f1c2bd !important; }
.bta-reason { display: block; padding: 14px 18px; }
</style>
