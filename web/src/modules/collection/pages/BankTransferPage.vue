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
          <p>{{ tr('A customer paid us by bank transfer') }}</p>
        </div>
      </div>
      <div class="col-actions">
        <RouterLink class="fx-btn" :to="{ name: 'collection-repayments' }"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Cancel') }}</RouterLink>
        <button type="button" class="fx-btn fx-btn--teal" :disabled="saving" @click="save">
          <span class="fa" :class="saving ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr(options?.isApprovalRequired ? 'Save and send for approval' : 'Save') }}
        </button>
      </div>
    </div>

    <!-- the form in four numbered sections and a summary beside it (Ahmed, 11 Dec 2026, form-redesign-preview) -->
    <div class="bt-layout">
      <section class="fx-card bt-form">
        <div class="bt-sec">
          <div class="bt-lbl"><b><i>1</i>{{ tr('Who paid, how much') }}</b><small>{{ tr('The customer and the amount on the bank advice.') }}</small></div>
          <div class="bt-g2">
            <label class="fc-field" :class="{ 'col-bad': bad('clientId') }">
              <span>{{ tr('Customer') }} <b>*</b></span>
              <select v-model="form.clientId" class="fx-select">
                <option :value="null">{{ tr('- Select -') }}</option>
                <option v-for="c in customers" :key="c.value" :value="Number(c.value)">{{ c.label }}</option>
              </select>
            </label>
            <label class="fc-field" :class="{ 'col-bad': bad('receiptAmount') }">
              <span>{{ tr('Amount received') }} <b>*</b></span>
              <span class="bt-amt"><input v-model.number="form.receiptAmount" class="fx-search" type="number" min="0" step="0.01" inputmode="decimal"><em>EGP</em></span>
            </label>
          </div>
        </div>

        <div class="bt-sec">
          <div class="bt-lbl"><b><i>2</i>{{ tr('Where the money is') }}</b><small>{{ tr('Our current account the customer paid into.') }}</small></div>
          <div class="bt-g2">
            <label class="fc-field" :class="{ 'col-bad': bad('depositAccountId') }">
              <span>{{ tr('Bank') }} <b>*</b></span>
              <select v-model="bankId" class="fx-select" @change="form.depositAccountId = null">
                <option :value="null">{{ tr('- Select -') }}</option>
                <option v-for="b in banks" :key="b.bankId" :value="b.bankId">{{ b.bankName }}</option>
              </select>
            </label>
            <label class="fc-field" :class="{ 'col-bad': bad('depositAccountId') }">
              <span>{{ tr('Account') }} <b>*</b></span>
              <select v-model="form.depositAccountId" class="fx-select" :disabled="bankId === null">
                <option :value="null">{{ tr('- Select -') }}</option>
                <option v-for="a in bankAccounts" :key="a.accountId" :value="a.accountId">{{ tr('No.') }} {{ a.accountNo }}{{ a.purpose ? ' · ' + a.purpose : '' }}</option>
              </select>
            </label>
            <div v-if="account" class="bt-acct bt-full">
              <span class="bt-bk" aria-hidden="true"><span class="fa fa-university"></span></span>
              <span><b>{{ account.accountName ?? account.bankName }}</b><small>{{ tr('No.') }} {{ account.accountNo }}<template v-if="account.glCode"> · GL {{ account.glCode }}</template></small></span>
              <span class="bt-bal"><small>{{ tr('Balance now') }}</small><b>{{ formatAmount(account.balance) }}</b>
                <small v-if="amount > 0">{{ tr('after this') }}: {{ formatAmount(account.balance + amount) }}</small></span>
            </div>
          </div>
        </div>

        <div class="bt-sec">
          <div class="bt-lbl"><b><i>3</i>{{ tr('Dates and references') }}</b><small>{{ tr('As printed on the bank statement.') }}</small></div>
          <div class="bt-g2">
            <label class="fc-field" :class="{ 'col-bad': bad('valueDate') }">
              <span>{{ tr('Value date') }} <b>*</b></span>
              <input v-model="form.valueDate" class="fx-search" type="date">
              <small class="bt-hint">{{ tr('The day the money arrived.') }}</small>
            </label>
            <label class="fc-field" :class="{ 'col-bad': bad('transactionDate') }">
              <span>{{ tr('Transaction date') }} <b>*</b></span>
              <input v-model="form.transactionDate" class="fx-search" type="date">
            </label>
            <label class="fc-field">
              <span>{{ tr('Bank statement reference') }}</span>
              <input v-model="form.bankStatementReference" class="fx-search" type="text" maxlength="100">
            </label>
            <label class="fc-field">
              <span>{{ tr('External reference') }}</span>
              <input v-model="form.externalReference" class="fx-search" type="text" maxlength="100">
            </label>
          </div>
        </div>

        <div class="bt-sec">
          <div class="bt-lbl"><b><i>4</i>{{ tr('Proof and notes') }}</b><small>{{ tr("The deposit slip or the bank's advice.") }}</small></div>
          <div class="bt-g2">
            <div class="bt-full" :class="{ 'col-bad': bad('proof') }">
              <div v-if="proof" class="bt-file">
                <span class="bt-ext">{{ ext(proof.name) }}</span>
                <span><b>{{ proof.name }}</b><small>{{ Math.max(1, Math.round(proof.size / 1024)) }} KB</small></span>
                <button type="button" class="fx-btn fx-btn--sm" @click="view"><span class="fa fa-eye" aria-hidden="true"></span>{{ tr('View') }}</button>
                <button type="button" class="fx-btn fx-btn--sm" :aria-label="tr('Remove')" @click="proof = null"><span class="fa fa-times" aria-hidden="true"></span></button>
              </div>
              <label v-else class="bt-drop" :class="{ over: dragging }" @dragover.prevent="dragging = true" @dragleave="dragging = false" @drop.prevent="drop">
                <span class="fa fa-upload bt-up" aria-hidden="true"></span>
                <span>{{ tr('Drop the file here or') }} <b>{{ tr('choose a file') }}</b></span>
                <small>{{ tr('PDF, JPG or PNG · up to 10 MB') }}{{ options?.isProofRequired ? ' · ' + tr('required') : '' }}</small>
                <input type="file" accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png" @change="pick">
              </label>
            </div>
            <label class="fc-field bt-full">
              <span>{{ tr('Notes') }}</span>
              <input v-model="form.notes" class="fx-search" type="text" maxlength="2000">
            </label>
          </div>
        </div>
      </section>

      <aside class="bt-side">
        <div class="fx-card bt-sumcard">
          <div class="bt-sum">
            <h3>{{ tr('Summary') }}</h3>
            <div class="bt-total">{{ formatAmount(amount) }} EGP</div>
            <div class="bt-row"><small>{{ tr('Customer') }}</small><b>{{ customerName ?? '—' }}</b></div>
            <div class="bt-row"><small>{{ tr('Into') }}</small><b>{{ account ? (banks.find((b) => b.bankId === account!.bankId)?.bankName ?? '') + ' · ' + account.accountNo : '—' }}</b></div>
            <div class="bt-row"><small>{{ tr('Value date') }}</small><b>{{ form.valueDate ? formatDate(form.valueDate) : '—' }}</b></div>
            <div class="bt-row"><small>{{ tr('Proof of payment') }}</small><b :class="proof ? 'bt-ok' : 'bt-miss'">{{ tr(proof ? 'Attached' : 'Missing') }}</b></div>
            <div class="bt-row"><small>{{ tr('Number') }}</small><b>{{ tr('given on Save') }}</b></div>
          </div>
          <div v-if="options" class="bt-steps">
            <h3><span class="fa fa-shield" aria-hidden="true"></span> {{ tr('What happens on Save') }}</h3>
            <ol v-if="options.isApprovalRequired">
              <li>{{ tr("Sent to the approver's Inbox.") }}</li>
              <li>{{ tr('Nothing is posted yet.') }}</li>
              <li>{{ tr("On approval: GL (CAP-COL) and the account's balance.") }}</li>
            </ol>
            <ol v-else>
              <li>{{ tr('Posted to GL at once (CAP-COL).') }}</li>
              <li>{{ tr("The account's balance goes up.") }}</li>
            </ol>
          </div>
        </div>
      </aside>
    </div>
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
import { formatDate, todayInCairo } from '@/shared/format/datetime'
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
const account = computed(() => (options.value?.accounts ?? []).find((a) => a.accountId === form.depositAccountId) ?? null)
const amount = computed(() => (typeof form.receiptAmount === 'number' && form.receiptAmount > 0 ? form.receiptAmount : 0))
const customerName = computed(() => customers.value.find((c) => Number(c.value) === form.clientId)?.label ?? null)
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
/* form-redesign-preview: four numbered sections, two fields a row, a summary beside the form */
.bt-layout { display: grid; grid-template-columns: minmax(0, 1fr) 330px; gap: 16px; align-items: start; }
@media (max-width: 1000px) { .bt-layout { grid-template-columns: 1fr; } }
.bt-form { padding: 0; overflow: hidden; }
.bt-sec { display: grid; grid-template-columns: 200px minmax(0, 1fr); gap: 18px; padding: 18px 20px; border-top: 1px solid #edf1f4; }
.bt-sec:first-child { border-top: 0; }
@media (max-width: 700px) { .bt-sec { grid-template-columns: 1fr; } }
.bt-lbl b { display: flex; align-items: center; gap: 8px; font-size: 15px; color: #06404a; }
.bt-lbl b i { width: 26px; height: 26px; border-radius: 8px; background: #e6f3f4; display: grid; place-items: center; font-style: normal; font-size: 13px; }
.bt-lbl small { display: block; color: #2b3d4f; margin-top: 6px; line-height: 1.4; }
.bt-g2 { display: grid; grid-template-columns: 1fr 1fr; gap: 14px 16px; }
@media (max-width: 700px) { .bt-g2 { grid-template-columns: 1fr; } }
.bt-full { grid-column: 1 / -1; }
.bt-hint { display: block; font-size: 12.5px; font-weight: 400; color: #2b3d4f; margin-top: 5px; }
.bt-amt { position: relative; display: block; }
.bt-amt input { width: 100%; font-size: 17px; font-weight: 800; padding-inline-end: 52px; }
.bt-amt em { position: absolute; inset-inline-end: 12px; top: 50%; transform: translateY(-50%); font-style: normal; color: #5d6b78; font-size: 13px; }
.bt-acct { display: flex; align-items: center; gap: 12px; border: 1px solid #bfdcdc; background: #f3fafa; border-radius: 10px; padding: 10px 12px; }
.bt-bk { width: 34px; height: 34px; border-radius: 9px; background: #fff; display: grid; place-items: center; color: #06404a; border: 1px solid #d7dfe6; flex: none; }
.bt-acct b { display: block; color: #10223a; }
.bt-acct small { color: #2b3d4f; }
.bt-bal { margin-inline-start: auto; text-align: end; }
.bt-bal b { font-size: 15px; }
.bt-bal small { display: block; }
.bt-drop { display: flex; flex-direction: column; align-items: center; gap: 4px; border: 2px dashed #9fc3c6; border-radius: 12px; padding: 16px; background: #f6fbfb; color: #2b3d4f; cursor: pointer; text-align: center; }
.bt-drop.over { border-color: #0f6e6e; background: #e6f3f4; }
.bt-drop b { color: #0f6e6e; text-decoration: underline; }
.bt-drop input { position: absolute; width: 1px; height: 1px; opacity: 0; }
.bt-up { font-size: 22px; color: #10223a; }
.col-bad .bt-drop { border-color: #b4231a; }
.bt-file { display: flex; align-items: center; gap: 10px; background: #fff; border: 1px solid #d7dfe6; border-radius: 10px; padding: 8px 12px; }
.bt-file b { display: block; color: #10223a; }
.bt-file small { color: #5d6b78; }
.bt-ext { width: 38px; height: 42px; border-radius: 6px; background: #fdecea; color: #b4231a; display: grid; place-items: center; font-weight: 800; font-size: 11px; }
.bt-side { position: sticky; top: 12px; }
.bt-sumcard { padding: 0; overflow: hidden; }
.bt-sum { padding: 16px 18px; }
.bt-sum h3, .bt-steps h3 { margin: 0 0 10px; font-size: 15px; color: #06404a; }
.bt-total { font-size: 22px; font-weight: 800; color: #06404a; margin-bottom: 8px; }
.bt-row { display: flex; justify-content: space-between; gap: 10px; padding: 7px 0; border-top: 1px dashed #e3e9ee; }
.bt-row small { color: #2b3d4f; }
.bt-row b { text-align: end; color: #10223a; }
.bt-ok { color: #146b43 !important; }
.bt-miss { color: #b4570e !important; }
.bt-steps { padding: 14px 18px; background: #e6f3f4; color: #06404a; }
.bt-steps ol { margin: 0; padding-inline-start: 18px; line-height: 1.6; }
</style>
