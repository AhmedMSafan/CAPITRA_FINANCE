<template>
  <!-- APEX App 136 page 7 "New Bank Transfer": Save Transfer runs save_repayment with method BANK_TRANSFER, then the new
       transaction opens on page 6. Since 11 Dec 2026 (bank-transfer-preview): the bank and our account the customer paid into, and the
       proof of payment; when Collection Settings ask for a second user, Save sends it for approval and nothing posts until then. -->
  <div class="fx fc std fs2">
    <div class="fx-head">
      <div class="fc-title">
        <span class="fc-title-ic" aria-hidden="true"><span class="fa fa-exchange"></span></span>
        <div>
          <h1>{{ tr('New Bank Transfer') }}</h1>
          <p>{{ tr('A customer paid us by bank transfer') }}</p>
        </div>
      </div>
      <div class="col-actions">
        <RouterLink class="fx-btn" :to="back ?? { name: 'collection-repayments' }"><span class="fa fa-arrow-left" aria-hidden="true"></span>{{ tr('Cancel') }}</RouterLink>
        <button type="button" class="fx-btn bt-save" :disabled="saving" @click="save">
          <span class="fa" :class="saving ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr(options?.isApprovalRequired ? 'Save and send for approval' : 'Save') }}
        </button>
      </div>
    </div>

    <!-- four numbered cards with coloured title bars and a summary beside them (Ahmed, 20 Dec 2026, Preview 56) -->
    <div class="bt-layout">
      <section class="bt-form">
        <div class="bt-sec">
          <h3 class="bt-bar t-navy"><span class="fa fa-user" aria-hidden="true"></span>1 · {{ tr('Customer and amount') }}</h3>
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
          <h3 class="bt-bar t-teal"><span class="fa fa-university" aria-hidden="true"></span>2 · {{ tr('Into our account') }}</h3>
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
              <span class="bt-an" :title="account.purpose ?? undefined"><b>{{ account.accountName ?? account.bankName }}</b><small>{{ tr('No.') }} {{ account.accountNo }}<template v-if="account.glCode"> · GL {{ account.glCode }}</template></small></span>
              <span class="bt-bal"><small>{{ tr('Balance now') }}</small> <b>{{ formatAmount(account.balance) }}</b>
                <small v-if="amount > 0"> · {{ tr('after this') }} <b>{{ formatAmount(account.balance + amount) }}</b></small></span>
            </div>
          </div>
        </div>

        <div class="bt-sec">
          <h3 class="bt-bar t-amber"><span class="fa fa-calendar" aria-hidden="true"></span>3 · {{ tr('Dates and references') }}</h3>
          <div class="bt-g4">
            <label class="fc-field" :class="{ 'col-bad': bad('valueDate') }">
              <span>{{ tr('Value date') }} <b>*</b></span>
              <input v-model="form.valueDate" class="fx-search" type="date">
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
          <h3 class="bt-bar t-brown"><span class="fa fa-paperclip" aria-hidden="true"></span>4 · {{ tr('Proof of payment and notes') }}</h3>
          <div class="bt-g1">
            <div class="fc-field" :class="{ 'col-bad': bad('proof') }">
              <span>{{ tr('Proof of payment') }} <b v-if="options?.isProofRequired">*</b></span>
              <div v-if="proof" class="bt-file">
                <span class="bt-ext">{{ ext(proof.name) }}</span>
                <span><b>{{ proof.name }}</b><small>{{ Math.max(1, Math.round(proof.size / 1024)) }} KB</small></span>
                <button type="button" class="fx-btn fx-btn--sm" @click="view"><span class="fa fa-eye" aria-hidden="true"></span>{{ tr('View') }}</button>
                <button type="button" class="fx-btn fx-btn--sm" :aria-label="tr('Remove')" @click="proof = null; finding = null; picture = null"><span class="fa fa-times" aria-hidden="true"></span></button>
              </div>
              <label v-else class="bt-drop" :class="{ over: dragging }" @dragover.prevent="dragging = true" @dragleave="dragging = false" @drop.prevent="drop">
                <span class="fa fa-upload bt-up" aria-hidden="true"></span>
                <span>{{ tr('Drop the file here or') }} <b>{{ tr('choose a file') }}</b> <small>· {{ tr('PDF, JPG or PNG · up to 10 MB') }}</small></span>
                <input type="file" accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png" @change="pick">
              </label>
              <!-- the proof itself, with the green line scanning it while it is read (13 Dec 2026, like the ID card in CRM) -->
              <div v-if="proof && picture" class="bt-pic" :class="{ 'is-reading': reading }">
                <img :src="picture" :alt="tr('Proof of payment')">
                <span v-if="reading" class="bt-beam" aria-hidden="true"></span>
              </div>
              <!-- what was read on the proof (12 Dec 2026): our account found, or not -->
              <small v-if="reading" class="bt-read"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span> {{ tr('Reading the proof...') }}</small>
              <small v-else-if="finding && finding.accountNo" class="bt-read bt-read-ok"><span class="fa fa-check-circle" aria-hidden="true"></span>
                {{ tr('Account') }} {{ finding.accountNo }} {{ tr('found on the proof') }}</small>
              <small v-else-if="finding" class="bt-read bt-read-bad"><span class="fa fa-exclamation-triangle" aria-hidden="true"></span>
                {{ tr('No account of ours found on the proof — choose it') }}</small>
              <small v-if="amountDiffers" class="bt-read bt-read-bad"><span class="fa fa-exclamation-triangle" aria-hidden="true"></span>
                {{ tr('The proof says') }} {{ formatAmount(finding!.amount!) }} EGP</small>
            </div>
            <label class="fc-field">
              <span>{{ tr('Notes') }}</span>
              <input v-model="form.notes" class="fx-search" type="text" maxlength="2000">
            </label>
          </div>
        </div>
      </section>

      <aside class="bt-side">
        <div class="bt-sumcard">
          <h3 class="bt-bar t-navy"><span class="fa fa-list-alt" aria-hidden="true"></span>{{ tr('Summary') }}</h3>
          <div class="bt-sum">
            <div class="bt-total">{{ formatAmount(amount) }} EGP</div>
            <div class="bt-row"><small>{{ tr('Customer') }}</small><b>{{ customerName ?? '—' }}</b></div>
            <div class="bt-row"><small>{{ tr('Into') }}</small><b>{{ account ? (banks.find((b) => b.bankId === account!.bankId)?.bankName ?? '') + ' · ' + account.accountNo : '—' }}</b></div>
            <div class="bt-row"><small>{{ tr('Value date') }}</small><b>{{ form.valueDate ? formatDate(form.valueDate) : '—' }}</b></div>
            <div class="bt-row"><small>{{ tr('Proof of payment') }}</small><span class="bt-badge" :class="proof ? 'b-navy' : 'b-red'">{{ tr(proof ? 'Attached' : 'Missing') }}</span></div>
            <div class="bt-row"><small>{{ tr('Approval') }}</small><span class="bt-badge" :class="options?.isApprovalRequired ? 'b-amber' : 'b-grey'">{{ tr(options?.isApprovalRequired ? 'Needs approval' : 'Not needed') }}</span></div>
            <div class="bt-row"><small>{{ tr('Number') }}</small><span class="bt-badge b-grey">{{ tr('Given on Save') }}</span></div>
            <!-- approval through the Inbox (Collection Settings > Approvals, 20 Dec 2026); the maker picks the approver when the type says so -->
            <ApproverPick v-if="options?.isApprovalRequired" v-model="form.pickedApprover" type-code="COL_BANK_TRANSFER" />
          </div>
        </div>
      </aside>
    </div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/grid-style.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import './collection.css'
