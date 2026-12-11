<template>
  <!-- APEX App 136 page 7 "New Bank Transfer": Save Transfer runs save_repayment with method BANK_TRANSFER, then the new
       transaction opens on page 6. Since 11 Dec 2026 (bank-transfer-preview): the bank and our account the customer paid into, and the
       proof of payment; when Collection Settings ask for a second user, Save sends it for approval and nothing posts until then. -->
  <div class="fx fc">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-exchange"></span></span>
        <div>
          <h1>{{ tr('New Bank Transfer') }}</h1>
          <p>{{ tr('Bank Transfer Repayment Transaction') }}</p>
        </div>
      </div>
      <div class="col-actions">
        <RouterLink class="fx-btn" :to="{ name: 'collection-repayments' }"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Cancel') }}</RouterLink>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="saving" @click="save">
          <span class="fa" :class="saving ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr(options?.isApprovalRequired ? 'Save and send for approval' : 'Save') }}
        </button>
      </div>
    </div>

    <section class="col-sec">
      <h2><span class="fa fa-university" aria-hidden="true"></span>{{ tr('Bank Transfer Repayment Transaction') }}</h2>
      <div class="col-grid">
        <label class="fc-field" :class="{ 'col-bad': bad('clientId') }">
          <span>{{ tr('Customer ID') }} <b>*</b></span>
          <select v-model="form.clientId" class="fx-select">
            <option :value="null">{{ tr('- Select -') }}</option>
            <option v-for="c in customers" :key="c.value" :value="Number(c.value)">{{ c.label }}</option>
          </select>
        </label>
        <label class="fc-field" :class="{ 'col-bad': bad('receiptAmount') }">
          <span>{{ tr('Receipt Amount') }} <b>*</b></span>
          <input v-model.number="form.receiptAmount" class="fx-search" type="number" min="0" step="0.01" inputmode="decimal">
        </label>
        <div class="fc-field">
          <span>{{ tr('Repayment Number') }}</span>
          <div class="col-ro">-</div>
        </div>
        <label class="fc-field" :class="{ 'col-bad': bad('depositAccountId') }">
          <span>{{ tr('Bank') }} <b>*</b></span>
          <select v-model="bankId" class="fx-select" @change="form.depositAccountId = null">
            <option :value="null">{{ tr('- Select -') }}</option>
            <option v-for="b in banks" :key="b.bankId" :value="b.bankId">{{ b.bankName }}</option>
          </select>
        </label>
        <label class="fc-field" :class="{ 'col-bad': bad('depositAccountId') }">
          <span>{{ tr('Paid into our account') }} <b>*</b></span>
          <select v-model="form.depositAccountId" class="fx-select" :disabled="bankId === null">
            <option :value="null">{{ tr('- Select -') }}</option>
            <option v-for="a in bankAccounts" :key="a.accountId" :value="a.accountId">{{ a.label }} · {{ tr('balance') }} {{ formatAmount(a.balance) }}</option>
          </select>
        </label>
        <label class="fc-field" :class="{ 'col-bad': bad('valueDate') }">
          <span>{{ tr('Value Date') }} <b>*</b></span>
          <input v-model="form.valueDate" class="fx-search" type="date">
        </label>
        <label class="fc-field" :class="{ 'col-bad': bad('transactionDate') }">
          <span>{{ tr('Transaction Date') }} <b>*</b></span>
          <input v-model="form.transactionDate" class="fx-search" type="date">
        </label>
        <label class="fc-field">
          <span>{{ tr('Bank Statement Reference') }}</span>
          <input v-model="form.bankStatementReference" class="fx-search" type="text" maxlength="100">
        </label>
        <label class="fc-field">
          <span>{{ tr('External Reference') }}</span>
          <input v-model="form.externalReference" class="fx-search" type="text" maxlength="100">
        </label>
      </div>

      <div class="fc-field bt-proof" :class="{ 'col-bad': bad('proof') }">
        <span>{{ tr('Proof of payment') }} <b v-if="options?.isProofRequired">*</b></span>
        <div class="bt-drop" :class="{ over: dragging }" @dragover.prevent="dragging = true" @dragleave="dragging = false" @drop.prevent="drop">
          <div v-if="proof" class="bt-file">
            <span class="bt-ext">{{ ext(proof.name) }}</span>
            <span><b>{{ proof.name }}</b><small>{{ Math.max(1, Math.round(proof.size / 1024)) }} KB</small></span>
            <button type="button" class="fx-btn fx-btn--sm" @click="view"><span class="fa fa-eye" aria-hidden="true"></span>{{ tr('View') }}</button>
            <button type="button" class="fx-btn fx-btn--sm" :aria-label="tr('Remove')" @click="proof = null"><span class="fa fa-times" aria-hidden="true"></span></button>
          </div>
          <span class="bt-hint">{{ tr('Drop the deposit slip or bank advice here, or') }}
            <label class="bt-pick">{{ tr('choose a file') }}<input type="file" accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png" @change="pick"></label>
            ({{ tr('PDF, JPG, PNG · up to 10 MB') }})</span>
        </div>
      </div>

      <label class="fc-field bt-notes">
        <span>{{ tr('Notes') }}</span>
        <input v-model="form.notes" class="fx-search" type="text" maxlength="2000">
      </label>

      <div v-if="options" class="bt-info"><span class="fa fa-shield" aria-hidden="true"></span>
        {{ tr(options.isApprovalRequired
          ? "Bank transfers need a second user's approval (Admin › Collection Settings). Save sends it to the approver's Inbox; nothing is posted until it is approved."
          : 'Save posts the transfer to GL and adds it to the account at once.') }}</div>
    </section>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import './collection.css'
