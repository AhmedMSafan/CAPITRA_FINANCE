<template>
  <!-- Treasury > Transaction Posting (agreed with Ahmed, 13 Dec 2026, trstx-preview; the Transactions module until 18 Dec 2026): built-in transaction types with fixed GL entries, like T24's Funds
       Transfer. Left: every transaction; right: a new one. Save waits for another user, who approves (the GL is posted and the current
       account's balance moves) or rejects it with a reason. Types: Capital increase (Dr the current account / Cr 310101); Insurance premium to
       insurer (16 Dec 2026: Dr 230803 / Cr the current account, not more than 230803 holds). -->
  <div class="fx fc">
    <div class="fx-head">
      <div>
        <nav class="fc-crumbs" :aria-label="tr('Breadcrumb')">
          <RouterLink to="/">{{ tr('Home') }}</RouterLink><span aria-hidden="true">›</span>
          <RouterLink to="/trs">{{ tr('Treasury') }}</RouterLink><span aria-hidden="true">›</span>
          <b>{{ tr('Transaction Posting') }}</b>
        </nav>
        <h1>{{ tr('Transaction Posting') }}</h1>
      </div>
      <div class="fx-actions">
        <RouterLink class="fx-btn" :to="{ name: 'trs-transaction-history' }"><span class="fa fa-history" aria-hidden="true"></span>{{ tr('History') }}</RouterLink>
      </div>
    </div>

    <div class="tx-grid">
      <section v-if="canEdit" class="fx-card">
        <div class="fc-card-head"><h2>{{ tr('New transaction') }}</h2></div>
        <div class="tx-form">
          <div class="tx-col">
          <label class="tx-f"><small>{{ tr('Type') }} <b>*</b></small>
            <select v-model="form.typeCode" class="fx-select">
              <option v-for="t in options?.types ?? []" :key="t.code" :value="t.code">{{ tr(t.name) }}</option>
            </select></label>
          <!-- Legal fees to lawyer (18 Dec 2026): the lawyer, what is due to them, and their fees the amount pays, oldest first -->
          <template v-if="isLawyer">
            <label class="tx-f"><small>{{ tr('Lawyer') }} <b>*</b></small>
              <select v-model="form.lawyerCode" class="fx-select" @change="loadFees">
                <option :value="null">{{ tr('- Select -') }}</option>
                <option v-for="l in options?.lawyers ?? []" :key="l.code" :value="l.code">{{ l.name }} · {{ tr('due') }} {{ formatAmount(l.due) }}</option>
              </select>
              <span v-if="lawyer" class="tx-bal">{{ tr('Due to the lawyer') }} <b>{{ formatAmount(lawyer.due) }}</b><template v-if="lawyer.waiting">
                · {{ formatAmount(lawyer.waiting) }} {{ tr('in payments waiting for approval') }}</template></span></label>
            <div v-if="lawyer && fees.length" class="tx-fees">
              <table>
                <thead><tr><th>{{ tr('Finance') }} · {{ tr('Case') }}</th><th>{{ tr('Fee') }}</th><th class="r">{{ tr('Left') }}</th><th class="r">{{ tr('This payment') }}</th></tr></thead>
                <tbody>
                  <tr v-for="f in fees" :key="f.feeId" :class="{ on: payOn(f) > 0 }">
                    <td><b>{{ f.loanNumber }}</b><div class="tx-sub">{{ f.caseNumber || '—' }}</div></td>
                    <td>{{ f.feeName }}<div class="tx-sub">{{ formatDate(f.feeDate) }} · {{ tr(f.chargedToCode === 'CUSTOMER' ? 'charged to the customer' : 'our expense') }}</div></td>
                    <td class="r">{{ formatAmount(f.left) }}</td>
                    <td class="r"><template v-if="payOn(f) > 0"><b>{{ formatAmount(payOn(f)) }}</b><div class="tx-sub">{{ tr(payOn(f) >= f.left ? 'paid' : 'part') }}</div></template><template v-else>—</template></td>
                  </tr>
                </tbody>
              </table>
            </div>
          </template>
          </div>
          <div class="tx-col">
          <div class="tx-two">
            <label class="tx-f"><small>{{ tr('Bank') }} <b>*</b></small>
              <select v-model="bankId" class="fx-select" @change="form.accountId = null">
                <option :value="null">{{ tr('- Select -') }}</option>
                <option v-for="b in banks" :key="b.id" :value="b.id">{{ b.name }}</option>
              </select></label>
            <label class="tx-f"><small>{{ tr('Current account') }} <b>*</b></small>
              <select v-model="form.accountId" class="fx-select" :disabled="bankId == null">
                <option :value="null">{{ tr('- Select -') }}</option>
                <option v-for="a in bankAccounts" :key="a.accountId" :value="a.accountId" :title="a.purpose ?? undefined">{{ a.accountNo }}</option>
              </select>
              <span v-if="account" class="tx-bal">{{ account.purpose ? account.purpose + ' · ' : '' }}{{ tr('balance') }} {{ formatAmount(account.balance) }}</span></label>
          </div>
          <div class="tx-two">
            <label class="tx-f"><small>{{ tr('Amount') }} <b>*</b></small>
              <input v-model.number="form.amount" class="fx-search tx-amt" type="number" min="0" step="0.01" inputmode="decimal">
              <span v-if="form.typeCode === 'INSURER_PAYMENT'" class="tx-bal" :class="{ 'tx-over': (Number(form.amount) || 0) > (options?.insurancePayable ?? 0) }">
                {{ tr('Insurance payable now') }} {{ formatAmount(options?.insurancePayable ?? 0) }}</span>
              <span v-if="isLawyer && lawyer" class="tx-bal" :class="{ 'tx-over': (Number(form.amount) || 0) > canPay }">{{ tr('At most') }} {{ formatAmount(canPay) }}</span></label>
            <label class="tx-f"><small>{{ tr('Value date') }}</small>
              <input class="fx-search" type="date" :value="options?.businessDate ?? ''" disabled></label>
          </div>
          <label class="tx-f"><small>{{ tr('Reference') }} <b>*</b></small><input v-model="form.reference" class="fx-search" maxlength="100"
            :placeholder="tr(form.typeCode === 'INSURER_PAYMENT' ? 'The insurer\'s invoice or statement number' : isLawyer ? 'The lawyer\'s invoice or receipt number' : 'For example the board resolution')"></label>
          <label class="tx-f"><small>{{ tr('Note') }}</small><input v-model="form.note" class="fx-search" maxlength="500"></label>
          <div v-if="type && account" class="tx-glbox">
            <div><span>{{ tr('Dr') }} {{ dr.code }} {{ dr.name }}</span><b>{{ formatAmount(Number(form.amount) || 0) }}</b></div>
            <div><span>{{ tr('Cr') }} {{ cr.code }} {{ cr.name }}</span><b>{{ formatAmount(Number(form.amount) || 0) }}</b></div>
          </div>
          <button type="button" class="fx-btn fx-btn--teal tx-save" :disabled="!canSave" @click="save">
            <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Save · another user approves') }}</button>
          </div>
        </div>
      </section>
      <section class="fx-card">
        <div class="fc-card-head">
          <h2>{{ tr('Waiting for approval') }} ({{ shown.length }})</h2>
          <input v-model="query" class="fx-search tx-q" type="search" :placeholder="tr('Search...')" :aria-label="tr('Search')">
        </div>
        <div class="fx-table-wrap">
          <table class="fx-table">
            <thead>
              <tr><th>{{ tr('No. / Date') }}</th><th>{{ tr('Type') }}</th><th>{{ tr('Account') }}</th><th class="fx-r">{{ tr('Amount') }}</th><th>{{ tr('Status') }}</th><th>{{ tr('GL') }}</th></tr>
            </thead>
            <tbody>
              <template v-for="r in shown" :key="r.transactionId">
                <tr>
                  <td><b class="tx-nw">{{ r.transactionNo }}</b><div class="tx-sub">{{ formatDate(r.valueDate) }} · {{ tr('by') }} {{ r.createdBy }}</div></td>
                  <td>{{ tr(r.typeName) }}<div v-if="r.lawyerName" class="tx-sub">{{ r.lawyerName }}</div></td>
                  <td :title="r.purpose ?? undefined">{{ r.bankName }} · {{ r.accountNo }}<div v-if="r.purpose" class="tx-sub">{{ r.purpose }}</div></td>
                  <td class="fx-r"><b class="tx-nw">{{ formatAmount(r.amount) }}</b></td>
                  <td>
                    <span class="fx-chip" :class="r.statusCode === 'POSTED' ? 'fx-chip--ok' : statusChip(r.statusCode)">{{ tr(STATUS[r.statusCode] ?? r.statusCode) }}</span>
                    <div v-if="r.statusCode === 'POSTED' && r.decidedBy" class="tx-sub">{{ tr('approved by') }} {{ r.decidedBy }}</div>
                    <div v-else-if="r.statusCode === 'REJECTED'" class="tx-sub">{{ r.rejectReason }}</div>
                    <div v-if="r.canDecide && canEdit" class="tx-act">
                      <button type="button" class="fx-btn fx-btn--sm fx-btn--teal" :disabled="busy" @click="approve(r)">{{ tr('Approve') }}</button>
                      <button type="button" class="fx-btn fx-btn--sm" :disabled="busy" @click="rejecting = rejecting === r.transactionId ? null : r.transactionId; reason = ''">{{ tr('Reject') }}</button>
                    </div>
                  </td>
                  <td class="tx-gl">{{ r.glTranSetId ?? '—' }}</td>
                </tr>
                <tr v-if="rejecting === r.transactionId" class="tx-rej">
                  <td colspan="6">
                    <input v-model="reason" class="fx-search" maxlength="500" :placeholder="tr('Reason for rejecting')" :aria-label="tr('Reason for rejecting')">
                    <button type="button" class="fx-btn fx-btn--sm" :disabled="busy || !reason.trim()" @click="reject(r)">{{ tr('Reject') }}</button>
                  </td>
                </tr>
              </template>
            </tbody>
          </table>
        </div>
        <div v-if="loading" class="fx-empty"><span class="fa fa-spinner fa-spin" aria-hidden="true"></span>{{ tr('Loading...') }}</div>
        <div v-else-if="!shown.length" class="fx-empty"><span class="fa fa-check" aria-hidden="true"></span>{{ tr('Nothing is waiting for approval.') }}</div>
      </section>

    </div>
  </div>
</template>

<script setup lang="ts">
import 'font-awesome/css/font-awesome.min.css'
import '@/shared/styles/apex-fx-inbox.css'
import '@/modules/fct/pages/factoring.css'
import { computed, onMounted, reactive, ref } from 'vue'
import { tr } from '@/shared/layout/language'
import { showError, showSuccess } from '@/shared/feedback/feedback'
import { formatDate } from '@/shared/format/datetime'
import { formatAmount } from '@/shared/format/money'
import { hasPermission } from '@/shared/auth/session'
import { messageOf, statusChip } from '@/modules/collection/pages/collection'
import { transactionPostingApi, type TrsLawyerFee, type TrsPostingOptions, type TrsPostingRow } from '../api/transactionPosting.api'

const STATUS: Record<string, string> = { PENDING_APPROVAL: 'Pending approval', POSTED: 'Posted', REJECTED: 'Rejected' }
const canEdit = hasPermission('TRS.EDIT')

const rows = ref<TrsPostingRow[]>([])
const options = ref<TrsPostingOptions | null>(null)
const query = ref('')
const loading = ref(false)
const busy = ref(false)
const rejecting = ref<number | null>(null)
const reason = ref('')
const bankId = ref<number | null>(null)
const form = reactive<{ typeCode: string; accountId: number | null; amount: number | null; reference: string; note: string; lawyerCode: string | null }>(
  { typeCode: 'CAPITAL_INCREASE', accountId: null, amount: null, reference: '', note: '', lawyerCode: null })
// Legal fees to lawyer (18 Dec 2026)
const isLawyer = computed(() => form.typeCode === 'LAWYER_PAYMENT')
const lawyer = computed(() => options.value?.lawyers?.find((l) => l.code === form.lawyerCode) ?? null)
const canPay = computed(() => Math.max(0, Math.round(((lawyer.value?.due ?? 0) - (lawyer.value?.waiting ?? 0)) * 100) / 100))
const fees = ref<TrsLawyerFee[]>([])
async function loadFees() {
  fees.value = []
  if (!form.lawyerCode) return
  try { fees.value = await transactionPostingApi.lawyerFees(form.lawyerCode) } catch (e) { showError(messageOf(e)) }
}
// what the amount pays on each fee: oldest first, each in full before the next (shown; the server does the same on approval)
const payOn = (f: TrsLawyerFee) => {
  let left = Number(form.amount) || 0
  for (const x of fees.value) {
    const pay = Math.min(left, x.left)
    if (x.feeId === f.feeId) return Math.max(0, Math.round(pay * 100) / 100)
    left -= pay
  }
  return 0
}

const shown = computed(() => {
  // the main screen lists only what waits for approval; everything else is in History (18 Dec 2026)
  const q = query.value.trim().toLowerCase()
  const waiting = rows.value.filter((r) => r.statusCode === 'PENDING_APPROVAL')
  return q ? waiting.filter((r) => [r.transactionNo, r.reference, r.accountNo, r.bankName, r.typeName].some((x) => x.toLowerCase().includes(q))) : waiting
})
const banks = computed(() => {
  const seen = new Map<number, string>()
  for (const a of options.value?.accounts ?? []) seen.set(a.bankId, a.bankName)
  return [...seen].map(([id, name]) => ({ id, name }))
})
const bankAccounts = computed(() => (options.value?.accounts ?? []).filter((a) => a.bankId === bankId.value))
const account = computed(() => options.value?.accounts.find((a) => a.accountId === form.accountId) ?? null)
const type = computed(() => options.value?.types.find((t) => t.code === form.typeCode) ?? null)
// the money goes into the current account (Dr its GL) or out of it (Cr its GL)
const dr = computed(() => type.value?.isMoneyIn ? { code: account.value?.glCode, name: account.value?.glName } : { code: type.value?.glCode, name: type.value?.glName })
const cr = computed(() => type.value?.isMoneyIn ? { code: type.value?.glCode, name: type.value?.glName } : { code: account.value?.glCode, name: account.value?.glName })
const canSave = computed(() => !busy.value && !!type.value && !!account.value && (Number(form.amount) || 0) > 0 && !!form.reference.trim()
  && (!isLawyer.value || (!!lawyer.value && (Number(form.amount) || 0) <= canPay.value)))

async function load() {
  loading.value = true
  try {
    const [o, l] = await Promise.all([transactionPostingApi.options(), transactionPostingApi.list()])
    options.value = o
    rows.value = l
  } catch (e) {
    showError(messageOf(e))
  } finally {
    loading.value = false
  }
}

async function save() {
  if (!canSave.value || form.accountId == null) return
  busy.value = true
  try {
    const r = await transactionPostingApi.create({ typeCode: form.typeCode, accountId: form.accountId, amount: Number(form.amount),
      reference: form.reference.trim(), note: form.note.trim() || null, lawyerCode: isLawyer.value ? form.lawyerCode : null })
    showSuccess(`${r.transactionNo}: ${tr('saved; another user must approve it.')}`)
    form.amount = null
    form.reference = ''
    form.note = ''
    await load()
  } catch (e) {
    showError(messageOf(e))
  } finally {
    busy.value = false
  }
}

async function approve(r: TrsPostingRow) {
  busy.value = true
  try {
    const x = await transactionPostingApi.approve(r.transactionId)
    showSuccess(`${x.transactionNo}: ${tr('posted')} (${x.glTranSetId})`)
    await load()
  } catch (e) {
    showError(messageOf(e))
  } finally {
    busy.value = false
  }
}

async function reject(r: TrsPostingRow) {
  busy.value = true
  try {
    const x = await transactionPostingApi.reject(r.transactionId, reason.value.trim())
    showSuccess(`${x.transactionNo}: ${tr('rejected')}`)
    rejecting.value = null
    await load()
  } catch (e) {
    showError(messageOf(e))
  } finally {
    busy.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.tx-grid { display: grid; grid-template-columns: minmax(0, 1fr); gap: 14px; align-items: start; }
.tx-col { display: grid; gap: 10px; align-content: start; }
@media (max-width: 1000px) { .tx-grid { grid-template-columns: 1fr; } }
.tx-q { flex: none; width: 260px; max-width: 100%; height: 36px; margin-inline-start: auto; }
.tx-sub { color: #2b3d4f; font-size: 12.5px; }
.tx-nw { white-space: nowrap; }
.tx-gl { color: #0f6e6e; font-weight: 600; white-space: nowrap; }
.tx-act { display: flex; gap: 6px; margin-top: 6px; }
.tx-rej td { background: #fdf6f5; }
.tx-rej .fx-search { flex: none; width: min(420px, 70%); height: 34px; margin-inline-end: 8px; }
.tx-form { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: 10px 24px; padding: 14px 16px; }
@media (max-width: 900px) { .tx-form { grid-template-columns: minmax(0, 1fr); } }
.tx-f { display: flex; flex-direction: column; gap: 3px; min-width: 0; }
.tx-f small { font-size: 12px; font-weight: 600; color: #2b3d4f; }
.tx-f .fx-search, .tx-f .fx-select { flex: none; height: 36px; width: 100%; min-width: 0; }
.tx-two { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; }
.tx-amt { text-align: right; }
.tx-bal { font-size: 12.5px; color: #2b3d4f; }
.tx-glbox { background: #f6faf9; border: 1px solid #d6ebe6; border-radius: 8px; padding: 10px 12px; font-size: 13.5px; }
.tx-glbox div { display: flex; justify-content: space-between; gap: 10px; }
.tx-save { justify-content: center; width: 100%; }
.tx-over { color: #b4231a; font-weight: 700; }
.tx-fees { border: 1px solid #e1e7ee; border-radius: 8px; overflow: hidden; }
.tx-fees table { width: 100%; border-collapse: collapse; font-size: 13px; }
.tx-fees th { background: #f3f6fa; color: #2b3d4f; font-weight: 600; font-size: 12px; text-align: left; padding: 7px 8px; border-bottom: 1px solid #d9e1ea; }
.tx-fees td { padding: 7px 8px; border-bottom: 1px solid #eef2f6; vertical-align: top; }
.tx-fees .r { text-align: right; }
.tx-fees tr.on td { background: #f7fafd; }
</style>