import '@/shared/styles/form-style.css'
import { computed, onMounted, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { tr } from '@/shared/layout/language'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate, todayInCairo } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { collectionApi, type BankTransfer, type BankTransferOptions, type Option } from '../api/collection.api'
import { fieldErrors, messageOf } from './collection'
import ApproverPick from '@/modules/wfe/components/ApproverPick.vue'
import { proofPicture, proofText, readProof, type ProofFinding } from './proofReader'

const router = useRouter()
const route = useRoute()
// opened from Customer Payments: its customer, and back there after Save
const back = route.query.back === 'dues' ? { name: 'collection-customer-payments', query: { clientId: String(route.query.clientId ?? '') } } : null
const customers = ref<Option[]>([])
const saving = ref(false)
const errors = ref<Record<string, string[]>>({})
const bad = (field: string) => !!errors.value[field]

const today = todayInCairo()
const form = reactive<BankTransfer>({
  clientId: route.query.clientId ? Number(route.query.clientId) : null,
  receiptAmount: null,
  transactionDate: today,
  valueDate: today,
  notes: null,
  bankStatementReference: null,
  externalReference: null,
  depositAccountId: null,
  pickedApprover: null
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
// what the proof says, read when it is attached; it fills only what is still empty (and the account), the user checks before Save
const reading = ref(false)
const finding = ref<ProofFinding | null>(null)
const picture = ref<string | null>(null)
const amountDiffers = computed(() => !!finding.value?.amount && amount.value > 0 && Math.abs(finding.value.amount - amount.value) >= 0.01)
async function readIt(f: File) {
  reading.value = true
  finding.value = null
  picture.value = null
  proofPicture(f).then((url) => { if (proof.value === f) picture.value = url }).catch(() => { picture.value = null })
  try {
    // at least one full sweep of the green line, so the scan is seen even when the reading is quick
    const [text] = await Promise.all([proofText(f), new Promise((r) => setTimeout(r, 1600))])
    const found = readProof(text, (options.value?.accounts ?? []).map((a) => ({ accountId: a.accountId, accountNo: a.accountNo })))
    if (proof.value !== f) return
    finding.value = found
    const acc = options.value?.accounts.find((a) => a.accountId === found.accountId)
    if (acc) {
      bankId.value = acc.bankId
      form.depositAccountId = acc.accountId
    }
    if (found.amount && !amount.value) form.receiptAmount = found.amount
    if (found.valueDate && form.valueDate === options.value?.businessDate) form.valueDate = found.valueDate
    if (found.reference && !form.bankStatementReference) form.bankStatementReference = found.reference
  } catch {
    if (proof.value === f) finding.value = { accountId: null, accountNo: null, amount: null, valueDate: null, reference: null }
  } finally {
    reading.value = false
  }
}
function take(f: File | undefined) {
  if (!f) return
  if (!/\.(pdf|jpe?g|png)$/i.test(f.name)) { showError(tr('The proof of payment must be a PDF, JPG or PNG file.')); return }
  if (f.size > 10 * 1024 * 1024) { showError(tr('The proof of payment is larger than 10 MB.')); return }
  proof.value = f
  void readIt(f)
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
    await router.push(back ?? { name: 'collection-bank-transfer-approval', params: { repaymentTxnId: saved.repaymentTxnId } })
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
    // the dates start on the business date, not the computer's (12 Dec 2026)
    if (form.transactionDate === today) form.transactionDate = o.businessDate
    if (form.valueDate === today) form.valueDate = o.businessDate
  } catch (err) {
    showError(messageOf(err))
  }
})
</script>