import { computed, onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { tr } from '@/shared/layout/language'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { todayInCairo } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { collectionApi, type BankTransfer, type BankTransferOptions, type Option } from '../api/collection.api'
import { fieldErrors, messageOf } from './collection'

const router = useRouter()
const customers = ref<Option[]>([])
const saving = ref(false)
const errors = ref<Record<string, string[]>>({})
const bad = (field: string) => !!errors.value[field]

const today = todayInCairo()
const form = reactive<BankTransfer>({
  clientId: null,
  receiptAmount: null,
  transactionDate: today,
  valueDate: today,
  notes: null,
  bankStatementReference: null,
  externalReference: null,
  depositAccountId: null
})

// the bank, then our account at it (with its own balance), and the proof of payment (11 Dec 2026)
const options = ref<BankTransferOptions | null>(null)
const bankId = ref<number | null>(null)
const banks = computed(() => [...new Map((options.value?.accounts ?? []).map((a) => [a.bankId, { bankId: a.bankId, bankName: a.bankName }])).values()])
const bankAccounts = computed(() => (options.value?.accounts ?? []).filter((a) => a.bankId === bankId.value))
const proof = ref<File | null>(null)
const dragging = ref(false)
const ext = (name: string) => (name.split('.').pop() ?? '').toUpperCase().slice(0, 4)
function take(f: File | undefined) {
  if (!f) return
  if (!/\.(pdf|jpe?g|png)$/i.test(f.name)) { showError(tr('The proof of payment must be a PDF, JPG or PNG file.')); return }
  if (f.size > 10 * 1024 * 1024) { showError(tr('The proof of payment is larger than 10 MB.')); return }
  proof.value = f
}
function pick(e: Event) {
  const input = e.target as HTMLInputElement
  take(input.files?.[0])
  input.value = ''
}
function drop(e: DragEvent) {
  dragging.value = false
  take(e.dataTransfer?.files?.[0])
}
function view() {
  if (proof.value) window.open(URL.createObjectURL(proof.value), '_blank', 'noopener')
}

// the page's required items, checked before the save as APEX does
function check(): boolean {
  const e: Record<string, string[]> = {}
  if (form.clientId == null) e.clientId = ['Customer ID must have some value.']
  if (form.receiptAmount == null || (form.receiptAmount as unknown) === '') e.receiptAmount = ['Receipt Amount must have some value.']
  if (!form.transactionDate) e.transactionDate = ['Transaction Date must have some value.']
  if (!form.valueDate) e.valueDate = ['Value Date must have some value.']
  if (form.depositAccountId == null) e.depositAccountId = ['Choose the account the customer paid into.']
  if (!proof.value && options.value?.isProofRequired) e.proof = ['Attach the proof of payment (the deposit slip or the bank\'s advice).']
  errors.value = e
  if (Object.keys(e).length) showError(Object.values(e).flat().map((m) => tr(m)).join('\n'))
  return !Object.keys(e).length
}

async function save() {
  if (!check()) return
  saving.value = true
  try {
    const saved = await collectionApi.saveBankTransfer({ ...form, receiptAmount: Number(form.receiptAmount) }, proof.value)
    showSuccess(saved.message)
    await router.push({ name: 'collection-repayment', params: { repaymentTxnId: saved.repaymentTxnId } })
  } catch (err) {
    errors.value = fieldErrors(err) ?? {}
    showError(messageOf(err))
  } finally {
    saving.value = false
  }
}

onMounted(async () => {
  try {
    const [c, o] = await Promise.all([collectionApi.customers(), collectionApi.bankTransferOptions()])
    customers.value = c
    options.value = o
  } catch (err) {
    showError(messageOf(err))
  }
})
</script>

<style scoped>
.bt-proof { display: block; margin-top: 16px; }
.bt-drop { display: flex; align-items: center; gap: 14px; flex-wrap: wrap; border: 2px dashed #9fc3c6; border-radius: 12px; padding: 14px 16px; background: #f6fbfb; }
.bt-drop.over { border-color: #0f6e6e; background: #e6f3f4; }
.bt-file { display: flex; align-items: center; gap: 10px; background: #fff; border: 1px solid var(--fin-line, #d7dfe6); border-radius: 10px; padding: 8px 12px; }
.bt-file b { display: block; color: #10223a; }
.bt-file small { color: #5d6b78; }
.bt-ext { width: 38px; height: 42px; border-radius: 6px; background: #fdecea; color: #b4231a; display: grid; place-items: center; font-weight: 800; font-size: 11px; }
.bt-hint { color: #2b3d4f; }
.bt-pick { color: #0f6e6e; font-weight: 700; cursor: pointer; text-decoration: underline; }
.bt-pick input { position: absolute; width: 1px; height: 1px; opacity: 0; }
.bt-notes { display: block; margin-top: 14px; }
.bt-info { margin-top: 14px; background: #e6f3f4; border-radius: 10px; padding: 10px 14px; color: #06404a; }
</style>
