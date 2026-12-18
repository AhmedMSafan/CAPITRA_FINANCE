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
    </div>

    <div class="tx-grid">
      <section class="fx-card">
        <div class="fc-card-head">
          <h2>{{ tr('Transactions') }} ({{ shown.length }})</h2>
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
                  <td>{{ tr(r.typeName) }}</td>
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
        <div v-else-if="!shown.length" class="fx-empty"><span class="fa fa-exchange" aria-hidden="true"></span>{{ tr('No data found') }}</div>
      </section>

      <section v-if="canEdit" class="fx-card">
        <div class="fc-card-head"><h2>{{ tr('New transaction') }}</h2></div>
        <div class="tx-form">
          <label class="tx-f"><small>{{ tr('Type') }} <b>*</b></small>
            <select v-model="form.typeCode" class="fx-select">
              <option v-for="t in options?.types ?? []" :key="t.code" :value="t.code">{{ tr(t.name) }}</option>
            </select></label>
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
                {{ tr('Insurance payable now') }} {{ formatAmount(options?.insurancePayable ?? 0) }}</span></label>
            <label class="tx-f"><small>{{ tr('Value date') }}</small>
              <input class="fx-search" type="date" :value="options?.businessDate ?? ''" disabled></label>
          </div>
          <label class="tx-f"><small>{{ tr('Reference') }} <b>*</b></small><input v-model="form.reference" class="fx-search" maxlength="100"
            :placeholder="tr(form.typeCode === 'INSURER_PAYMENT' ? 'The insurer\'s invoice or statement number' : 'For example the board resolution')"></label>
          <label class="tx-f"><small>{{ tr('Note') }}</small><input v-model="form.note" class="fx-search" maxlength="500"></label>
          <div v-if="type && account" class="tx-glbox">
            <div><span>{{ tr('Dr') }} {{ dr.code }} {{ dr.name }}</span><b>{{ formatAmount(Number(form.amount) || 0) }}</b></div>
            <div><span>{{ tr('Cr') }} {{ cr.code }} {{ cr.name }}</span><b>{{ formatAmount(Number(form.amount) || 0) }}</b></div>
          </div>
          <button type="button" class="fx-btn fx-btn--teal tx-save" :disabled="!canSave" @click="save">
            <span class="fa" :class="busy ? 'fa-spinner fa-spin' : 'fa-check'" aria-hidden="true"></span>{{ tr('Save · another user approves') }}</button>
        </div>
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
import { transactionPostingApi, type TrsPostingOptions, type TrsPostingRow } from '../api/transactionPosting.api'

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
const form = reactive<{ typeCode: string; accountId: number | null; amount: number | null; reference: string; note: string }>(
  { typeCode: 'CAPITAL_INCREASE', accountId: null, amount: null, reference: '', note: '' })

const shown = computed(() => {
  const q = query.value.trim().toLowerCase()
  return q ? rows.value.filter((r) => [r.transactionNo, r.reference, r.accountNo, r.bankName, r.typeName].some((x) => x.toLowerCase().includes(q))) : rows.value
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
const canSave = computed(() => !busy.value && !!type.value && !!account.value && (Number(form.amount) || 0) > 0 && !!form.reference.trim())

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
      reference: form.reference.trim(), note: form.note.trim() || null })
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
.tx-grid { display: grid; grid-template-columns: minmax(0, 1.6fr) minmax(0, 1fr); gap: 14px; align-items: start; }
@media (max-width: 1000px) { .tx-grid { grid-template-columns: 1fr; } }
.tx-q { flex: none; width: 260px; max-width: 100%; height: 36px; margin-inline-start: auto; }
.tx-sub { color: #2b3d4f; font-size: 12.5px; }
.tx-nw { white-space: nowrap; }
.tx-gl { color: #0f6e6e; font-weight: 600; white-space: nowrap; }
.tx-act { display: flex; gap: 6px; margin-top: 6px; }
.tx-rej td { background: #fdf6f5; }
.tx-rej .fx-search { flex: none; width: min(420px, 70%); height: 34px; margin-inline-end: 8px; }
.tx-form { display: grid; gap: 10px; padding: 14px 16px; }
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
</style>