<style scoped>
/* form-redesign-preview: four numbered sections, two fields a row, a summary beside the form */
.bt-layout { display: grid; grid-template-columns: minmax(0, 1fr) 330px; gap: 16px; align-items: start; }
@media (max-width: 1000px) { .bt-layout { grid-template-columns: 1fr; } }
/* the four cards two by two, so the page fits one screen with no scrolling (Ahmed, 20 Dec 2026) */
.bt-form { display: grid; grid-template-columns: 1fr 1fr; gap: 12px; align-items: stretch; }
@media (max-width: 1100px) { .bt-form { grid-template-columns: 1fr; } }
/* a card each, with a coloured title bar (Preview 56) */
.bt-sec, .bt-sumcard { background: #fff; border: 1px solid #a9b6c3; border-radius: 10px; overflow: hidden; }
.bt-sec > :not(.bt-bar) { margin: 12px 14px; }
.bt-bar { display: flex; align-items: center; gap: 8px; margin: 0; padding: 8px 14px; border-bottom: 1px solid #a9b6c3; font-size: 15px; font-weight: 500; }
.bt-bar.t-navy { background: #e6edf7; color: #2b4c7e; }
.bt-bar.t-teal { background: #e1f0f0; color: #0f6e6e; }
.bt-bar.t-amber { background: #fbefdc; color: #8a5a0c; }
.bt-bar.t-brown { background: #f5e9dc; color: #7a4510; }
.bt-save { background: #e87722 !important; border-color: #e87722 !important; color: #fff !important; font-weight: 500; }
.bt-save:hover:not(:disabled) { background: #d0661a !important; border-color: #d0661a !important; }
.bt-badge { display: inline-block; padding: 3px 10px; border-radius: 12px; font-size: 12.5px; font-weight: 500; border: 1px solid; }
.bt-badge.b-navy { background: #e6edf7; border-color: #9fb0c3; color: #2b4c7e; }
.bt-badge.b-red { background: #fdecea; border-color: #f1b0a8; color: #c0392b; }
.bt-badge.b-amber { background: #fff1e6; border-color: #f6c79f; color: #b4560c; }
.bt-badge.b-grey { background: #eef1f4; border-color: #cfd8e3; color: #5b6b7b; }
.bt-g2 { display: grid; grid-template-columns: 1fr 1fr; gap: 12px 14px; }
.bt-g4 { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px 14px; }
.bt-g1 { display: grid; grid-template-columns: 1fr; gap: 12px; }
@media (max-width: 700px) { .bt-g2, .bt-g4 { grid-template-columns: 1fr; } }
.bt-full { grid-column: 1 / -1; }
.bt-amt { position: relative; display: block; }
.bt-amt input { width: 100%; padding-inline-end: 52px; }
.bt-amt em { position: absolute; inset-inline-end: 12px; top: 50%; transform: translateY(-50%); font-style: normal; color: #5d6b78; font-size: 13px; }
.bt-acct { display: flex; align-items: center; gap: 10px; border: 1px solid #bfdcdc; background: #f3fafa; border-radius: 10px; padding: 6px 12px; }
.bt-bk { width: 28px; height: 28px; border-radius: 9px; background: #fff; display: grid; place-items: center; color: #06404a; border: 1px solid #d7dfe6; flex: none; }
.bt-an b { margin-inline-end: 8px; color: #10223a; }
.bt-acct b { color: #10223a; }
.bt-acct small { color: #2b3d4f; }
.bt-bal { margin-inline-start: auto; text-align: end; }
.bt-bal b { font-size: 15px; }
.bt-bal small { color: #2b3d4f; }
.bt-drop { display: flex; align-items: center; gap: 10px; min-height: 40px; box-sizing: border-box; border: 1.5px dashed #8ea4c2; border-radius: 8px; padding: 0 12px; background: #f7f9fb; color: #34495e; cursor: pointer; }
.bt-drop.over { border-color: #2b4c7e; background: #eef3fa; }
.bt-drop span { font-size: 14px; font-weight: 400; color: #34495e; margin: 0; }
.bt-drop b { color: #2b4c7e; font-weight: 500; text-decoration: underline; }
.bt-drop input { position: absolute; width: 1px; height: 1px; opacity: 0; }
.bt-up { font-size: 16px; color: #10223a; }
.col-bad .bt-drop { border-color: #b4231a; }
.bt-file { display: flex; align-items: center; gap: 10px; height: 42px; background: #fff; border: 1px solid #d7dfe6; border-radius: 10px; padding: 0 10px; }
.bt-file b { color: #10223a; margin-inline-end: 6px; }
.bt-file small { color: #5d6b78; }
.bt-ext { width: 32px; height: 30px; border-radius: 6px; background: #fdecea; color: #b4231a; display: grid; place-items: center; font-weight: 800; font-size: 11px; }
.bt-side { position: sticky; top: 12px; }
.bt-sumcard { padding: 0; overflow: hidden; }
.bt-sum { padding: 12px 16px; }
.bt-total { font-size: 26px; font-weight: 600; color: #2b4c7e; margin-bottom: 6px; }
.bt-row { display: flex; justify-content: space-between; align-items: center; gap: 10px; padding: 7px 0; border-top: 1px solid #eef1f4; font-size: 14px; }
.bt-row small { color: #5b6b7b; font-size: 14px; }
.bt-row b { text-align: end; color: #10223a; font-weight: 500; }
.bt-pic { position: relative; margin-top: 8px; height: 150px; border: 1px solid #c9dbe3; border-radius: 10px; background: #fff; overflow: hidden; }
.bt-pic img { width: 100%; height: 100%; object-fit: contain; display: block; }
.bt-pic.is-reading img { filter: saturate(.85); }
.bt-beam { position: absolute; left: 0; right: 0; top: 0; height: 3px; background: #0f9d6e; box-shadow: 0 0 14px 3px rgba(15, 157, 110, .65);
  animation: bt-scan 1.4s ease-in-out infinite alternate; }
@keyframes bt-scan { from { top: 0; } to { top: calc(100% - 3px); } }
@media (prefers-reduced-motion: reduce) { .bt-beam { animation: none; top: 50%; } }
.bt-read { display: flex; align-items: center; gap: 6px; margin-top: 6px; font-size: 13px; font-weight: 600; color: #2b3d4f; }
.bt-read-ok { color: #2b4c7e; }
.bt-read-bad { color: #b4570e; }
</style>
